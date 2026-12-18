// =====================================================================================
// Game\AutoLevel.cs - keeps the ship level with the ground while you fly
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When auto-level is on and you're piloting a ship in gravity, the ship is turned so the
//   cockpit's "up" points straight up (away from the planet): no nose-up/nose-down tilt and
//   no roll. Turning left and right (yaw) is left completely to you.
//
//   It works like a rubber band: while you pitch or roll, it lets go completely; the moment you
//   let go, it pulls the ship straight back to level. (The game's own steering normally keeps
//   turning for a moment after you let go; auto-level cuts that short.)
//
// HOW - the game has two steering modes, and auto-level works with both:
//
//   Normal steering: every game tick the cockpit works out how fast you want the ship to
//   turn and hands that to the gyroscopes. Straight after, when you're hands-off, this
//   replaces the pitch and roll part of that turn with a turn towards level (the further from
//   level, the faster, up to a limit), and keeps your yaw.
//
//   Target-based gyro mode: the cockpit keeps a "target direction" the gyroscopes steer the
//   ship to. Straight after the cockpit updates it, when you're hands-off, this swings that
//   target towards level, keeping the direction you're heading in. The gyroscopes then do the
//   steering, as they would for your own aiming.
//
//   Both values are the ones the game itself sends to the server, so it works the same in
//   single player and on servers.
// =====================================================================================
using System.Diagnostics;
using System.Reflection;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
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
    /// <summary>Normal steering: how fast to turn per radian off level (rad/s per rad), before the strength setting.</summary>
    private const float Gain = 2.0f;
    /// <summary>Normal steering: fastest it ever turns the ship on its own (rad/s, about 57°/s).</summary>
    private const float MaxRate = 1.0f;
    /// <summary>Target mode: how quickly the target swings to level (per second), before the strength setting.</summary>
    private const float TargetGain = 6.0f;
    /// <summary>
    /// How long after your last pitch/roll input you still count as steering (ms). Just long
    /// enough to bridge the odd frame with no mouse movement mid-turn, short enough to feel instant.
    /// </summary>
    private const long GraceMs = 80;

    private static Feature _feature = null!, _targetFeature = null!;
    private static FieldInfo? _observedBlock, _movementInputs;

    private static volatile bool _on;
    private static long _lastHandsOn;
    private static long _lastSeated;                 // last time the cockpit's steering ran (ms)
    private static long _lastSteered;                // last time auto-level turned the ship (ms)
    private static long _lastTargetTicks;            // last target-mode update (Stopwatch ticks)
    private static bool _loggedActive, _loggedHook, _loggedTargetHook;

    // Why auto-level isn't turning the ship right now (null = it is, or it's off). Shown on the
    // HUD and logged when it changes, so "it doesn't work" always comes with a reason.
    private static volatile string? _waiting;
    private static string? _loggedWaiting;

    public static bool On => _on;

    /// <summary>Are you piloting a ship right now (the cockpit's steering ran in the last second)?</summary>
    public static bool Seated => Environment.TickCount64 - Interlocked.Read(ref _lastSeated) < 1000;

    /// <summary>Normal steering (Game\Hooks.cs: "Auto-level").</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        f.Postfix(typeof(CockpitInputHandlerComponent), "UpdateRotationData", typeof(AutoLevel), nameof(UpdateRotationPostfix));
        _observedBlock = f.NeedField(typeof(CockpitInputHandlerComponent), "_observedBlock");
        _movementInputs = f.NeedField(typeof(CockpitInputHandlerComponent), "_movementInputs");
    }

    /// <summary>Target-based gyro mode (Game\Hooks.cs: "Auto-level (target-based gyro)").</summary>
    public static void DeclareTarget(Feature f)
    {
        _targetFeature = f;
        f.Postfix(typeof(CockpitInputHandlerComponent), "ComputeReticlePositioning", typeof(AutoLevel), nameof(TargetPostfix));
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
            !Seated ? "not piloting"
            : now - Interlocked.Read(ref _lastSteered) < 1000 ? null
            : _waiting;
        FlightStatus.Steady = why == null || why == "level" || why == "you're steering" ? "AUTO-LEVEL ON" : $"AUTO-LEVEL ON - {why}";
        if (why != _loggedWaiting)
        {
            _loggedWaiting = why;
            if (why != null && why != "level" && why != "you're steering")
                Log.Write($"Auto-level is on but not turning the ship: {why}.");
        }
    });

    // ---------------------------------------------------------------------------------
    // Shared checks
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// The ship, cockpit and sky direction, if auto-level should act this tick; null if not
    /// (and <see cref="_waiting"/> says why). "Should act" = on, in gravity, and you're not
    /// pitching or rolling yourself.
    /// </summary>
    private static (CubeBlockComponent Block, CubeGridComponent Grid, Vector3 Skyward)? Ready(CockpitInputHandlerComponent cockpit)
    {
        long now = Environment.TickCount64;
        Interlocked.Exchange(ref _lastSeated, now);
        if (!_on)
            return null;
        if (_observedBlock!.GetValue(cockpit) is not CubeBlockComponent block || block.Grid is not { } grid)
            return null;

        var inputs = (MovementInputs)_movementInputs!.GetValue(cockpit)!;
        if (inputs.Pitch != 0 || inputs.RollLeft != 0 || inputs.RollRight != 0)
            _lastHandsOn = now;
        if (now - _lastHandsOn < GraceMs)
        {
            _waiting = "you're steering";
            return null;
        }

        if (!grid.Entity.Data.TryGet<GravityEffectData>(out var gravity) || gravity.GravitySum.Length() < MinGravity)
        {
            _waiting = "no gravity here";
            return null;
        }
        return (block, grid, Vector3.Normalize(-gravity.GravitySum));
    }

    private static void Steered()
    {
        _waiting = null;
        Interlocked.Exchange(ref _lastSteered, Environment.TickCount64);
        if (!_loggedActive) { _loggedActive = true; Log.Write("Auto-level is steering a ship."); }
    }

    // ---------------------------------------------------------------------------------
    // Normal steering
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Runs right after the cockpit has set how fast you want the ship to turn this tick.
    /// When you're hands-off, swaps the pitch/roll part of that turn for a turn towards level.
    /// </summary>
    private static void UpdateRotationPostfix(CockpitInputHandlerComponent __instance) => _feature.Run(() =>
    {
        if (!_loggedHook) { _loggedHook = true; Log.Write("Cockpit steering seen (normal steering)."); }
        if (Ready(__instance) is not var (block, grid, skyward))
            return;

        var data = grid.Entity.Data;
        if (!data.TryGet<AngularControlData>(out var control))
            return;
        Quaternion seat = block.Data.GetRelativeTransform().Orientation;   // the cockpit's place on the grid
        WorldTransform gridTransform = data.GetWorldTransform();

        // Keep only the yaw part of the game's own turn (in the grid's directions). The pitch and
        // roll it would still be doing - the game's steering fades out slowly after you let go -
        // is dropped: that's the "rubber band".
        Vector3 yawAxis = Vector3.Transform(Vector3.UnitY, seat);
        Vector3 keep = yawAxis * Vector3.Dot(control.TargetAngularVelocity, yawAxis);

        // The cockpit's "up", in the world: the grid's orientation, then the cockpit's place on it.
        Vector3 up = Vector3.Normalize(Vector3.Transform(Vector3.UnitY, gridTransform.Orientation * seat));

        // Turning about (up × skyward) tips "up" towards the sky. That axis is always at right
        // angles to "up", so it never adds any yaw.
        Vector3 axis = Vector3.Cross(up, skyward);
        float sin = axis.Length();
        float angle = MathF.Atan2(sin, Vector3.Dot(up, skyward));
        Vector3 turnLocal = Vector3.Zero;
        bool level = sin <= 1e-5f || angle <= 0.002f;   // within about 0.1°
        if (!level)
        {
            float rate = MathF.Min(MaxRate, angle * Gain * (float)Settings.Strength);
            turnLocal = WorldTransform.TransformDirectionInv(axis / sin * rate, gridTransform);
            if (!turnLocal.IsValid())
                return;
        }

        control.TargetAngularVelocity = keep + turnLocal;
        data.Set(control);
        if (level)
            _waiting = "level";
        else
            Steered();
    });

    // ---------------------------------------------------------------------------------
    // Target-based gyro mode
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Runs right after the cockpit has updated the direction the gyroscopes steer the ship to.
    /// When you're hands-off, swings that direction towards level, keeping your heading.
    /// </summary>
    private static void TargetPostfix(CockpitInputHandlerComponent __instance) => _targetFeature.Run(() =>
    {
        if (!_loggedTargetHook) { _loggedTargetHook = true; Log.Write("Cockpit steering seen (target-based gyro mode)."); }
        long ticks = Stopwatch.GetTimestamp();
        float dt = Math.Clamp((float)((ticks - _lastTargetTicks) / (double)Stopwatch.Frequency), 0f, 0.05f);
        _lastTargetTicks = ticks;

        if (Ready(__instance) is not var (block, grid, skyward))
            return;
        var data = grid.Entity.Data;
        if (!data.TryGet<TargetControlData>(out var target))
            return;

        // The game keeps the target for the ship as a whole; the cockpit's target is that plus
        // the cockpit's place on the ship (exactly as the game itself works it out).
        Quaternion rel = target.RelativeCockpitOrientation;
        Quaternion cockpitTarget = target.TargetOrientation * rel;
        Vector3 forward = cockpitTarget.GetForward();
        Vector3 up = cockpitTarget.GetUp();

        // Level = the same heading, nose on the horizon, cockpit up pointing at the sky.
        Vector3 flat = forward - skyward * Vector3.Dot(forward, skyward);
        if (flat.LengthSquared() < 0.0025f)
            flat = -up - skyward * Vector3.Dot(-up, skyward);   // pointing straight up/down: heading from the cockpit's "down"
        if (flat.LengthSquared() < 0.0025f)
            return;
        float off = MathF.Acos(Math.Clamp(Vector3.Dot(up, skyward), -1f, 1f));
        if (off < 0.002f)
        {
            _waiting = "level";
            return;
        }
        Quaternion level = Quaternion.CreateFromForwardUp(Vector3.Normalize(flat), skyward);

        // Swing part of the way each tick: smooth, and the same feel at any frame rate.
        float k = 1f - MathF.Exp(-dt * TargetGain * (float)Settings.Strength);
        Quaternion next = Quaternion.Slerp(cockpitTarget, level, k);
        if (!float.IsFinite(next.W))
            return;

        target.TargetOrientation = next * Quaternion.Inverse(rel);
        // The aim point that goes with the target direction, as the game sets it.
        target.ControlInputVector = block.Data.GetWorldTransform().Position + next.GetForward() * target.TargetingDistanceInM;
        data.Set(target);
        Steered();
    });
}
