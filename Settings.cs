// =====================================================================================
// Settings.cs - the plugin's few settings, kept in a small text file
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   %APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt holds lines like:
//
//     autolevel_key=Keyboard::PageUp   the key that switches auto-level on and off (any key
//                                      name the game uses). In game: hold the key for 3
//                                      seconds, then press the new key.
//     autolevel_strength=1.0           how firmly it levels (0.2 = gentle .. 2 = firm)
//
//   The file is small, read once, and every value is checked: anything odd is ignored and
//   the default used instead.
// =====================================================================================
using System.Globalization;

namespace ImprovedFlightControls;

internal static class Settings
{
    public const string DefaultLevelKey = "Keyboard::PageUp";
    private const int MaxFileBytes = 4096;

    private static readonly object Lock = new();
    private static bool _loaded;
    private static string _levelKey = DefaultLevelKey;
    private static double _strength = 1.0;

    /// <summary>Called with a short message when the file can't be read or written.</summary>
    public static Action<string>? Problem;

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", "ImprovedFlightControls");
    private static string FilePath => Path.Combine(Folder, "settings.txt");

    public static string LevelKey { get { Load(); lock (Lock) return _levelKey; } }
    public static double Strength { get { Load(); lock (Lock) return _strength; } }

    public static void SetLevelKey(string key)
    {
        if (!IsKeyName(key)) return;
        Load();
        lock (Lock) _levelKey = key;
        Save();
    }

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
                        case "autolevel_strength" when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                                                       && v is >= 0.2 and <= 2: _strength = v; break;
                    }
                }
            }
            catch (Exception ex)
            {
                Problem?.Invoke($"settings.txt unreadable, using defaults ({ex.GetType().Name}).");
            }
        }
    }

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

    private static void Save()
    {
        string text;
        lock (Lock)
            text = $"autolevel_key={_levelKey}\nautolevel_strength={_strength.ToString("0.##", CultureInfo.InvariantCulture)}\n";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, text);
        }
        catch (Exception ex)
        {
            Problem?.Invoke($"settings.txt couldn't be saved ({ex.GetType().Name}).");
        }
    }
}
