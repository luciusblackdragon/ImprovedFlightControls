// =====================================================================================
// Game\FlightSettingsPage.cs - Improved Flight Controls' section of the Settings > Plugins tab
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The switches, sliders and keys for this plugin, shown on the PLUGINS tab of the game's
//   Settings screen (main menu or Escape menu), in the game's own style:
//     Auto-level     on/off, strength, key
//     Safe landing   on/off, landing speed, height above the ground, braking, key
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
            "Limits how fast you come down near the ground: slower the lower you are. Eases off your down thrust, and thrusts up if you're coming down too fast. Works in single player and on servers.",
            Settings.SafeLanding, Settings.SetSafeLanding));
        page.Children.Add(PluginSettingsTab.Slider("Safe landing speed (m/s)",
            "How fast you may come down near the ground, in metres per second. 15 m/s is 54 km/h or 34 mph; the HUD shows it in your speedometer's unit.",
            5, 50, Settings.LandingSpeed, 0, Settings.SetLandingSpeed));
        page.Children.Add(PluginSettingsTab.Slider("Safe landing height (m)",
            "Below this height above the GROUND (the plugin's ground altimeter, not sea level), you may come down only at the landing speed. Higher up, faster descents are allowed.",
            20, 500, Settings.LandingHeight, 0, Settings.SetLandingHeight));
        page.Children.Add(PluginSettingsTab.Slider("Safe landing braking (m/s²)",
            "How quickly it lets you come down from higher up: it allows only descent speeds it can slow to the landing speed from at this rate. Lower is gentler and slower; higher is quicker but needs stronger up thrusters.",
            1, 8, Settings.LandingBraking, 1, Settings.SetLandingBraking));
        page.Children.Add(KeyRow("Safe landing key", "Tap to switch safe landing on or off.", Keys.Landing));

        // ---- compass
        page.Children.Add(PluginSettingsTab.OnOff("Compass",
            "A line compass across the top of the screen while you're near a planet.",
            Settings.Compass, Settings.SetCompass));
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
