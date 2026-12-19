// =====================================================================================
// Game\SafeLanding.cs - "safe landing": a descent speed that gets slower as you get lower
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When safe landing is switched on (I, or Settings > Plugins), every height above the
//   ground has a safe DESCENT speed - the speed you can still slow down from, gently, before
//   you touch the ground. It shrinks all the way down:
//     at the ground    the "touchdown speed": 7 mph (about 3 m/s), a gentle landing
//     higher up        faster: about 14 mph at 10 m, 31 mph at 50 m, 45 mph at 100 m (with
//                      the normal braking of 2 m/s²; "braking" in the settings changes it)
//   So holding "down" from 200 m gives a firm descent that keeps slowing as you get lower,
//   right down to a soft touchdown, instead of building up speed you can't stop in time.
//
//   1. While you're coming down slower than that, your keys work as normal - except that,
//      as you get close to the safe speed, the "down" key is eased off, and at the safe
//      speed it does nothing. (Sideways, forward and up are never touched.)
//   2. If you're coming down FASTER than the safe speed (falling, or arriving fast from
//      higher up), it also thrusts upwards - gently just over, fully when well over.
//   3. As soon as you're back under it, your keys go through untouched.
//   Coming down steeply, it's your whole speed that's limited (the number on your
//   speedometer) - a tilted ship slides down at an angle, and that all counts. Flying nearly
//   level or climbing near the ground isn't limited.
//
//   "Height" is your height above the GROUND, from the plugin's ground altimeter (never sea
//   level). The flight HUD shows "SAFE LANDING ON/OFF", and "SAFE LANDING - MAX
//   31 mph" (the safe speed for where you are, in your speedometer's unit) while it's easing
//   off or braking. The setting is kept in miles per hour and shown in your speedometer's
//   unit; the sums in this file are in metres per second.
//
// HOW (works the same in single player and on any server)
//   Your cockpit tells the game which thrust keys you're pressing (a "movement" value; on a
//   server it's sent from your PC to the server). Every game tick while you're in the
//   cockpit, this adjusts that value the way you would by hand - letting go of "down" and
//   pressing "up" - and puts your own value back when it's no longer needed. The ship's own
//   thrusters do everything; nothing is stored in the ship or your save. This runs on your
//   PC only, so the server needs nothing.
//
// THREADS
//   The height comes from the ground altimeter (Game\GroundAltimeter.cs) ten times a second,
//   as one small read-only snapshot; the cockpit tick reads that snapshot and a few numbers.
// =====================================================================================
using System.Reflection;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class SafeLanding
{
    /// <summary>The height reading is used only while this fresh (ms).</summary>
    private const long FreshMs = 500;
    /// <summary>
    /// The altimeter measures from the cockpit, which sits a little above the ship's feet: this
    /// much height (m) counts as "on the ground" already.
    /// </summary>
    private const float Clearance = 3;

    // THE CONTROLLER IS CALM ON PURPOSE. On a server the ship's speed as seen from your PC
    // jumps about from reading to reading, and thrust takes a moment to arrive. Reacting
    // hard to each reading made the ship slow down, surge, slow down. So: the speed is
    // smoothed, the thrust follows it gently, and it never changes quickly.

    /// <summary>How much of each new speed reading is mixed into the smoothed speed (ten readings a second: about half a second of smoothing).</summary>
    private const float Smoothing = 0.25f;
    /// <summary>Thrust (0..1) per m/s the smoothed speed is over (or, when you hold "down", under) the safe speed.</summary>
    private const float NowGain = 0.1f;
    /// <summary>Thrust (0..1) the "hold" part gains per second for each m/s over the safe speed.</summary>
    private const float HoldGain = 0.12f;
    /// <summary>The thrust never changes faster than this (0..1 per second): no slamming on or off.</summary>
    private const float MaxChange = 1.5f;
    /// <summary>The safe speed is read for where you'll be this many seconds from now (heights are steady, so this is a safe way to look ahead).</summary>
    private const float HeightLead = 0.6f;
    /// <summary>With no "down" key held, it only steps in from this far (m/s) under the safe speed.</summary>
    private const float Margin = 1.5f;

    // The steady "hold" part of the thrust, the thrust last sent (+ = against your motion,
    // - = with it, i.e. descending), and when they were last updated.
    private static float _hold, _thrust;
    private static long _lastAdjust;

    /// <summary>One height reading from the altimeter: never changed once made, so threads can share it.</summary>
    private sealed record Reading(Vector3D Position, Vector3 Down, float Ground, long Time, Vector3? Velocity, Vector3? HudVelocity, Vector3? Smooth);
    private static volatile Reading? _reading;

    // A copy of the settings, kept in plain fields so the cockpit tick never takes a lock.
    private static volatile bool _on;
    private static volatile float _touchdown = 3, _braking = 2;

    // For the HUD: until when it's holding you back, and the safe speed it's holding you to.
    private static long _limitingUntil;
    private static volatile float _shownLimit;

    private static Feature _feature = null!;
    private static FieldInfo? _observedBlock;    // CockpitInputHandlerComponent._observedBlock

    public static void Declare(Feature f)
    {
        _feature = f;
        // Both run every tick while you're in a cockpit: the first in normal steering, the
        // second in target-based gyro mode.
        // These only note which ship you're flying: they run inside the game's own per-tick
        // work, where a change to your thrust keys isn't passed on to the server.
        f.Postfix(typeof(CockpitInputHandlerComponent), "UpdateRotationData", typeof(SafeLanding), nameof(CockpitPostfix));
        f.Postfix(typeof(CockpitInputHandlerComponent), "ComputeReticlePositioning", typeof(SafeLanding), nameof(CockpitPostfix));
        // The adjusting happens just before your PC's world ticks - the same place your own key
        // presses take effect - so it's used for thrust and sent to the server like a key press.
        f.Prefix(typeof(Scene), "Tick", typeof(SafeLanding), nameof(TickPrefix));
        _observedBlock = f.NeedField(typeof(CockpitInputHandlerComponent), "_observedBlock");
        // Leaving the seat (or the cockpit switching off): put your own keys back first, so
        // the ship isn't left with safe landing's thrust.
        f.Prefix(typeof(CockpitInputHandlerComponent), "Deactivate", typeof(SafeLanding), nameof(DeactivatePrefix));
    }

    /// <summary>Called once at start-up, after the features are installed.</summary>
    public static void Init()
    {
        Settings.Changed += ReadSettings;
        ReadSettings();
    }

    private static void ReadSettings()
    {
        _touchdown = (float)(Settings.LandingTouchdownMph / Settings.MphPerMs);   // kept in mph, worked with in m/s
        _braking = (float)Settings.LandingBraking;
        _on = Settings.SafeLanding;     // the HUD picks the change up within a tenth of a second
    }

    public static bool On => _on;

    /// <summary>Tap of the safe landing key (game thread).</summary>
    public static void Toggle()
    {
        if (!_feature.On)
        {
            FlightStatus.Flash("SAFE LANDING UNAVAILABLE (see log)");
            return;
        }
        Settings.SetSafeLanding(!Settings.SafeLanding);     // ReadSettings runs from Changed
        FlightStatus.Flash(_on ? "SAFE LANDING ON" : "SAFE LANDING OFF", 1500);
        Log.Write(_on ? "Safe landing switched on." : "Safe landing switched off.");
    }

    /// <summary>The ground altimeter's latest reading for the ship you're flying.</summary>
    public static void Report(Vector3D position, Vector3 down, float ground, Vector3? hudVelocity = null)
    {
        if (!float.IsFinite(ground)) { _reading = null; return; }
        long now = Environment.TickCount64;
        // Your ship's velocity, from where it was at the last reading (if that was recent).
        // Only used if the ship's own velocity can't be read.
        Vector3? velocity = null;
        Vector3? smooth = null;
        if (_reading is { } prev && now - prev.Time is > 40 and < 500)
        {
            var moved = position - prev.Position;
            velocity = (Vector3)(moved * (1000.0 / (now - prev.Time)));
            // The smoothed velocity: mostly the old value, a little of the new reading, so a
            // jumpy reading (common on a server) barely moves it.
            smooth = prev.Smooth is { } old ? old + (velocity.Value - old) * Smoothing : velocity;
        }
        _reading = new Reading(position, down, ground, now, velocity, hudVelocity, smooth);
    }

    /// <summary>
    /// Writes a speed (m/s) for the HUD. The HUD replaces this with the game's own way of
    /// writing speeds, so it matches your speedometer's unit (m/s, km/h or mph). UI thread only.
    /// </summary>
    public static Func<float, string> FormatSpeed { get; set; } = v => $"{v:0} m/s";

    /// <summary>Ten times a second, from the HUD: the line it should show.</summary>
    public static void UpdateHud()
    {
        if (!_feature.On) { FlightStatus.Landing = null; return; }
        FlightStatus.Landing = !_on ? "SAFE LANDING OFF"
            : Environment.TickCount64 < Interlocked.Read(ref _limitingUntil) ? $"SAFE LANDING - MAX {FormatSpeed(_shownLimit)}"
            : "SAFE LANDING ON";
    }

    /// <summary>
    /// The safe descent speed at this height above the ground (m/s): the touchdown speed at the
    /// ground, and above it the fastest descent that can still be slowed to the touchdown speed
    /// by the time you're down, braking at the set rate (v² = v₀² + 2·a·height).
    /// </summary>
    public static float SafeDescent(float ground, float touchdown, float braking)
    {
        float above = Math.Max(0, ground - Clearance);
        return MathF.Sqrt(touchdown * touchdown + 2 * braking * above);
    }

    // ---------------------------------------------------------------- the cockpit tick

    // The movement value as YOU last set it with your keys, and what safe landing last wrote
    // instead. If the game's value differs from what we wrote, you pressed or released a key.
    private static Vector3 _player;
    private static Vector3? _written;
    private static CubeGridComponent? _writtenFor;
    private static bool _logged;

    // The ship you're flying, the world (scene) it's in, and when the cockpit last said so.
    private static volatile CubeGridComponent? _flying;
    private static volatile Scene? _flyingScene;
    private static long _flyingSeen;
    /// <summary>The cockpit counts as left if it hasn't reported for this long (ms).</summary>
    private const long CockpitGoneMs = 300;

    /// <summary>Every tick in the cockpit (your PC): notes which ship you're flying.</summary>
    private static void CockpitPostfix(CockpitInputHandlerComponent __instance) => _feature.Run(() =>
    {
        if (_observedBlock!.GetValue(__instance) is not CubeBlockComponent block || block.Grid is not { } grid)
            return;
        _flyingScene = grid.Entity.Scene;
        _flying = grid;
        Interlocked.Exchange(ref _flyingSeen, Environment.TickCount64);
    });

    /// <summary>
    /// Just before a world ticks. For your PC's world, while you're in a cockpit: while you'd
    /// come down too fast, adjusts the movement value the cockpit hands the game (and the
    /// server); otherwise puts your own keys back. (The server's own world, in single player,
    /// is a different scene and is left alone.)
    /// </summary>
    private static void TickPrefix(Scene __instance) => _feature.Run(() =>
    {
        if (_flyingScene is not { } scene || !ReferenceEquals(scene, __instance))
            return;
        if (_flying is not { } grid || Environment.TickCount64 - Interlocked.Read(ref _flyingSeen) > CockpitGoneMs)
        {
            // Not in the cockpit any more: hand back your keys if we'd changed them.
            if (_written != null)
                Restore();
            return;
        }
        var data = grid.Entity.Data;
        if (!data.TryGet<ControlData>(out var control))
            return;

        // Flying a different ship now? Give the last one its own keys back first.
        if (_written != null && !ReferenceEquals(_writtenFor, grid))
            Restore();
        // Whose value is it? If it isn't (close to) what we wrote, it's yours.
        if (_written is not { } w || !Near(control.Movement, w))
        {
            _player = control.Movement;
            _written = null;
        }

        // The ship's own velocity if the game has it here; otherwise the altimeter's estimate.
        Vector3? velocity = data.TryGet<RigidBodyData>(out var body) ? body.LinearVelocity : null;
        Vector3? want = Adjust(data.GetWorldTransform(), velocity, _player);
        if (want is not { } m)
        {
            if (_written != null)
                Restore();                                 // your keys, untouched
            return;
        }
        // The HUD says MAX (speed) for as long as it's holding you back.
        Interlocked.Exchange(ref _limitingUntil, Environment.TickCount64 + 400);
        if (_written is { } prev && Near(prev, m))
            return;
        data.Set(new ControlData { Movement = m, Rotation = control.Rotation });
        _written = m;
        _writtenFor = grid;
        if (!_logged)
        {
            _logged = true;
            Log.Write($"Safe landing is easing your descent (first time this session): {_reading?.Ground ?? 0:0} m above the ground, safe descent {_shownLimit:0.#} m/s, keys {_player} -> {m}.");
        }
    });

    // Once a second while you're low and coming down with safe landing on: the numbers it's working from, in
    // the log, to help track down problems. (Only heights and speeds - nothing personal.)
    private static long _nextDiagnose;
    private static void Diagnose(Reading r, float speed, float limit, Vector3 player)
    {
        long now = Environment.TickCount64;
        if (now < _nextDiagnose || r.Ground > 400 || speed < 2)
            return;                                 // only while you're actually coming down
        _nextDiagnose = now + 300;                  // about three lines a second
        const float Mph = (float)Settings.MphPerMs;
        float raw = r.Velocity is { } x ? x.Length() * Mph : float.NaN;
        Log.Write($"Safe landing: {r.Ground:0} m up, safe {limit * Mph:0} mph, speed {speed * Mph:0} mph smoothed ({raw:0} last reading), "
            + $"thrust {_thrust:0.00} (hold {_hold:0.00}), keys {player}, sent {_written?.ToString() ?? "your keys"}.");
    }

    private static bool Near(Vector3 a, Vector3 b) => (a - b).LengthSquared() < 1e-6f;

    /// <summary>Puts your own movement value back on the ship safe landing last adjusted.</summary>
    private static void Restore()
    {
        var grid = _writtenFor;
        _written = null;
        _writtenFor = null;
        if (grid?.Entity.Data is { } data && data.TryGet<ControlData>(out var control))
            data.Set(new ControlData { Movement = _player, Rotation = control.Rotation });
    }

    /// <summary>Just before the cockpit stops handling your keys (leaving the seat, and so on).</summary>
    private static void DeactivatePrefix() => _feature.Run(() =>
    {
        _flying = null;
        _flyingScene = null;
        if (_written != null)
            Restore();
    });

    /// <summary>
    /// The movement value to use instead of yours, or null to leave yours alone. Values are
    /// thrust per direction in the ship's own frame, -1..1 (1 = full thrust that way).
    /// </summary>
    private static Vector3? Adjust(WorldTransform ship, Vector3? shipVelocity, Vector3 player)
    {
        if (!_on || _reading is not { } r || Environment.TickCount64 - r.Time > FreshMs || r.Down == default)
        {
            _hold = 0;                                       // off, or no fresh height: start afresh next time
            _thrust = 0;
            return null;
        }
        // Your velocity: worked out from how far the ship actually moved between the altimeter's
        // readings, smoothed over about half a second. If that isn't there yet, the game's own
        // figures.
        if ((r.Smooth ?? r.Velocity ?? r.HudVelocity ?? shipVelocity) is not { } v || !float.IsFinite(v.X))
            return null;
        float total = v.Length();                       // what your speedometer shows (smoothed)
        float descent = Vector3.Dot(v, r.Down);         // the straight-down part of it

        // WHAT is limited. Coming down steeply (a tilted ship slides down along its own "down"),
        // it's your whole speed - the number on the speedometer - and thrust works against the
        // way you're actually moving. Flying nearly level, only the downward part counts, so
        // skimming the ground isn't slowed. In between, a smooth blend of the two.
        float steep = total > 0.5f ? Math.Clamp((descent / total - 0.2f) / 0.3f, 0f, 1f) : 0f;
        float speed = descent + steep * (total - descent);
        Vector3 against = r.Down;
        if (steep > 0)
        {
            against = r.Down + (v / total - r.Down) * steep;
            float length = against.Length();
            against = length > 0.001f ? against / length : r.Down;
        }
        // That direction (down, or the way you're moving), in the ship's own frame.
        Vector3 down = Keen.VRage.Core.WorldTransform.TransformDirectionInv(against, ship);

        // The safe speed for where you'll be in a moment (so it starts slowing a little early).
        float limit = SafeDescent(r.Ground - Math.Max(0, descent) * HeightLead, _touchdown, _braking);
        Diagnose(r, speed, limit, player);

        // Are you asking to go down? (How much of your keys points that way.)
        float pushingDown = Vector3.Dot(player, down), pressed = player.Length();
        float asking = pushingDown > 0.05f ? Math.Min(pushingDown, 1f) : 0f;

        long nowTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        float dt = Math.Clamp((float)((nowTicks - _lastAdjust) / (double)System.Diagnostics.Stopwatch.Frequency), 0f, 0.1f);
        _lastAdjust = nowTicks;
        // Nothing to do: you're not asking to descend, and you're well under the safe speed.
        if (asking == 0 && speed < limit - Margin && _thrust <= 0.01f)
        {
            _hold = 0;
            _thrust = 0;
            return null;
        }
        _shownLimit = limit;

        // The thrust wanted along that direction: + against your motion (braking), - with it
        // (descending - only as far as your own "down" key asks). Two parts:
        //   - one that follows how far over or under the safe speed you are now;
        //   - a "hold" part that builds up slowly while you're over and eases off while under,
        //     until it's what this ship needs to stay at the safe speed (whatever its weight
        //     and thrusters, dampeners on or off).
        float over = speed - limit;                          // m/s; negative = under the safe speed
        if (asking == 0 && _thrust < 0)
            _thrust = 0;                                     // you let go of "down": stop descending thrust at once
        _hold = Math.Clamp(_hold + HoldGain * over * dt, -asking, 1f);
        float wanted = Math.Clamp(_hold + NowGain * over, -asking, 1f);
        // ...and it only ever changes gradually.
        _thrust += Math.Clamp(wanted - _thrust, -MaxChange * dt, MaxChange * dt);

        // Your keys, with the part that points that way taken out (safe landing is doing that
        // part now); keys pushing across it are left alone. Then safe landing's thrust.
        Vector3 m = player;
        if (asking > 0 && pressed > 0.001f)
            m *= 1 - Math.Clamp(pushingDown / pressed, 0f, 1f);
        m -= down * _thrust;

        m = new Vector3(Math.Clamp(m.X, -1f, 1f), Math.Clamp(m.Y, -1f, 1f), Math.Clamp(m.Z, -1f, 1f));
        return m == player ? null : m;
    }
}
