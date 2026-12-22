// =====================================================================================
// Game\CockpitZoom.cs - magnify the view while you pilot a ship
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   While you sit in a cockpit, HOLD the zoom key (\ unless you changed it) and turn the
//   mouse wheel: forward zooms in, back zooms out, in steps of 1x, 1.5x, 2x, 3x, 4x, 6x
//   and 8x. Let go of the key and the zoom stays, so you can fly zoomed in. TAP the key
//   (press and release without turning the wheel) to go straight back to normal.
//
//   It works in first and third person: both views use the same game camera, and the zoom
//   simply narrows that camera's field of view, like a telescope. The flight HUD shows the
//   zoom each time it changes.
//
//   While the zoom key is held, the mouse wheel does only the zoom: the game's own uses of
//   the wheel (moving the third-person camera in and out, stepping through the toolbar)
//   are held back for that moment. Let go of the key and the wheel works as normal again.
//
//   The zoom is switched off by itself within two or three seconds of leaving the seat, and it is not
//   saved: every flight starts at normal view.
//
// HOW IT HOOKS IN (for the curious)
//   The game's camera has its own way of setting a temporary field of view (used by the
//   game for aiming down a gun's sights): "SetCustomFOV", and "ResetCustomFOV" to go back.
//   This file uses exactly those. The camera is the one the cockpit's own steering code
//   already holds; that steering code runs every tick while you pilot, which is also how
//   this file knows you're in the seat. The wheel is read from the game's input, and its
//   game actions are held back by a hook on the one place every input action passes
//   through ("InputContext.Dispatch") - only for those two wheel actions, and only while
//   you hold the zoom key in a cockpit.
//
// THREADS
//   The wheel is read on the game's input step; the camera is changed only from the
//   cockpit's steering step (the game's own thread). They share two simple numbers.
// =====================================================================================
using System.Reflection;
using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.VRage.Core.Input;
using Keen.VRage.Input;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class CockpitZoom
{
    /// <summary>The zoom steps: how many times bigger things look. Step 0 is normal view.</summary>
    private static readonly float[] Steps = { 1f, 1.5f, 2f, 3f, 4f, 6f, 8f };

    /// <summary>
    /// After the cockpit's steering last ran, how long you still count as seated (ms). Long
    /// enough that a short freeze (an autosave, say) doesn't drop the zoom.
    /// </summary>
    private const long SeatedMs = 1500;

    // The game's own input actions that use the plain mouse wheel (from the game's content):
    // the third-person camera distance, and stepping to the next/previous toolbar slot.
    private static readonly Guid ThirdPersonZoomChange = Guid.Parse("7256c48a-ae15-42eb-80b4-3489e8a953ad");
    private static readonly Guid SelectAdjacentTile = Guid.Parse("d7e89256-139e-4394-ba9f-094829416245");

    private static Feature _feature = null!;
    private static FieldInfo? _cameraField;   // CockpitInputHandlerComponent._cameraComponent

    private static volatile int _step;        // the zoom wanted (index into Steps); set by the wheel
    private static long _lastSeated;          // when the cockpit's steering last ran (ms)

    // Only touched on the game's thread (the cockpit's steering step, or the 1 Hz tick).
    private static CameraComponent? _zoomed;  // the camera we changed, if any
    private static bool _loggedLive, _loggedBlocked;

    /// <summary>Are you piloting a ship right now?</summary>
    private static bool Seated => Environment.TickCount64 - Interlocked.Read(ref _lastSeated) < SeatedMs;

    /// <summary>Game\Hooks.cs: "Cockpit zoom".</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        // The cockpit's steering runs every tick while you pilot (one of these two, depending on
        // the gyro mode). After it: note you're seated, and set the camera's zoom.
        f.Postfix(typeof(CockpitInputHandlerComponent), "UpdateRotationData", typeof(CockpitZoom), nameof(SeatedPostfix));
        f.Postfix(typeof(CockpitInputHandlerComponent), "ComputeReticlePositioning", typeof(CockpitZoom), nameof(SeatedPostfix));
        _cameraField = f.NeedField(typeof(CockpitInputHandlerComponent), "_cameraComponent");
        // Every input action passes through here: hold back the wheel's own actions while zooming.
        f.Prefix(typeof(InputContext), "Dispatch", typeof(CockpitZoom), nameof(DispatchPrefix));
    }

    /// <summary>The magnification right now, e.g. "4x" (normal view is "1x").</summary>
    private static string Label(int step) => Steps[step].ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x";

    // ---------------------------------------------------------------- the wheel (input step)

    /// <summary>
    /// Called by Game\Keys.cs on every input frame while the zoom key is held. Turns the wheel
    /// into zoom steps. Returns true if the wheel was used (so letting go isn't a "tap").
    /// </summary>
    public static bool OnWheel(InputDeviceManager dm)
    {
        if (!_feature.On || !Seated || dm.Mouse is not { } mouse)
            return false;
        float notches = mouse.GetAnalogState(MouseInputs.VerticalWheel);
        if (notches == 0 || !float.IsFinite(notches))
            return false;
        int step = Math.Clamp(_step + (notches > 0 ? 1 : -1), 0, Steps.Length - 1);
        if (step != _step)
        {
            _step = step;
            FlightStatus.Flash(step == 0 ? "ZOOM OFF" : $"ZOOM {Label(step)}", 1200);
        }
        return true;
    }

    /// <summary>The zoom key was tapped (pressed and let go without the wheel): back to normal view.</summary>
    public static void Reset()
    {
        if (_step == 0)
            return;
        _step = 0;
        FlightStatus.Flash("ZOOM OFF", 1200);
    }

    /// <summary>
    /// Runs before the game passes an input action on. While the zoom key is held in a cockpit,
    /// the two plain-wheel actions are held back (returns false), so the wheel only zooms.
    /// Every other action, and the wheel at any other time, goes through untouched.
    /// </summary>
    private static bool DispatchPrefix(InputActionDefinition action)
    {
        if (!Keys.ZoomHeld || !Seated || action == null)
            return true;
        var id = action.Guid;
        if (id != ThirdPersonZoomChange && id != SelectAdjacentTile)
            return true;
        if (!_loggedBlocked) { _loggedBlocked = true; Log.Write("Cockpit zoom: the wheel's own game action held back while zooming (first time)."); }
        return false;
    }

    // ---------------------------------------------------------------- the camera (game thread)

    /// <summary>Runs every tick while you pilot: notes you're seated, and keeps the camera at the zoom wanted.</summary>
    private static void SeatedPostfix(CockpitInputHandlerComponent __instance)
    {
        Interlocked.Exchange(ref _lastSeated, Environment.TickCount64);
        int step = _step;
        if (step == 0)
        {
            Restore();
            return;
        }
        if (_cameraField!.GetValue(__instance) is not CameraComponent camera)
            return;
        if (_zoomed != null && !ReferenceEquals(_zoomed, camera))
            Restore(); // a different camera than last time: put the old one back first

        // Narrow the field of view the way a telescope does: things look "zoom" times bigger.
        // FieldOfView is the player's own setting (in radians), so the zoom follows it.
        float normal = camera.FieldOfView;
        if (!(normal > 0.05f && normal < 3f))
            return;
        float zoom = Steps[step];
        float fov = 2f * MathF.Atan(MathF.Tan(normal / 2f) / zoom);
        // Set every tick: cheap, and it wins back the zoom if anything else reset the camera.
        // The second number asks the game to slow mouse-look down by the same amount.
        camera.SetCustomFOV(fov, 1f / zoom);
        _zoomed = camera;
        if (!_loggedLive) { _loggedLive = true; Log.Write($"Cockpit zoom live (first zoom {Label(step)})."); }
    }

    /// <summary>Puts the camera back to the player's own field of view, if this file changed it.</summary>
    private static void Restore()
    {
        var camera = _zoomed;
        _zoomed = null;
        if (camera == null)
            return;
        try { camera.ResetCustomFOV(); }
        catch (Exception ex) { Log.Write($"Cockpit zoom: couldn't reset the camera ({ex.GetType().Name})."); }
    }

    /// <summary>Called once a second on the game's thread: after you leave the seat, back to normal view.</summary>
    public static void Tick()
    {
        // If this feature has been switched off after an error, its hooks are gone: put the
        // camera back here so it is never left zoomed.
        if (!_feature.On)
        {
            _step = 0;
            try { Restore(); } catch { }
            return;
        }
        _feature.Run(() =>
        {
            if (Seated)
                return;
            _step = 0;
            Restore();
        });
    }
}
