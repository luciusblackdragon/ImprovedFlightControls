// =====================================================================================
// Game\LevelKey.cs - the auto-level key (tap to switch, hold to change the key)
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   TAP the auto-level key (PageUp unless you've changed it) while piloting a ship:
//   auto-level switches on or off. The flight HUD says which. Out of a cockpit the tap is
//   ignored, so it can't be switched by accident in menus.
//
//   HOLD it for 3 seconds: the HUD says "PRESS NEW AUTO-LEVEL KEY". Press any key and that
//   becomes the auto-level key (saved straight away). Esc cancels.
//
//   Tapping it does nothing while you're typing in a text box.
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

internal static class LevelKey
{
    private const long HoldToChangeMs = 3000;

    private static Feature _feature = null!;
    private static bool _hooked;
    private static string _keyName = "";
    private static DigitalInput _key;

    private static long _downSince = -1;     // when the key went down (-1 = it's up)
    private static bool _holdHandled;

    private static (string Name, DigitalInput Input)[]? _allKeys;
    private static bool _capturing;
    private static bool[] _heldAtCaptureStart = Array.Empty<bool>();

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
        Log.Write($"Auto-level key ready ({Settings.Short(Settings.LevelKey)}).");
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

    private static DigitalInput Key()
    {
        string name = Settings.LevelKey;
        if (name != _keyName)
        {
            _keyName = name;
            var id = name.StartsWith("Mouse::", StringComparison.Ordinal) ? MouseInputs.TryGetInputFromName(name) : KeyboardInputs.TryGetInputFromName(name);
            if (id is InputId value && value.Type == InputType.Digital)
                _key = new DigitalInput(value);
            else
            {
                Log.Write($"Auto-level key '{name}' isn't a key the game knows - using {Settings.Short(Settings.DefaultLevelKey)}.");
                _key = KeyboardInputs.PageUp;
            }
        }
        return _key;
    }

    // ---------------------------------------------------------------- every input frame

    private static void OnInput(InputDeviceManager dm) => _feature.Run(() =>
    {
        var keyboard = dm.Keyboard;
        if (keyboard == null)
            return;
        if (_capturing)
        {
            Capture(dm);
            return;
        }

        var key = Key();
        bool down = key.Id.GenericClass == GenericDeviceClass.Mouse ? dm.Mouse?.GetDigitalState(key) == true : keyboard.GetDigitalState(key);
        long now = Environment.TickCount64;

        if (down && _downSince < 0)
        {
            _downSince = now;
            _holdHandled = false;
        }
        else if (down && !_holdHandled && now - _downSince >= HoldToChangeMs)
        {
            _holdHandled = true;
            StartCapture();
        }
        else if (!down && _downSince >= 0)
        {
            bool tap = !_holdHandled;
            _downSince = -1;
            if (tap && AutoLevel.Seated)          // only while you're piloting a ship
                WhenNotTyping(AutoLevel.Toggle);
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

    // ---------------------------------------------------------------- changing the key

    private static void StartCapture()
    {
        _allKeys ??= typeof(KeyboardInputs).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(DigitalInput))
            .Select(f => ("Keyboard::" + f.Name, (DigitalInput)f.GetValue(null)!))
            .ToArray();
        _heldAtCaptureStart = Array.Empty<bool>();
        _capturing = true;
        FlightStatus.Hold("PRESS NEW AUTO-LEVEL KEY (Esc cancels)");
    }

    private static void Capture(InputDeviceManager dm)
    {
        var keys = _allKeys!;
        var keyboard = dm.Keyboard!;
        if (_heldAtCaptureStart.Length != keys.Length)
        {
            // Ignore keys already held (including the old auto-level key).
            _heldAtCaptureStart = keys.Select(k => keyboard.GetDigitalState(k.Input)).ToArray();
            return;
        }
        for (int i = 0; i < keys.Length; i++)
        {
            bool down = keyboard.GetDigitalState(keys[i].Input);
            if (!down) { _heldAtCaptureStart[i] = false; continue; }
            if (_heldAtCaptureStart[i]) continue;

            _capturing = false;
            _downSince = Environment.TickCount64;    // the new key is down now: don't toggle on its release
            _holdHandled = true;
            if (keys[i].Input == KeyboardInputs.Escape || !Settings.IsKeyName(keys[i].Name))
            {
                FlightStatus.Flash("AUTO-LEVEL KEY NOT CHANGED");
                return;
            }
            Settings.SetLevelKey(keys[i].Name);
            FlightStatus.Flash($"AUTO-LEVEL KEY: {Settings.Short(keys[i].Name)}");
            Log.Write($"Auto-level key changed to {Settings.Short(keys[i].Name)}.");
            return;
        }
    }
}
