// =====================================================================================
// Game\FlightSettingsPage.cs - Improved Flight Controls' section of "Plugin settings"
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The switches, sliders and keys for this plugin, shown in the PLUGIN SETTINGS panel
//   (main menu or Escape menu):
//     Auto-level     on/off, strength, key
//     Safe landing   on/off, top speed, height, key
//     Compass        on/off
//   Every change is saved straight away (settings.txt) and works at once.
//   "Change key" waits for the next key you press (Esc cancels).
// =====================================================================================
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class FlightSettingsPage
{
    public static void Register() => PluginSettingsMenu.Register("Improved Flight Controls", Build);

    private static IBrush Dim() => new SolidColorBrush(Color.FromArgb(0xFF, 0xA0, 0xA8, 0xB0));

    private static Control Build()
    {
        var page = new StackPanel { Spacing = 8 };

        // ---- auto-level (its on/off lives in the game, so it's switched on the game's thread)
        page.Children.Add(Heading("Auto-level"));
        var level = new CheckBox { Content = "Auto-level on (keeps the wings level in gravity)", IsChecked = AutoLevel.On, Foreground = Brushes.White };
        level.IsCheckedChanged += (_, _) =>
        {
            bool want = level.IsChecked == true;
            Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => { if (AutoLevel.On != want) AutoLevel.Toggle(); });
        };
        page.Children.Add(level);
        page.Children.Add(Slider("Strength", 0.2, 2, Settings.Strength, v => $"{v:0.0}", Settings.SetStrength));
        page.Children.Add(KeyRow(Keys.Level));

        // ---- safe landing
        page.Children.Add(Heading("Safe landing"));
        var landing = new CheckBox { Content = "Safe landing on (top speed near the ground)", IsChecked = Settings.SafeLanding, Foreground = Brushes.White };
        landing.IsCheckedChanged += (_, _) => Settings.SetSafeLanding(landing.IsChecked == true);
        page.Children.Add(landing);
        page.Children.Add(Slider("Top speed", 5, 50, Settings.LandingSpeed, v => $"{Math.Round(v):0} m/s", Settings.SetLandingSpeed));
        page.Children.Add(Slider("Below height", 20, 500, Settings.LandingHeight, v => $"{Math.Round(v / 10) * 10:0} m", Settings.SetLandingHeight));
        page.Children.Add(KeyRow(Keys.Landing));
        page.Children.Add(new TextBlock
        {
            Text = "Works in single player and when you host. Your thrusters do the braking; if dampeners are off, it uses them only while you're too fast.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Dim(),
        });

        // ---- compass
        page.Children.Add(Heading("Compass"));
        var compass = new CheckBox { Content = "Line compass across the top of the screen (on planets)", IsChecked = Settings.Compass, Foreground = Brushes.White };
        compass.IsCheckedChanged += (_, _) => Settings.SetCompass(compass.IsChecked == true);
        page.Children.Add(compass);
        return page;
    }

    private static Control Heading(string text) =>
        new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 6, 0, 0) };

    /// <summary>A labelled slider; saves when you let go of it (not on every pixel of a drag).</summary>
    private static Control Slider(string label, double min, double max, double value, Func<double, string> show, Action<double> save)
    {
        var text = new TextBlock { Text = show(value), Width = 70, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 260, VerticalAlignment = VerticalAlignment.Center };
        slider.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) text.Text = show(slider.Value); };
        // Save a moment after the last change, so dragging doesn't write the file many times.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        timer.Tick += (_, _) => { timer.Stop(); save(slider.Value); };
        slider.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) { timer.Stop(); timer.Start(); } };
        slider.DetachedFromVisualTree += (_, _) => { if (timer.IsEnabled) { timer.Stop(); save(slider.Value); } };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.Add(new TextBlock { Text = label, Width = 110, Foreground = Dim(), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(slider);
        row.Children.Add(text);
        return row;
    }

    /// <summary>"Key: O  [Change key]" - the button waits for the next key pressed.</summary>
    private static Control KeyRow(Keys.Binding b)
    {
        var current = new TextBlock { Text = Settings.Short(b.Current()), Width = 120, Foreground = Brushes.White, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
        var change = new Button { Content = "Change key", Padding = new Thickness(10, 3) };
        void Refresh() => Dispatcher.UIThread.Post(() =>
        {
            current.Text = Settings.Short(b.Current());
            change.Content = "Change key";
            change.IsEnabled = true;
        });
        change.Click += (_, _) =>
        {
            change.Content = "Press a key... (Esc cancels)";
            change.IsEnabled = false;
            Keys.CaptureEnded -= Refresh;
            Keys.CaptureEnded += Refresh;
            Keys.StartCapture(b);
        };
        change.DetachedFromVisualTree += (_, _) => Keys.CaptureEnded -= Refresh;

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.Add(new TextBlock { Text = "Key", Width = 110, Foreground = Dim(), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(current);
        row.Children.Add(change);
        return row;
    }
}
