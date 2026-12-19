// =====================================================================================
// Game\PluginSettingsMenu.cs - a "Plugin settings" button in the main menu and pause menu
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Adds one button, PLUGIN SETTINGS, to the game's main menu and to the menu you get by
//   pressing Escape in game (just above the last button). Clicking it opens a panel over
//   the menu with a section for each plugin that has settings. Close it with the CLOSE
//   button; it also closes by itself when the menu does.
//
//   SHARED BETWEEN PLUGINS
//   Several of Lucius Blackdragon's plugins can add sections to the same panel. They meet in
//   a small list kept by .NET for the whole game (AppDomain data, never saved anywhere):
//   each plugin adds "title + how to build my section". Whichever plugin's code runs first
//   adds the button; the others just add their section. So there is only ever one button.
//
//   This file is written so it can be copied unchanged into another plugin.
// =====================================================================================
using System.Collections;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class PluginSettingsMenu
{
    private const string MenuType = "Keen.Game2.Client.UI.Menu.GameMenu";
    private const string RegistryKey = "LuciusBlackdragon.PluginSettings.v1";
    private const string ButtonName = "LuciusBlackdragonPluginSettings";

    private static Feature _feature = null!;
    private static FieldInfo? _buttons;          // GameMenu._buttonsPanel
    private static bool _logged;

    public static void Declare(Feature f)
    {
        _feature = f;
        f.Postfix(MenuType, "UpdateButtons", typeof(PluginSettingsMenu), nameof(UpdateButtonsPostfix));
        _buttons = f.NeedField(MenuType, "_buttonsPanel");
    }

    // ---------------------------------------------------------------- the shared list

    /// <summary>
    /// The list every plugin adds to: entries are object[] { string title, Func&lt;Control&gt; build }.
    /// (Plain .NET types only, so plugins built separately can all read it.)
    /// </summary>
    private static ArrayList Registry()
    {
        var domain = AppDomain.CurrentDomain;
        lock (typeof(AppDomain))
        {
            if (domain.GetData(RegistryKey) is not ArrayList list)
            {
                list = ArrayList.Synchronized(new ArrayList());
                domain.SetData(RegistryKey, list);
            }
            return list;
        }
    }

    /// <summary>Adds this plugin's section to the panel (once).</summary>
    public static void Register(string title, Func<Control> build)
    {
        var list = Registry();
        lock (list.SyncRoot)
        {
            foreach (var item in list)
                if (item is object[] { Length: 2 } e && e[0] as string == title)
                    return;
            list.Add(new object[] { title, build });
        }
    }

    // ---------------------------------------------------------------- the button

    /// <summary>Runs each time the game (re)builds the menu's buttons: adds ours if no plugin has yet.</summary>
    private static void UpdateButtonsPostfix(TemplatedControl __instance) => _feature.Run(() =>
    {
        if (_buttons!.GetValue(__instance) is not Panel panel)
            return;
        foreach (var child in panel.Children)
            if (child is Control { Name: ButtonName })
                return;                         // another plugin already added it

        // The game's menu buttons work through a "command" (its menu style shows a button with
        // no command as greyed out), so ours gets one too. These settings are all local to your
        // PC, so the button works the same in single player and on any server.
        var button = new Button { Name = ButtonName, Content = "Plugin settings", Command = new Run(() => _feature.Run(() => Open(__instance))) };
        button.Classes.Add("Menu");             // the game's own menu-button look
        int at = Math.Max(0, panel.Children.Count - 1);   // just above the last one (exit)
        panel.Children.Insert(at, button);
        if (!_logged) { _logged = true; Log.Write("Plugin settings button added to the menu."); }
    });

    /// <summary>A button command that's always available and runs one action.</summary>
    private sealed class Run(Action action) : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => action();
    }

    // ---------------------------------------------------------------- the panel

    private static Control? _open;

    private static void Open(Control menu)
    {
        Close();
        var window = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (window == null || OverlayLayer.GetOverlayLayer(window) is not { } layer)
            return;

        var sections = new StackPanel { Spacing = 18 };
        object[][] entries;
        var list = Registry();
        lock (list.SyncRoot) entries = list.OfType<object[]>().ToArray();
        foreach (var e in entries)
        {
            if (e is not [string title, Func<Control> build])
                continue;
            sections.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brushes.White });
            try { sections.Children.Add(build()); }
            catch (Exception ex) { sections.Children.Add(new TextBlock { Text = $"(couldn't show these settings: {ex.GetType().Name})", Foreground = Brushes.OrangeRed }); }
        }
        if (sections.Children.Count == 0)
            sections.Children.Add(new TextBlock { Text = "No plugin settings to show.", Foreground = Brushes.White });

        var close = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(16, 6) };
        close.Click += (_, _) => Close();

        var body = new DockPanel();
        DockPanel.SetDock(close, Dock.Bottom);
        body.Children.Add(close);
        body.Children.Add(new ScrollViewer { Content = sections, MaxHeight = Math.Max(200, layer.Bounds.Height - 200) });

        var box = new Border
        {
            Width = 560, Padding = new Thickness(24), CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x12, 0x16, 0x1C)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0x5A, 0xC8, 0xFF)), BorderThickness = new Thickness(1),
            Child = body,
        };
        Canvas.SetLeft(box, Math.Max(0, (layer.Bounds.Width - 560) / 2));
        Canvas.SetTop(box, 80);
        layer.Children.Add(box);
        _open = box;

        // When the menu goes away (Escape, starting a game...), the panel goes too.
        menu.DetachedFromVisualTree += OnMenuGone;
        void OnMenuGone(object? s, VisualTreeAttachmentEventArgs a) { menu.DetachedFromVisualTree -= OnMenuGone; Close(); }
    }

    private static void Close()
    {
        if (_open is { Parent: Panel parent } open)
            parent.Children.Remove(open);
        _open = null;
    }
}
