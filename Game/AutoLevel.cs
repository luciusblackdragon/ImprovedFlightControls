// =====================================================================================
// Game\AutoLevel.cs - keeps the ship level with the ground while you fly
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When auto-level is on and you're piloting a ship (or flying as a character with the
//   jetpack) in gravity - a planet's, or a station's gravity generators - it keeps the wings level:
//   it takes out any ROLL, so the cockpit is never tipped to one side. Where the nose points -
//   up, down, left, right (pitch and yaw) - is left completely to you.
//
//   It works like a rubber band: while you roll, it lets go completely; the moment you let
//   go, it rolls the ship straight back to level. (The game's own steering normally keeps
//   rolling for a moment after you let go; auto-level cuts that short.) With the nose pointing
//   nearly straight up or down there's no "level" for the wings, so it waits.
//
// HOW - the game has two steering modes, and auto-level works with both:
//
//   Normal steering: every game tick the cockpit works out how fast you want the ship to
//   turn and hands that to the gyroscopes. Straight after, when you're not rolling, this
//   replaces the roll part of that turn with a roll back to level (the further from level,
//   the faster, up to a limit), and keeps your pitch and yaw.
//
//   Target-based gyro mode: the cockpit keeps a "target direction" the gyroscopes steer the
//   ship to. Straight after the cockpit updates it, when you're not rolling, this rolls that
//   target back to wings-level, keeping where the nose points. The gyroscopes then do the
//   rest, as they would for your own aiming.
//
//   Character with jetpack: the game sends your character's movement keys as "inputs" (how
//   hard each key is pressed). When you're not rolling, this sets the roll input itself -
//   like holding the roll key, gently, less and less as you come level.
//
//   All of these are the values the game itself sends to the server, so it works the same in
//   single player and on servers.
// =====================================================================================
using System.Diagnostics;
using System.Reflection;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.Game2.Client.WorldObjects.Character;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Gravity;
using Keen.VRage.DCS.Components;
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

    /// <summary>Character: the game's own roll input for a held roll key (from its content files).</summary>
    private const float CharacterFullRoll = 0.025f;
    /// <summary>Character: how hard to roll per radian off level, as a share of a held roll key.</summary>
    private const float CharacterGain = 3.0f;

    private static Feature _feature = null!, _targetFeature = null!, _characterFeature = null!;
    private static FieldInfo? _observedBlock, _movementInputs;
    private static FieldInfo? _charPlayers, _charMovement, _charInputs, _charRecoil;
    private static bool _charWrote, _loggedCharacterHook;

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

    /// <summary>Flying as a character with the jetpack (Game\Hooks.cs: "Auto-level (character)").</summary>
    public static void DeclareCharacter(Feature f)
    {
        _characterFeature = f;
        f.Postfix(typeof(CharacterMovementControlComponent), "ComposeRecoilControlInput", typeof(AutoLevel), nameof(CharacterPostfix));
        _charPlayers = f.NeedField(typeof(CharacterMovementControlComponent), "_players");
        _charMovement = f.NeedField(typeof(CharacterMovementControlComponent), "_movementComponent");
        _charInputs = f.NeedField(typeof(CharacterMovementControlComponent), "_movementInputs");
        _charRecoil = f.NeedField(typeof(CharacterMovementControlComponent), "_recoilApplied");
    }


    /// <summary>Tap of the auto-level key, or its switch on the settings page (game thread). Not saved between games.</summary>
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
            !Seated ? "not flying a ship or jetpack"
            : now - Interlocked.Read(ref _lastSteered) < 1000 ? null
            : _waiting;
        FlightStatus.Steady = why == null || why == "level" || why == "you're rolling" ? "AUTO-LEVEL ON" : $"AUTO-LEVEL ON - {why}";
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
    /// rolling yourself.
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
        if (inputs.RollLeft != 0 || inputs.RollRight != 0)          // only rolling counts: pitch and yaw are always yours
            _lastHandsOn = now;
        if (now - _lastHandsOn < GraceMs)
        {
            _waiting = "you're rolling";
            return null;
        }

        // The cockpit's spot in the world: where a station's gravity is measured, if it comes to that.
        WorldTransform gridTransform = grid.Entity.Data.GetWorldTransform();
        Vector3D seat = WorldTransform.Transform((Vector3D)block.Data.GetRelativeTransform().Position, gridTransform);
        if (Gravity(grid.Entity, seat) is not Vector3 down)
        {
            _waiting = "no gravity here";
            return null;
        }
        return (block, grid, -down);
    }

    /// <summary>
    /// Which way is down for this ship or character, as a direction; null if there is no
    /// gravity to speak of. A planet's gravity (the game's own reading) comes first. Where
    /// that is too weak, a station's gravity generators are counted too: the game doesn't
    /// let them pull on ships or jetpack flight, but their "down" is still the one to level to.
    /// </summary>
    private static Vector3? Gravity(Entity entity, Vector3D position)
    {
        Vector3 pull = entity.Data.TryGet<GravityEffectData>(out var gravity) ? gravity.GravitySum : Vector3.Zero;
        if (pull.Length() < MinGravity)
            pull += StationGravity.At(entity.Scene, position);
        return pull.IsValid() && pull.Length() >= MinGravity ? Vector3.Normalize(pull) : null;
    }

    /// <summary>Notes that auto-level just turned the ship (clears the "why not" reason).</summary>
    private static void Steered()
    {
        _waiting = null;
        Interlocked.Exchange(ref _lastSteered, Environment.TickCount64);
        if (!_loggedActive) { _loggedActive = true; Log.Write("Auto-level is levelling (first time this session)."); }
    }

    // ---------------------------------------------------------------------------------
    // The levelling maths (shared)
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// How far the cockpit is rolled away from wings-level, in radians, as a turn about its
    /// forward direction (positive = turn that way by this much to level). Null when the nose
    /// points nearly straight up or down, where "level wings" has no meaning.
    /// Only roll is measured: the nose's up/down angle (pitch) is yours and is never touched.
    /// </summary>
    private static float? RollError(Vector3 forward, Vector3 up, Vector3 skyward)
    {
        // "Level" up = straight up, tipped forward/back so it's at right angles to the nose.
        Vector3 levelUp = skyward - forward * Vector3.Dot(skyward, forward);
        if (levelUp.LengthSquared() < 0.07f)     // nose within ~15° of straight up/down
            return null;
        levelUp = Vector3.Normalize(levelUp);
        return MathF.Atan2(Vector3.Dot(Vector3.Cross(up, levelUp), forward), Vector3.Dot(up, levelUp));
    }

    // ---------------------------------------------------------------------------------
    // Normal steering
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Runs right after the cockpit has set how fast you want the ship to turn this tick.
    /// When you're not rolling, swaps the roll part of that turn for a turn back to wings-level.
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
        Quaternion cockpit = gridTransform.Orientation * seat;              // the cockpit, in the world
        Vector3 forward = Vector3.Normalize(Vector3.Transform(Vector3.Forward, cockpit));
        Vector3 up = Vector3.Normalize(Vector3.Transform(Vector3.UnitY, cockpit));

        if (RollError(forward, up, skyward) is not float angle)
        {
            _waiting = "nose straight up or down";
            return;
        }

        // Keep the game's own pitch and yaw; drop the roll it would still be doing (the game's
        // steering fades out slowly after you let go - that's the "rubber band").
        Vector3 rollAxis = Vector3.Transform(Vector3.UnitZ, seat);         // the cockpit's nose axis, in the grid
        Vector3 keep = control.TargetAngularVelocity - rollAxis * Vector3.Dot(control.TargetAngularVelocity, rollAxis);

        Vector3 turnLocal = Vector3.Zero;
        bool level = MathF.Abs(angle) <= 0.002f;  // within about 0.1°
        if (!level)
        {
            float rate = Math.Clamp(angle * Gain * (float)Settings.Strength, -MaxRate, MaxRate);
            turnLocal = WorldTransform.TransformDirectionInv(forward * rate, gridTransform);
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
    /// When you're not rolling, rolls that target back to wings-level, keeping where the nose points.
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

        if (RollError(forward, up, skyward) is not float angle)
        {
            _waiting = "nose straight up or down";
            return;
        }
        if (MathF.Abs(angle) <= 0.002f)
        {
            _waiting = "level";
            return;
        }

        // Same nose direction, wings level.
        Vector3 levelUp = Vector3.Normalize(skyward - forward * Vector3.Dot(skyward, forward));
        Quaternion level = Quaternion.CreateFromForwardUp(forward, levelUp);

        // Swing part of the way each tick: smooth, and the same feel at any frame rate.
        float k = 1f - MathF.Exp(-dt * TargetGain * (float)Settings.Strength);
        Quaternion next = Quaternion.Slerp(cockpitTarget, level, k);
        if (!float.IsFinite(next.W))
            return;

        target.TargetOrientation = next * Quaternion.Inverse(rel);
        data.Set(target);       // the nose doesn't move, so the aim point stays as the game set it
        Steered();
    });

    // ---------------------------------------------------------------------------------
    // Character with jetpack
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Runs every tick for your character, right after the game has sent its movement input
    /// (this step only changes anything when a weapon's recoil kicks). When you're flying with
    /// the jetpack in gravity and not rolling, this adds a roll input back towards level - as if
    /// you were holding the roll key, gently, the less the closer to level.
    /// </summary>
    private static void CharacterPostfix(CharacterMovementControlComponent __instance) => _characterFeature.Run(() =>
    {
        var me = __instance.Entity;
        var players = _charPlayers!.GetValue(__instance) as ClientPlayersSessionComponent;
        if (players?.LocalPlayerController?.GetTopControllable<CharacterControllableComponent>()?.Entity != me)
            return;                                   // not your character, or you're in a seat
        if (!_loggedCharacterHook) { _loggedCharacterHook = true; Log.Write("Character movement seen (auto-level can level the jetpack)."); }

        var inputs = (MovementInputs)_charInputs!.GetValue(__instance)!;

        // Not ours to change (off, on foot, recoil this tick): if we were adding roll, hand the
        // game back exactly what you're pressing, so the character never keeps rolling on its own.
        void Release()
        {
            if (!_charWrote) return;
            _charWrote = false;
            __instance.Data.UpdateControlData(in inputs, (Quaternion?)null);
        }

        long now = Environment.TickCount64;
        if (!_on) { Release(); return; }
        if (_charMovement!.GetValue(__instance) is not CharacterMovementComponent movement || movement.CurrentMovementState != CharacterMovementState.Jetpack)
        {
            Release();
            return;
        }
        Interlocked.Exchange(ref _lastSeated, now);
        if (_charRecoil!.GetValue(__instance) is true)
            return;                                   // the game has just added recoil to this tick's input

        if (inputs.RollLeft != 0 || inputs.RollRight != 0)
            _lastHandsOn = now;
        if (now - _lastHandsOn < GraceMs)
        {
            _waiting = "you're rolling";
            _charWrote = false;                       // the game has sent your own roll
            return;
        }
        WorldTransform where = me.Data.GetWorldTransform();
        if (Gravity(me, where.Position) is not Vector3 down)
        {
            _waiting = "no gravity here";
            Release();
            return;
        }

        Quaternion body = where.Orientation;
        if (RollError(body.GetForward(), body.GetUp(), -down) is not float angle)
        {
            _waiting = "nose straight up or down";
            Release();
            return;
        }

        // Positive = roll right. Full roll key at ~19° off, less and less as it comes level.
        float roll = Math.Clamp(angle * CharacterGain * (float)Settings.Strength, -1f, 1f) * CharacterFullRoll;
        if (MathF.Abs(angle) <= 0.002f)
            roll = 0;
        inputs.RollRight = roll > 0 ? roll : 0;
        inputs.RollLeft = roll < 0 ? -roll : 0;
        __instance.Data.UpdateControlData(in inputs, (Quaternion?)null);
        _charWrote = true;
        if (roll == 0)
            _waiting = "level";
        else
            Steered();
    });
}
