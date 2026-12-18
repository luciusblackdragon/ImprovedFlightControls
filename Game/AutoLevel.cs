// =====================================================================================
// Game\AutoLevel.cs - keeps the ship level with the ground while you fly
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When auto-level is on and you're piloting a ship in gravity, the ship is gently turned
//   so the cockpit's "up" points straight up (away from the planet): no nose-up/nose-down
//   tilt and no roll. Turning left and right (yaw) is left completely to you.
//
//   You always win: while you pitch or roll yourself, auto-level stays out of the way, and
//   it waits half a second after you let go before levelling again.
//
// HOW
//   Every game tick the cockpit works out how fast you want the ship to turn (from your
//   mouse and keys) and hands that to the ship's gyroscopes. Straight after, this adds a
//   small extra turn towards level: the further from level, the faster (up to a limit), so it
//   settles smoothly. It uses the same "how fast to turn" value the game sends to the
//   server, so it works the same in single player and on servers.
//
//   It only works in the game's normal steering mode, not the "target-based" gyro mode.
// =====================================================================================
using System.Reflection;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Gravity;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class AutoLevel
{
    /// <summary>Less gravity than this (m/s²) and there's no "level" to speak of.</summary>
    private const float MinGravity = 0.5f;
    /// <summary>How fast to turn per radian off level (rad/s per rad), before the strength setting.</summary>
    private const float Gain = 1.2f;
    /// <summary>Fastest it ever turns the ship on its own (rad/s, about 40°/s).</summary>
    private const float MaxRate = 0.7f;
    /// <summary>Wait after you stop pitching/rolling (and the ship stops turning that way) before levelling again.</summary>
    private const long HandsOffMs = 500;
    /// <summary>Your own pitch/roll turn (rad/s) below which you count as "hands off".</summary>
    private const float StillRate = 0.01f;

    private static Feature _feature = null!;
    private static FieldInfo? _observedBlock, _movementInputs;

    private static volatile bool _on;
    private static long _lastHandsOn;
    private static long _lastSeated;                 // last time the cockpit's steering ran (ms)
    private static long _lastSteered;                // last time auto-level added a turn (ms)
    private static bool _loggedActive, _loggedHook;

    // Why auto-level isn't turning the ship right now (null = it is, or it's off). Shown on the
    // HUD and logged when it changes, so "it doesn't work" always comes with a reason.
    private static volatile string? _waiting;
    private static string? _loggedWaiting;

    public static bool On => _on;

    /// <summary>Are you piloting a ship right now (the cockpit's steering ran in the last second)?</summary>
    public static bool Seated => Environment.TickCount64 - Interlocked.Read(ref _lastSeated) < 1000;

    public static void Declare(Feature f)
    {
        _feature = f;
        f.Postfix(typeof(CockpitInputHandlerComponent), "UpdateRotationData", typeof(AutoLevel), nameof(UpdateRotationPostfix));
        _observedBlock = f.NeedField(typeof(CockpitInputHandlerComponent), "_observedBlock");
        _movementInputs = f.NeedField(typeof(CockpitInputHandlerComponent), "_movementInputs");
    }

    public static void Toggle()
    {
        _on = !_on;
        _loggedWaiting = null;
        FlightStatus.Steady = _on ? "AUTO-LEVEL ON" : null;
        FlightStatus.Flash(_on ? "AUTO-LEVEL ON" : "AUTO-LEVEL OFF", 1500);
        Log.Write(_on ? "Auto-level switched on." : "Auto-level switched off.");
    }

    /// <summary>
    /// Once a second: keeps the HUD status honest. While auto-level is on but isn't turning the
    /// ship, the HUD says why, and the reason is written to the log once each time it changes.
    /// </summary>
    public static void Tick() => _feature.Run(() =>
    {
        if (!_on)
            return;
        long now = Environment.TickCount64;
        string? why =
            !Seated ? "not piloting (or target-based gyro mode)"
            : now - Interlocked.Read(ref _lastSteered) < 1000 ? null
            : _waiting;
        FlightStatus.Steady = why == null || why == "level" ? "AUTO-LEVEL ON" : $"AUTO-LEVEL ON - {why}";
        if (why != _loggedWaiting)
        {
            _loggedWaiting = why;
            if (why != null)
                Log.Write($"Auto-level is on but not turning the ship: {why}.");
        }
    });

    /// <summary>
    /// Runs right after the cockpit has set how fast you want the ship to turn this tick.
    /// Adds the levelling turn on top.
    /// </summary>
    private static void UpdateRotationPostfix(CockpitInputHandlerComponent __instance) => _feature.Run(() =>
    {
        Interlocked.Exchange(ref _lastSeated, Environment.TickCount64);
        if (!_loggedHook) { _loggedHook = true; Log.Write("Cockpit steering seen (auto-level can work here)."); }
        if (!_on)
            return;
        if (_observedBlock!.GetValue(__instance) is not CubeBlockComponent block || block.Grid is not { } grid)
            return;
        var inputs = (MovementInputs)_movementInputs!.GetValue(__instance)!;

        var data = grid.Entity.Data;
        if (!data.TryGet<AngularControlData>(out var control))
            return;
        Quaternion seat = block.Data.GetRelativeTransform().Orientation;   // the cockpit's place on the grid

        // Hands off? Not just "no key or mouse right now": the game's steering keeps turning for a
        // moment after you let go, so also wait until its own pitch/roll turn (what it has just
        // set, before ours) has died away - otherwise auto-level would fight it.
        Vector3 own = control.TargetAngularVelocity;
        float ownPitch = MathF.Abs(Vector3.Dot(own, Vector3.Transform(Vector3.UnitX, seat)));
        float ownRoll = MathF.Abs(Vector3.Dot(own, Vector3.Transform(Vector3.UnitZ, seat)));
        long now = Environment.TickCount64;
        if (inputs.Pitch != 0 || inputs.RollLeft != 0 || inputs.RollRight != 0 || ownPitch > StillRate || ownRoll > StillRate)
            _lastHandsOn = now;
        if (now - _lastHandsOn < HandsOffMs)
        {
            _waiting = $"you're steering (pitch {ownPitch:0.000}, roll {ownRoll:0.000} rad/s)";
            return;
        }

        if (!data.TryGet<GravityEffectData>(out var gravity) || gravity.GravitySum.Length() < MinGravity)
        {
            _waiting = "no gravity here";
            return;
        }

        WorldTransform gridTransform = data.GetWorldTransform();
        // The cockpit's "up", in the world: the grid's orientation, then the cockpit's place on the grid.
        Quaternion cockpit = gridTransform.Orientation * seat;
        Vector3 up = Vector3.Normalize(Vector3.Transform(Vector3.UnitY, cockpit));
        Vector3 skyward = Vector3.Normalize(-gravity.GravitySum);

        // Turning about (up × skyward) tips "up" towards the sky. That axis is always at right
        // angles to "up", so it never adds any yaw.
        Vector3 axis = Vector3.Cross(up, skyward);
        float sin = axis.Length();
        float angle = MathF.Atan2(sin, Vector3.Dot(up, skyward));
        if (sin < 1e-5f || angle < 0.002f)
        {
            _waiting = "level";                      // already level (within about 0.1°)
            return;
        }
        float rate = MathF.Min(MaxRate, angle * Gain * (float)Settings.Strength);
        Vector3 turnWorld = axis / sin * rate;

        // The gyroscopes take the turn in the grid's own directions.
        Vector3 turnLocal = WorldTransform.TransformDirectionInv(turnWorld, gridTransform);
        if (!turnLocal.IsValid())
            return;
        control.TargetAngularVelocity += turnLocal;
        data.Set(control);
        _waiting = null;
        Interlocked.Exchange(ref _lastSteered, now);

        if (!_loggedActive) { _loggedActive = true; Log.Write("Auto-level is steering a ship."); }
    });
}
