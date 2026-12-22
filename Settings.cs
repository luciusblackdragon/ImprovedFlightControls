// =====================================================================================
// Settings.cs - the plugin's few settings, kept in a small text file
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   %APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt holds lines like:
//
//     autolevel_key=Keyboard::OemOpenBrackets the key that switches auto-level on and off
//     autolevel_strength=1.0           how firmly it levels (0.2 = gentle .. 2 = firm)
//     safelanding=off                  safe landing on or off (remembered between games)
//     safelanding_key=Keyboard::I      the key that switches safe landing on and off
//     safelanding_touchdown_mph=7      the descent speed safe landing brings you to at the ground,
//                                      in miles per hour (2..34; 7 mph is about 3 m/s or 11 km/h).
//                                      The game shows it in your speedometer's unit.
//     safelanding_braking=2            how gently it slows your descent (m/s², 1..8): higher up
//                                      it allows only descent speeds it can brake from at this rate
//     compass=on                       the line compass across the top of the screen
//     zoom_key=Keyboard::OemBackSlash  the key you hold while turning the mouse wheel to zoom
//                                      in a cockpit (tap it to go back to normal view)
//
//   Every setting can also be changed in game, on the plugin's settings page; keys can also
//   be changed by holding the key for 3 seconds and then pressing the new one.
//
//   The file is small, read once, and every value is checked: anything odd is ignored and
//   the default used instead (a file over 4 KB is not read at all). It holds nothing about
//   you - only these settings. It is saved by writing a temporary file and swapping it in, so
//   a crash in the middle of saving cannot leave a half-written settings.txt.
//
//   Auto-level's on/off and the zoom are NOT saved (they always start off); everything
//   above is.
// =====================================================================================
using System.Globalization;

namespace ImprovedFlightControls;

internal static class Settings
{
    public const string DefaultLevelKey = "Keyboard::OemOpenBrackets";
    public const string DefaultLandingKey = "Keyboard::I";
    public const string DefaultZoomKey = "Keyboard::OemBackSlash";
    private const int MaxFileBytes = 4096;

    private static readonly object Lock = new();       // guards the values below (UI and game threads both use them)
    private static readonly object SaveLock = new();   // one save at a time
    private static bool _loaded;
    private static string _levelKey = DefaultLevelKey;
    private static double _strength = 1.0;
    private static bool _landing;
    private static double _braking = 2;
    private static string _landingKey = DefaultLandingKey;
    private static double _touchdownMph = 7;
    private static bool _compass = true;
    private static string _zoomKey = DefaultZoomKey;

    /// <summary>Called with a short message when the file can't be read or written.</summary>
    public static Action<string>? Problem;

    /// <summary>Raised (on whichever thread made the change) after any setting changes.</summary>
    public static event Action? Changed;

    /// <summary>The plugin's folder: %APPDATA%\SpaceEngineers2\ImprovedFlightControls (settings and logs).</summary>
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", "ImprovedFlightControls");
    private static string FilePath => Path.Combine(Folder, "settings.txt");

    public static string LevelKey { get { Load(); lock (Lock) return _levelKey; } }
    public static double Strength { get { Load(); lock (Lock) return _strength; } }
    public static bool SafeLanding { get { Load(); lock (Lock) return _landing; } }
    public static double LandingBraking { get { Load(); lock (Lock) return _braking; } }
    public static string LandingKey { get { Load(); lock (Lock) return _landingKey; } }
    /// <summary>Miles per hour in one metre per second.</summary>
    public const double MphPerMs = 2.23694;
    /// <summary>Safe landing's touchdown speed, in miles per hour (the unit it's kept in).</summary>
    public static double LandingTouchdownMph { get { Load(); lock (Lock) return _touchdownMph; } }
    public static bool Compass { get { Load(); lock (Lock) return _compass; } }
    public static string ZoomKey { get { Load(); lock (Lock) return _zoomKey; } }

