using Keen.VRage.Core;
using Keen.VRage.Core.Plugins;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace ImprovedFlightControls;

/// <summary>
/// ImprovedFlightControlsPlugin.cs - the plugin's front door (the class the plugin loader starts).
///
/// IN PLAIN ENGLISH
///   Improved Flight Controls adds flight aids to Space Engineers 2: a ground altimeter,
///   auto-level, safe landing, a compass and a settings tab. This class does not do any of
///   that itself. It waits until the game's engine is running, then starts everything once:
///   it opens the log, switches the features on (each one only if the game still has the
///   parts it needs) and from then on gives the features a "tick" once a second on the
///   game's own thread.
///
/// Layout:
///   Game\      the ONLY code that touches the game: feature declarations + hooks (Game\Hooks.cs)
///              and reads/writes of game state. A game update means fixing this folder.
///   *.cs       the plugin's own plain logic (settings, status line).
///   SE2Core\   shared core (log, features, compat checks). Don't edit.
///
/// Load: SpaceEngineers2.exe "-plugins:C:\path\to\ImprovedFlightControls.dll", or the SE2 Plugin Loader.
/// Log:  %APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_*.log
/// </summary>
public class ImprovedFlightControlsPlugin : IPlugin, IDisposable
{
    private readonly Timer _timer;        // fires Pump() once a second, on a background thread
    private bool _installed;               // true once the features have been set up
    private int _tickQueued;               // 1 while a tick is waiting in the engine's queue (never queue two)
    private volatile bool _disposed;       // set when the game unloads the plugin

    public ImprovedFlightControlsPlugin(PluginHost host)
    {
        // Keep the constructor tiny. The game relaunches itself once at startup, so this runs in
        // a bootstrapper process too, long before the engine or Avalonia exist. Never patch,
        // bind ports or touch game/Avalonia types here.
        _timer = new Timer(_ => Pump(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// Once a second (background thread). Does nothing until the engine exists; then sets the
    /// plugin up exactly once and queues a tick for the engine thread. Never throws.
    /// </summary>
    private void Pump()
    {
        try
        {
            // Only the process that brings up the engine gets past this check.
            if (!_disposed && VRageCore.HasValue)
            {
                if (!_installed)
                {
                    _installed = true;
                    Log.Init("ImprovedFlightControls");
                    DeleteOldLogs();
                    Log.Write($"Plugin loaded (v{typeof(ImprovedFlightControlsPlugin).Assembly.GetName().Version}).");
                    Settings.Problem = Log.Write;
                    // Declares every feature, checks all its game hooks/members exist, then patches
                    // only the features that are complete. Logs one ON/OFF line per feature.
                    try { Feature.InstallAll(new HarmonyLib.Harmony("se2.ImprovedFlightControls".ToLowerInvariant())); }
                    catch (Exception ex) { Log.Write($"Install failed: {ex}"); }
                    try { global::ImprovedFlightControls.Game.Hooks.Init(); }
                    catch (Exception ex) { Log.Write($"Start-up failed: {ex.Message}"); }
                }

                // Game state is only safe to touch on the engine thread: queue a 1 Hz tick there.
                if (Interlocked.CompareExchange(ref _tickQueued, 1, 0) == 0)
                {
                    Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() =>
                    {
                        Interlocked.Exchange(ref _tickQueued, 0);
                        if (_disposed)
                            return;
                        try { Sessions.Refresh(); }
                        catch (Exception ex) { Log.Write($"Session refresh failed: {ex.Message}"); }
                        // Caught here so an error can never escape into the game's own update queue.
                        try { global::ImprovedFlightControls.Game.Hooks.Tick(); }
                        catch (Exception ex) { Log.Write($"Tick failed: {ex.Message}"); }
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Pump error: {ex.Message}");
        }
        if (_installed)
            Log.Flush();
    }

    /// <summary>Keeps the log folder tidy: deletes all but the 10 newest log files of this plugin.</summary>
    private static void DeleteOldLogs()
    {
        try
        {
            string? dir = Path.GetDirectoryName(Log.Path);
            if (dir == null)
                return;
            foreach (var f in new DirectoryInfo(dir).GetFiles("ImprovedFlightControls_*.log")
                         .OrderByDescending(x => x.LastWriteTimeUtc).Skip(10))
                f.Delete();
        }
        catch (Exception ex)
        {
            Log.Write($"Could not delete old logs: {ex.Message}");
        }
    }

    /// <summary>The game is unloading the plugin: stop the timer, unhook the keyboard, close the log.</summary>
    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        if (_installed) global::ImprovedFlightControls.Game.Keys.Unhook();
        Log.Close();
    }
}
