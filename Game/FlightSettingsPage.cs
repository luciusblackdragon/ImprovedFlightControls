// =====================================================================================
// Game\FlightSettingsPage.cs - Improved Flight Controls' section of the Settings > Plugins tab
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The switches, sliders and keys for this plugin, shown on the PLUGINS tab of the game's
//   Settings screen (main menu or Escape menu), in the game's own style:
//     Auto-level     on/off, strength, key
//     Safe landing   on/off, touchdown speed (in your speedometer's unit), braking, key
//     Compass        on/off
//   Every change is saved straight away (settings.txt) and works at once.
//   Clicking a key button waits for the next key you press (Esc cancels).
// =====================================================================================
using Avalonia.Controls;
using Avalonia.Threading;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;

namespace ImprovedFlightControls.Game;

internal static class FlightSettingsPage
{
    public static void Register() => PluginSettingsTab.Register("Improved Flight Controls", Build);

    private static Control Build()
    {
        var page = new StackPanel();

        // ---- auto-level (its on/off lives in the game, so it's switched on the game's thread)
        page.Children.Add(PluginSettingsTab.OnOff("Auto-level",
            "Keeps the wings level in gravity: rolls the ship back to level when you let go of roll.",
            AutoLevel.On,
            want => Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => { if (AutoLevel.On != want) AutoLevel.Toggle(); })));
        // Strength is shown as a percentage, so the slider's - and + buttons step by 1%.
        page.Children.Add(PluginSettingsTab.Slider("Auto-level strength (%)",
            "How hard auto-level rolls you back to level. 100% is the normal strength.",
            20, 200, Math.Round(Settings.Strength * 100), 0, v => Settings.SetStrength(v / 100)));
        page.Children.Add(KeyRow("Auto-level key", "Tap to switch auto-level on or off.", Keys.Level));

        // ---- safe landing
        page.Children.Add(PluginSettingsTab.OnOff("Safe landing",
            "Limits how fast you come DOWN - your vertical speed only; forward and sideways speed is never limited. Slower the lower you are, down to a gentle touchdown. Eases off your down thrust, and thrusts up if you're coming down too fast. Works in single player and on servers.",
            Settings.SafeLanding, Settings.SetSafeLanding));
        // The touchdown speed is kept in miles per hour and shown in your speedometer's unit
        // (m/s, km/h or mph - whatever the game is set to).
        double shownPerMph = SpeedUnits.PerMetrePerSecond() / Settings.MphPerMs;
        string unit = SpeedUnits.Label();
        page.Children.Add(PluginSettingsTab.Slider($"Safe landing touchdown speed - vertical ({unit})",
            $"How fast you're still coming down (vertical speed) when you reach the ground, in your speedometer's unit ({unit}). The default is gentle: 7 mph (about 3 m/s or 11 km/h). Higher up, faster descents are allowed.",
            Math.Ceiling(2 * shownPerMph), Math.Floor(34 * shownPerMph), Math.Round(Settings.LandingTouchdownMph * shownPerMph), 0,
            v => Settings.SetLandingTouchdownMph(v / shownPerMph)));
        page.Children.Add(PluginSettingsTab.Slider("Safe landing braking",
            "How quickly it lets you come down from higher up, from 1 (gentlest, slowest descent) to 8 (quickest; needs strong up thrusters). It allows only descent speeds the ship can slow down from at this rate (m/s²) before the ground.",
            1, 8, Settings.LandingBraking, 1, Settings.SetLandingBraking));
        page.Children.Add(KeyRow("Safe landing key", "Tap to switch safe landing on or off.", Keys.Landing));

        // ---- compass
        page.Children.Add(PluginSettingsTab.OnOff("Compass",
            "A line compass across the top of the screen while you're near a planet.",
            Settings.Compass, Settings.SetCompass));

        // ---- cockpit zoom
        page.Children.Add(KeyRow("Cockpit zoom key",
            "In a cockpit, hold this key and turn the mouse wheel to zoom in (up to 8x) and out, in first or third person. Tap it to go back to normal view.",
            Keys.Zoom));
        return page;
    }

    /// <summary>A key button showing the current key; clicking it waits for the next key pressed.</summary>
    private static Control KeyRow(string label, string description, Keys.Binding b)
    {
        var button = new Button { Content = Settings.Short(b.Current()) };
        void Refresh() => Dispatcher.UIThread.Post(() =>
        {
            button.Content = Settings.Short(b.Current());
            button.IsEnabled = true;
        });
        button.Click += (_, _) =>
        {
            button.Content = "Press a key... (Esc cancels)";
            button.IsEnabled = false;
            Keys.CaptureEnded -= Refresh;
            Keys.CaptureEnded += Refresh;
            Keys.StartCapture(b);
        };
        button.DetachedFromVisualTree += (_, _) => Keys.CaptureEnded -= Refresh;
        return PluginSettingsTab.ButtonRow(label, description, button);
    }
}
