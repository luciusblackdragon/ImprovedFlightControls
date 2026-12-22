// =====================================================================================
// Game\Keys.cs - the plugin's keys (tap to switch, hold to change the key)
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Three keys, all changeable:
//     [  auto-level on/off
//     I  safe landing on/off
//     \  cockpit zoom: HOLD it and turn the mouse wheel to zoom in and out; TAP it to go
//        back to normal view (see Game\CockpitZoom.cs)
//
//   TAP a key: its feature switches on or off, and the flight HUD says which.
//   (The zoom key is different: turning the wheel while it is held zooms, and then
//   letting it go is not a tap.)
//   HOLD it for 3 seconds: the HUD says "PRESS NEW ... KEY". Press any key and that becomes
//   the key (saved straight away). Esc cancels. The settings page can start the same
//   "press the new key" step with a button.
//
//   Keys do nothing while you're typing in a text box.
// =====================================================================================
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Keen.VRage.Core;
using Keen.VRage.Core.Input;
using Keen.VRage.DCS.Components;
using Keen.VRage.Input;
using Keen.VRage.Input.EngineComponents;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class Keys
{
    private const long HoldToChangeMs = 3000;

    /// <summary>One of the plugin's keys: its name, where it's saved, and what a tap does.</summary>
    internal sealed class Binding
    {
        public required string Label;                // "AUTO-LEVEL" - for HUD messages
        public required Func<string> Current;        // the saved key name
        public required Action<string> Save;
        public required DigitalInput Fallback;       // used if the saved name isn't a key
        public required Action Tap;                  // runs on the game's thread
        // A second key that also counts, but only while the default key is in use. Used for the
        // zoom key: the game knows two different \ keys (the US one next to Enter, and the UK
        // one next to left Shift), so the default zoom key is either of them.
        public string? DefaultName;
        public DigitalInput? DefaultPartner;
        public string Name = "";
        public DigitalInput Input;
        public long DownSince = -1;                  // when it went down (-1 = up)
        public bool HoldHandled;
    }

    public static readonly Binding Level = new()
    {
        Label = "AUTO-LEVEL", Current = () => Settings.LevelKey, Save = Settings.SetLevelKey,
        Fallback = KeyboardInputs.OemOpenBrackets, Tap = AutoLevel.Toggle,
    };

    public static readonly Binding Landing = new()
    {
        Label = "SAFE LANDING", Current = () => Settings.LandingKey, Save = Settings.SetLandingKey,
        Fallback = KeyboardInputs.I, Tap = SafeLanding.Toggle,
    };

    public static readonly Binding Zoom = new()
    {
        Label = "ZOOM", Current = () => Settings.ZoomKey, Save = Settings.SetZoomKey,
        Fallback = KeyboardInputs.OemBackSlash, Tap = CockpitZoom.Reset,
        DefaultName = Settings.DefaultZoomKey, DefaultPartner = KeyboardInputs.Oem102,
    };

    private static readonly Binding[] All = { Level, Landing, Zoom };

    /// <summary>Is the zoom key held down right now? (Read by Game\CockpitZoom.cs on the game's thread.)</summary>
    public static bool ZoomHeld => Interlocked.Read(ref Zoom.DownSince) >= 0;

    private static Feature _feature = null!;
    private static bool _hooked;

    private static (string Name, DigitalInput Input)[]? _allKeys;
    private static volatile Binding? _capturing;
    private static bool[] _heldAtCaptureStart = Array.Empty<bool>();

    /// <summary>Declares what this feature needs from the game (it patches nothing: it only listens to input).</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        f.NeedType(typeof(InputEngineComponent).FullName!);
    }

    /// <summary>Called once a second: hooks the keyboard as soon as the game's input is ready.</summary>
    public static void Tick() => _feature.Run(() =>
    {
        if (_hooked)
            return;
        var input = Singleton<VRageCore>.Instance.Engine?.TryGet<InputEngineComponent>();
        if (input?.DeviceManager == null)
            return;
        input.DeviceManager.OnBeforeProcessInput += OnInput;
        _hooked = true;
        Log.Write($"Keys ready (auto-level {Settings.Short(Settings.LevelKey)}, safe landing {Settings.Short(Settings.LandingKey)}, zoom {Settings.Short(Settings.ZoomKey)}).");
    });

    public static void Unhook()
    {
        try
        {
            if (_hooked && Singleton<VRageCore>.Instance.Engine?.TryGet<InputEngineComponent>()?.DeviceManager is { } dm)
                dm.OnBeforeProcessInput -= OnInput;
        }
        catch { }
        _hooked = false;
    }

    /// <summary>Turns a binding's saved key name into the game's key; an unknown name falls back to the default key.</summary>
    private static DigitalInput Resolve(Binding b)
    {
        string name = b.Current();
        if (name != b.Name)
        {
            b.Name = name;
            var id = name.StartsWith("Mouse::", StringComparison.Ordinal) ? MouseInputs.TryGetInputFromName(name) : KeyboardInputs.TryGetInputFromName(name);
            if (id is InputId value && value.Type == InputType.Digital)
                b.Input = new DigitalInput(value);
            else
            {
                Log.Write($"{b.Label} key '{name}' isn't a key the game knows - using the default.");
                b.Input = b.Fallback;
            }
        }
        return b.Input;
    }

    // ---------------------------------------------------------------- every input frame

    private static void OnInput(InputDeviceManager dm) => _feature.Run(() =>
    {
        var keyboard = dm.Keyboard;
        if (keyboard == null)
            return;
        if (_capturing is { } capturing)
        {
            Capture(dm, capturing);
            return;
        }

        long now = Environment.TickCount64;
        foreach (var b in All)
        {
            var key = Resolve(b);
            bool down = key.Id.GenericClass == GenericDeviceClass.Mouse ? dm.Mouse?.GetDigitalState(key) == true : keyboard.GetDigitalState(key);
            if (!down && b.DefaultPartner is { } partner && b.Name == b.DefaultName)
                down = keyboard.GetDigitalState(partner);

            if (down && b.DownSince < 0)
            {
                Interlocked.Exchange(ref b.DownSince, now);
                b.HoldHandled = false;
            }
            // Zoom key held: the mouse wheel zooms. Once the wheel has been used, letting go is
            // not a tap, and holding on doesn't start "press the new key".
            if (down && b == Zoom && CockpitZoom.OnWheel(dm))
                b.HoldHandled = true;
            else if (down && !b.HoldHandled && now - b.DownSince >= HoldToChangeMs)
            {
                b.HoldHandled = true;
                StartCapture(b);
                return;
            }
            else if (!down && b.DownSince >= 0)
            {
                bool tap = !b.HoldHandled;
                Interlocked.Exchange(ref b.DownSince, -1);
                if (tap)
                    WhenNotTyping(b.Tap);
            }
        }
    });

    /// <summary>Runs the action on the game's thread, unless a text box has the keyboard.</summary>
    private static void WhenNotTyping(Action action)
    {
        Dispatcher.UIThread.Post(() => _feature.Run(() =>
        {
            var window = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            if (window?.FocusManager?.GetFocusedElement() is TextBox)
                return;
            Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => _feature.Run(action));
        }));
    }

    // ---------------------------------------------------------------- changing a key

    /// <summary>Called when a new key has been chosen (or null if cancelled) - the settings page listens.</summary>
    public static event Action? CaptureEnded;

    /// <summary>Is a key being chosen right now?</summary>
    public static bool Capturing => _capturing != null;

    /// <summary>Starts "press the new key" for one binding (from a long hold, or the settings page).</summary>
    public static void StartCapture(Binding b)
    {
        _allKeys ??= typeof(KeyboardInputs).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(DigitalInput))
            .Select(f => ("Keyboard::" + f.Name, (DigitalInput)f.GetValue(null)!))
            .ToArray();
        _heldAtCaptureStart = Array.Empty<bool>();
        _capturing = b;
        FlightStatus.Hold($"PRESS NEW {b.Label} KEY (Esc cancels)");
    }

    /// <summary>Every input frame while choosing a key: waits for the first newly pressed key and saves it (Esc, or a key already used, cancels).</summary>
    private static void Capture(InputDeviceManager dm, Binding b)
    {
        var keys = _allKeys!;
        var keyboard = dm.Keyboard!;
        if (_heldAtCaptureStart.Length != keys.Length)
        {
            // Ignore keys already held (including the old key, or the mouse click's key).
            _heldAtCaptureStart = keys.Select(k => keyboard.GetDigitalState(k.Input)).ToArray();
            return;
        }
        for (int i = 0; i < keys.Length; i++)
        {
            bool down = keyboard.GetDigitalState(keys[i].Input);
            if (!down) { _heldAtCaptureStart[i] = false; continue; }
            if (_heldAtCaptureStart[i]) continue;

            _capturing = null;
            // The chosen key is down now: none of the plugin's keys should act on its release.
            foreach (var other in All) { other.DownSince = Environment.TickCount64; other.HoldHandled = true; }
            string name = keys[i].Name;
            if (keys[i].Input == KeyboardInputs.Escape || !Settings.IsKeyName(name))
                FlightStatus.Flash($"{b.Label} KEY NOT CHANGED");
            else if (All.Any(o => o != b && o.Current() == name))
                FlightStatus.Flash($"{Settings.Short(name)} IS ALREADY A PLUGIN KEY - NOT CHANGED");
            else
            {
                b.Save(name);
                FlightStatus.Flash($"{b.Label} KEY: {Settings.Short(name)}");
                Log.Write($"{b.Label} key changed to {Settings.Short(name)}.");
            }
            try { CaptureEnded?.Invoke(); } catch { }
            return;
        }
    }
}
