// =====================================================================================
// Game\SpeedUnits.cs - speeds written the way your speedometer writes them
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The game's speedometer can show metres per second, kilometres per hour or miles per hour
//   (Settings > Game). So that the plugin's numbers match the one beside them, every speed
//   the plugin shows goes through the game's own converter - the same one the speedometer
//   uses. From it we also learn how many of "your units" make one metre per second, for the
//   sliders on the Settings > Plugins tab.
//
//   Inside the plugin speeds are worked out in metres per second (settings.txt keeps the
//   touchdown speed in miles per hour, which is converted for the sums).
//   If the converter can't be found (a game update), everything falls back to m/s.
//
//   Call these on the UI thread only.
// =====================================================================================
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace ImprovedFlightControls.Game;

internal static class SpeedUnits
{
    private const string ConverterKey = "UISpeedUnitConverter";   // the game's name for it
    private static IValueConverter? _converter;

    /// <summary>Finds the game's converter (once), from the app or from a control on screen.</summary>
    private static IValueConverter? Converter(Control? near)
    {
        if (_converter != null)
            return _converter;
        object? found = null;
        if (near == null || !near.TryFindResource(ConverterKey, near.ActualThemeVariant, out found))
            Application.Current?.TryFindResource(ConverterKey, out found);
        return _converter = found as IValueConverter;
    }

    /// <summary>A speed in m/s, written like the speedometer: "34 mph", "54 km/h" or "15 m/s".</summary>
    public static string Format(float metresPerSecond, Control? near = null)
    {
        try
        {
            if (Converter(near)?.Convert(metresPerSecond, typeof(string), null, CultureInfo.CurrentCulture) is string { Length: > 0 } text)
                return text;
        }
        catch { /* fall back below */ }
        return $"{metresPerSecond:0} m/s";
    }

    /// <summary>How many of your speedometer's units make 1 m/s (1, 3.6 or about 2.24).</summary>
    public static double PerMetrePerSecond(Control? near = null)
    {
        try
        {
            // Ask the game to convert 1000 m/s, numbers only: "1000", "3600" or "2237".
            if (Converter(near)?.Convert(1000f, typeof(string), "ValueOnly", CultureInfo.CurrentCulture) is string text
                && double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double v) && v > 100 && v < 100_000)
                return v / 1000;
        }
        catch { /* fall back below */ }
        return 1;
    }

    /// <summary>The unit's name as the speedometer writes it ("mph", "km/h", "m/s").</summary>
    public static string Label(Control? near = null)
    {
        // "0 mph" with the number taken off.
        string text = Format(0, near);
        string label = text.Trim().TrimStart('0', '-', '.', ',').Trim();
        return label.Length is > 0 and < 12 ? label : "m/s";
    }
}
