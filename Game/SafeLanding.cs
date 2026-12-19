// =====================================================================================
// Game\SafeLanding.cs - "safe landing": a top speed near the ground
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When safe landing is switched on (I, or the settings page), the ship you're flying can't
//   go faster than 15 m/s while it's less than 100 m above the ground (both changeable).
//
//   It doesn't grab the ship. The game already has a "speed limit" that its thrusters obey:
//   above the limit they brake, and they won't push you faster. Safe landing simply gives
//   the game that limit while you're low, so the ship's own thrusters do the braking,
//   smoothly. If your inertia dampeners are off, it switches dampening on only while you're
//   over the limit, or the thrusters wouldn't brake.
//
//   "Low" means below the set height above the GROUND, as the ground altimeter measures it
//   (never sea level). It starts exactly there - unless "look-ahead" is switched on: then,
//   coming down fast, it also starts braking higher up, early enough to be at the top speed
//   by the set height (assuming the ship can brake at about 6 m/s²). Below the set height it
//   always limits either way.
//
//   Only the ship YOU are flying is affected (it must be where you are AND moving like you),
//   and only while you're flying it. The limit is on your total speed - climbing and flying
//   sideways too - and it also applies with the cockpit's speed boost on. The flight
//   HUD shows "SAFE LANDING ON/OFF", and "SAFE LANDING - LIMITING TO 15 m/s" while it's
//   holding you back.
//
// HOW
//   1. The ground altimeter (Game\GroundAltimeter.cs) measures your height above the ground
//      ten times a second and hands it here, with where the ship is and which way is down.
//   2. The game works out every ship's thrust in one place (ThrustComponent.ComputeThrust),
//      many times a second. Just before it does, this checks: is this the ship you're flying
//      (it's where the altimeter last measured), is the height fresh, and are you low enough?
//      If so it hands the game a speed limit for this one calculation. Nothing is stored in
//      the ship or in your save.
//
// THREADS
//   Step 1 runs where the game updates its HUD figures; step 2 runs on the game's worker
//   threads, so it only reads one small snapshot and a few numbers - no locks, no searching.
//
// ON A SERVER (works everywhere)
//   On a dedicated or someone else's server, the ship's thrust is worked out on the server,
//   which doesn't have the plugin. So safe landing ALSO works the way you would by hand: your
//   cockpit tells the server which thrust keys you're pressing (a "movement" value), and
//   while you're low and too fast, safe landing changes that value - it lets go of any key
//   that would make you faster and "presses" thrust against your motion, harder the faster
//   you are. As soon as you're back under the limit, your own keys go through untouched.
//   This runs on your PC only, every game tick while you're in the cockpit.
// =====================================================================================
using System.Runtime.InteropServices;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core.Game.Data;
using System.Reflection;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static unsafe class SafeLanding
{
    /// <summary>The height reading is used only while this fresh (ms).</summary>
    private const long FreshMs = 500;
    /// <summary>
    /// How close (m) a ship's centre must be to where the altimeter measured to count as "your"
    /// ship (a big ship's centre can be far from its cockpit). It must also be moving at your
    /// speed, so only your ship - and anything docked to it - is affected.
    /// </summary>
    private const double SameShipMetres = 200;
    /// <summary>The braking the optional look-ahead assumes (m/s²). Most ships can do better.</summary>
    private const double AssumedBraking = 6;

    private static Feature _feature = null!;

    /// <summary>One height reading from the altimeter: never changed once made, so threads can share it.</summary>
    private sealed record Reading(Vector3D Position, Vector3 Down, float Ground, long Time, Vector3? Velocity);
    private static volatile Reading? _reading;
    /// <summary>A ship whose speed differs from yours by more than this (m/s) isn't yours.</summary>
    private const float SameShipSpeed = 8;

    // A copy of the settings, kept in plain fields so the thrust step never takes a lock.
    private static volatile bool _on;
    private static float _limit = 15, _height = 100;
    private static bool _lookAhead;

    // The speed limit and "dampening on" handed to the game. They live in memory of their own
    // (allocated once, never moved or freed while the game runs), because the game reads them
    // by address. The game only reads them; only this file writes them.
    private static SoftSpeedLimitData* _limitData;
    private static DampeningData* _dampening;

    // For the HUD: when it last held the ship back.
    private static long _limitingUntil;
    private static bool _loggedFirst, _loggedApplied;

    public static void Declare(Feature f)
    {
        _feature = f;
        f.Prefix(typeof(ThrustComponent), "ComputeThrust", typeof(SafeLanding), nameof(ThrustPrefix));
    }

    private static Feature _clientFeature = null!;
    private static FieldInfo? _observedBlock;    // CockpitInputHandlerComponent._observedBlock

    /// <summary>The braking done from your PC, for servers (Game\Hooks.cs: "Safe landing (servers)").</summary>
    public static void DeclareClient(Feature f)
    {
        _clientFeature = f;
        // Both run every tick while you're in a cockpit: the first in normal steering, the
        // second in target-based gyro mode.
        f.Postfix(typeof(CockpitInputHandlerComponent), "UpdateRotationData", typeof(SafeLanding), nameof(CockpitPostfix));
        f.Postfix(typeof(CockpitInputHandlerComponent), "ComputeReticlePositioning", typeof(SafeLanding), nameof(CockpitPostfix));
        _observedBlock = f.NeedField(typeof(CockpitInputHandlerComponent), "_observedBlock");
    }

    /// <summary>Called once at start-up, after the features are installed.</summary>
    public static void Init()
    {
        if (_limitData == null)
        {
            _limitData = (SoftSpeedLimitData*)NativeMemory.AllocZeroed((nuint)sizeof(SoftSpeedLimitData));
            _dampening = (DampeningData*)NativeMemory.AllocZeroed((nuint)Math.Max(1, sizeof(DampeningData)));
        }
        Settings.Changed += ReadSettings;
        ReadSettings();
    }

    private static void ReadSettings()
    {
        _limit = (float)Settings.LandingSpeed;
        _height = (float)Settings.LandingHeight;
        _lookAhead = Settings.LandingLookAhead;
        if (_limitData != null) _limitData->Speed = _limit;
        _on = Settings.SafeLanding;
        UpdateHud();
    }

    public static bool On => _on;

    /// <summary>Tap of the safe landing key (game thread).</summary>
    public static void Toggle()
    {
        if (!_feature.On && !_clientFeature.On)
        {
            FlightStatus.Flash("SAFE LANDING UNAVAILABLE (see log)");
            return;
        }
        Settings.SetSafeLanding(!Settings.SafeLanding);     // ReadSettings runs from Changed
        FlightStatus.Flash(_on ? "SAFE LANDING ON" : "SAFE LANDING OFF", 1500);
        Log.Write(_on ? "Safe landing switched on." : "Safe landing switched off.");
    }

    /// <summary>The ground altimeter's latest reading for the ship you're flying.</summary>
    public static void Report(Vector3D position, Vector3 down, float ground)
    {
        if (!float.IsFinite(ground)) { _reading = null; return; }
        long now = Environment.TickCount64;
        // Your ship's velocity, from where it was at the last reading (if that was recent).
        Vector3? velocity = null;
        if (_reading is { } prev && now - prev.Time is > 40 and < 500)
        {
            var moved = position - prev.Position;
            velocity = (Vector3)(moved * (1000.0 / (now - prev.Time)));
        }
        _reading = new Reading(position, down, ground, now, velocity);
    }

    /// <summary>Ten times a second, from the HUD: the line it should show.</summary>
    public static void UpdateHud()
    {
        if (!_feature.On && !_clientFeature.On) { FlightStatus.Landing = null; return; }
        FlightStatus.Landing = !_on ? "SAFE LANDING OFF"
            : Environment.TickCount64 < Interlocked.Read(ref _limitingUntil) ? $"SAFE LANDING - LIMITING TO {_limit:0} m/s"
            : "SAFE LANDING ON";
    }

    /// <summary>
    /// Runs just before the game works out one ship's thrust. Only ever ADDS a speed limit
    /// (never raises one the ship already has) for this one calculation.
    /// </summary>
    private static void ThrustPrefix(in WorldTransform worldTransform, in RigidBodyData rigidBodyData,
        ref Optional<SoftSpeedLimitData> speedLimit, ref Optional<DampeningData> dampeningData)
    {
        if (!_on || _limitData == null || _reading is not { } r)
            return;
        long now = Environment.TickCount64;
        if (now - r.Time > FreshMs)
            return;
        // Is this the ship you're flying? (It's where the altimeter just measured.)
        var d = worldTransform.Position - r.Position;
        if (d.X * d.X + d.Y * d.Y + d.Z * d.Z > SameShipMetres * SameShipMetres)
            return;

        Vector3 v = rigidBodyData.LinearVelocity;
        // ...and moving like your ship? (So another ship flying or parked near you isn't slowed.)
        if (r.Velocity is not { } yours || (v - yours).LengthSquared() > SameShipSpeed * SameShipSpeed)
            return;
        float limit = _limit;
        // Only below the set height above the GROUND (the ground altimeter's reading, not sea level).
        if (r.Ground > StartHeight(v, r.Down, limit))
            return;

        if (!speedLimit.HasValue || speedLimit.Value.Speed > limit)
            speedLimit = _limitData;
        if (!_loggedApplied)
        {
            // Where the ship's thrust is worked out on this PC (single player, hosting, or the
            // game predicting your own ship), so the limit is handed over here.
            _loggedApplied = true;
            Log.Write($"Safe landing handed the game a {_limitData->Speed:0.#} m/s limit on this PC (first time this session; {r.Ground:0} m above the ground, speed {v.Length():0.#} m/s).");
        }
        bool over = v.LengthSquared() > limit * limit;
        if (over && !dampeningData.HasValue)
            dampeningData = _dampening;                 // the game only brakes to a limit with dampening on
        if (over)
        {
            Interlocked.Exchange(ref _limitingUntil, now + 400);
            if (!_loggedFirst) { _loggedFirst = true; Log.Write("Safe landing is limiting speed (first time this session)."); }
        }
    }

    // ---------------------------------------------------------------- braking from your PC

    // The movement value as YOU last set it with your keys, and what safe landing last wrote
    // instead. If the game's value differs from what we wrote, you pressed or released a key.
    private static Vector3 _player;
    private static Vector3? _written;
    private static object? _writtenFor;

    /// <summary>
    /// Every tick in the cockpit (your PC): while you're low and too fast, adjusts the movement
    /// value the cockpit sends to the server; otherwise puts your own keys back.
    /// </summary>
    private static void CockpitPostfix(CockpitInputHandlerComponent __instance) => _clientFeature.Run(() =>
    {
        if (_observedBlock!.GetValue(__instance) is not CubeBlockComponent block || block.Grid is not { } grid)
            return;
        var data = grid.Entity.Data;
        if (!data.TryGet<ControlData>(out var control))
            return;

        // Whose value is it? If it isn't what we wrote (or it's a different ship), it's yours.
        if (_written is not { } w || !ReferenceEquals(_writtenFor, grid) || control.Movement != w)
        {
            _player = control.Movement;
            _written = null;
        }

        Vector3? want = Brake(data.GetWorldTransform(), _player);
        if (want is not { } m)
        {
            if (_written != null)
            {
                data.Set(new ControlData { Movement = _player, Rotation = control.Rotation });   // your keys, untouched
                _written = null;
            }
            return;
        }
        // The HUD says LIMITING for as long as it's braking (not only when the value changes).
        Interlocked.Exchange(ref _limitingUntil, Environment.TickCount64 + 400);
        if (_written is { } prev && prev == m)
            return;
        data.Set(new ControlData { Movement = m, Rotation = control.Rotation });
        _written = m;
        _writtenFor = grid;
        if (!_loggedClient) { _loggedClient = true; Log.Write("Safe landing is braking through the cockpit's thrust input (first time this session)."); }
    });

    private static bool _loggedClient;

    /// <summary>
    /// The movement value to send instead of yours, or null to leave yours alone. Values are
    /// thrust per direction in the ship's own frame, -1..1 (1 = full thrust that way).
    /// </summary>
    /// <summary>
    /// The height above the ground where limiting starts: the set height, or with look-ahead on
    /// and coming down faster than the limit, higher - early enough to slow to the limit by the
    /// set height, braking at about 6 m/s².
    /// </summary>
    private static float StartHeight(Vector3 velocity, Vector3 down, float limit)
    {
        if (!_lookAhead)
            return _height;
        float downSpeed = Vector3.Dot(velocity, down);
        return downSpeed > limit ? _height + (float)((downSpeed * downSpeed - limit * limit) / (2 * AssumedBraking)) : _height;
    }

    private static Vector3? Brake(WorldTransform ship, Vector3 player)
    {
        if (!_on || _reading is not { } r || r.Velocity is not { } v)
            return null;
        if (Environment.TickCount64 - r.Time > FreshMs)
            return null;
        float limit = _limit;
        if (r.Ground > StartHeight(v, r.Down, limit))
            return null;                                   // above the set height off the ground

        float speed = v.Length();
        if (speed < limit - 1 || speed < 0.1f)
            return null;                                   // comfortably under: your keys as they are
        Vector3 dir = Keen.VRage.Core.WorldTransform.TransformDirectionInv(v / speed, ship);   // your motion, in the ship's frame

        // Let go of any key pushing you the way you're already going...
        Vector3 m = player;
        float along = Vector3.Dot(m, dir);
        if (along > 0)
            m -= dir * along;
        // ...and, over the limit, thrust against the motion: gently just over, fully when well over.
        float over = speed - limit;
        if (over > 0)
            m -= dir * Math.Clamp(over / 4f, 0.2f, 1f);
        m = new Vector3(Math.Clamp(m.X, -1f, 1f), Math.Clamp(m.Y, -1f, 1f), Math.Clamp(m.Z, -1f, 1f));
        return m == player ? null : m;
    }
}