    public static void SetLevelKey(string key) { if (IsKeyName(key)) Change(() => _levelKey = key); }
    public static void SetLandingKey(string key) { if (IsKeyName(key)) Change(() => _landingKey = key); }
    public static void SetStrength(double v) => Change(() => _strength = Math.Clamp(Math.Round(v, 2), 0.2, 2));
    public static void SetSafeLanding(bool on) => Change(() => _landing = on);
    public static void SetLandingBraking(double v) => Change(() => _braking = Math.Clamp(Math.Round(v, 1), 1, 8));
    public static void SetLandingTouchdownMph(double v) => Change(() => _touchdownMph = Math.Clamp(Math.Round(v, 1), 2, 34));
    public static void SetCompass(bool on) => Change(() => _compass = on);
    public static void SetZoomKey(string key) { if (IsKeyName(key)) Change(() => _zoomKey = key); }

    /// <summary>Applies one change, saves the file and tells listeners. Called from any thread.</summary>
    private static void Change(Action set)
    {
        Load();
        lock (Lock) set();
        Save();
        try { Changed?.Invoke(); } catch { }
    }

    /// <summary>Reads settings.txt once (first use). Bad or missing file: defaults stay.</summary>
    private static void Load()
    {
        lock (Lock)
        {
            if (_loaded)
                return;
            _loaded = true;
            try
            {
                var info = new FileInfo(FilePath);
                if (!info.Exists || info.Length > MaxFileBytes)
                    return;
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string name = raw[..eq].Trim().ToLowerInvariant(), value = raw[(eq + 1)..].Trim();
                    switch (name)
                    {
                        case "autolevel_key" when IsKeyName(value): _levelKey = value; break;
                        case "autolevel_strength" when Number(value, 0.2, 2) is double v: _strength = v; break;
                        case "safelanding": _landing = value.Equals("on", StringComparison.OrdinalIgnoreCase); break;
                        case "safelanding_key" when IsKeyName(value): _landingKey = value; break;
                        case "safelanding_touchdown_mph" when Number(value, 2, 34) is double v: _touchdownMph = v; break;
                        case "safelanding_braking" when Number(value, 1, 8) is double v: _braking = v; break;
                        case "compass": _compass = !value.Equals("off", StringComparison.OrdinalIgnoreCase); break;
                        case "zoom_key" when IsKeyName(value): _zoomKey = value; break;
                    }
                }
            }
            catch (Exception ex)
            {
                Problem?.Invoke($"settings.txt unreadable, using defaults ({ex.GetType().Name}).");
            }
        }
    }

    /// <summary>A number in range, or null.</summary>
    private static double? Number(string s, double min, double max) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= min && v <= max ? v : null;

    /// <summary>A plausible game key name, e.g. "Keyboard::PageUp" (letters and digits only after the "::").</summary>
    public static bool IsKeyName(string s) =>
        s.Length < 48 && (s.StartsWith("Keyboard::", StringComparison.Ordinal) || s.StartsWith("Mouse::", StringComparison.Ordinal))
        && s[(s.IndexOf("::", StringComparison.Ordinal) + 2)..] is { Length: > 0 } k && k.All(char.IsLetterOrDigit);

    /// <summary>The short name for messages ("PageUp").</summary>
    public static string Short(string name)
    {
        int sep = name.IndexOf("::", StringComparison.Ordinal);
        return sep < 0 ? name : name[(sep + 2)..];
    }

    /// <summary>Writes all settings to settings.txt (temporary file first, then swapped in).</summary>
    private static void Save()
    {
        string text;
        var c = CultureInfo.InvariantCulture;
        lock (Lock)
            text = $"autolevel_key={_levelKey}\n"
                 + $"autolevel_strength={_strength.ToString("0.##", c)}\n"
                 + $"safelanding={(_landing ? "on" : "off")}\n"
                 + $"safelanding_key={_landingKey}\n"
                 + $"safelanding_touchdown_mph={_touchdownMph.ToString("0.#", c)}\n"
                 + $"safelanding_braking={_braking.ToString("0.#", c)}\n"
                 + $"compass={(_compass ? "on" : "off")}\n"
                 + $"zoom_key={_zoomKey}\n";
        try
        {
            lock (SaveLock)
            {
                Directory.CreateDirectory(Folder);
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, text);
                File.Move(temp, FilePath, overwrite: true);
            }
        }
        catch (Exception ex)
        {
            Problem?.Invoke($"settings.txt couldn't be saved ({ex.GetType().Name}).");
        }
    }
}
