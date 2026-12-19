// =====================================================================================
// Game\PluginSettingsTab.cs - a "Plugins" tab in the game's own Settings screen
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Adds one tab, PLUGINS, after the game's own tabs (Game, GUI, Display, Graphics, Audio,
//   Controls) in the Settings screen - the one you open from the main menu or the Escape
//   menu. It is built from the game's own pieces (its switches, sliders, buttons, headings
//   and layout), so it looks and works like the other tabs: a name on the left, the control
//   on the right, and an explanation on the right-hand side when you point at a setting.
//   Changes are saved straight away; the game's Apply button isn't needed.
//
//   SHARED BETWEEN PLUGINS
//   Several of Lucius Blackdragon's plugins can add sections to the same tab. They meet in
//   a small list kept by .NET for the whole game (AppDomain data, never saved anywhere):
//   each plugin adds "title + how to build my section". Whichever plugin's code runs first
//   adds the tab; the others see it's there. So there is only ever one Plugins tab.
//
//   This file is written so it can be copied unchanged into another plugin.
// =====================================================================================
using System.Collections;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Keen.Game2.Client.UI.Library.Controls.ContentControls;
using Keen.Game2.Client.UI.Menu.Options;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class PluginSettingsTab
{
    private const string RegistryKey = "LuciusBlackdragon.PluginSettings.v1";
    private const string TabName = "LuciusBlackdragonPluginsTab";

    private static Feature _feature = null!;
    private static FieldInfo? _tabs;             // OptionsScreen.PART_TabControl
    private static FieldInfo? _descriptionField; // OptionsScreen.PART_SettingsDescriptionTextBlock (optional)
    private static bool _logged;

    public static void Declare(Feature f)
    {
        _feature = f;
        f.Postfix(typeof(OptionsScreen), ".ctor", typeof(PluginSettingsTab), nameof(ScreenPostfix));
        _tabs = f.NeedField(typeof(OptionsScreen), "PART_TabControl");
        _descriptionField = Bind.Field(typeof(OptionsScreen), "PART_SettingsDescriptionTextBlock", out _);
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

    /// <summary>Adds this plugin's section to the tab (once).</summary>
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

    // ---------------------------------------------------------------- the tab

    // The explanation text on the right of the Settings screen being built (UI thread only).
    private static TextBlock? _description;

    /// <summary>Runs each time the game makes its Settings screen: adds our tab if no plugin has yet.</summary>
    private static void ScreenPostfix(OptionsScreen __instance) => _feature.Run(() =>
    {
        if (_tabs!.GetValue(__instance) is not TabControl tabs)
            return;
        foreach (var item in tabs.Items)
            if (item is Control { Name: TabName })
                return;                         // another plugin already added it

        _description = _descriptionField?.GetValue(__instance) as TextBlock;
        // The game shows the selected tab's Content in its own content area; a ready-made
        // control is shown as it is.
        tabs.Items.Add(new TabItem { Name = TabName, Header = "Plugins", Content = BuildPage() });
        _description = null;
        if (!_logged) { _logged = true; Log.Write("Plugins tab added to the Settings screen."); }
    });

    /// <summary>Every plugin's section, one after the other, scrolling like the game's tabs.</summary>
    private static Control BuildPage()
    {
        var page = new StackPanel { Margin = new Thickness(0, 0, 11, 0) };
        object[][] entries;
        var list = Registry();
        lock (list.SyncRoot) entries = list.OfType<object[]>().ToArray();
        foreach (var e in entries)
        {
            if (e is not [string title, Func<Control> build])
                continue;
            page.Children.Add(Title(title));
            try { page.Children.Add(build()); }
            catch (Exception ex) { page.Children.Add(Note($"(couldn't show these settings: {ex.GetType().Name})")); }
        }
        if (page.Children.Count == 0)
            page.Children.Add(Note("No plugin settings to show."));
        return new ScrollViewer
        {
            Content = page,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
    }

    // ---------------------------------------------------------------- the game's building blocks
    // Built the way the game's own tabs are (Settings > Game, Graphics, Controls...): the same
    // controls, the same style names, the same spacing values from the game's resources.

    /// <summary>A section heading, like the category names on the Controls tab.</summary>
    public static Control Title(string text)
    {
        var t = new TextBlock { Text = text };
        t.Classes.Add("OptionTitle");
        Resource(t, "Margin-Medium", (c, v) => c.Margin = (Thickness)v);
        return t;
    }

    /// <summary>A small line of plain text.</summary>
    public static Control Note(string text)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        t.Classes.Add("OptionSubTitle");
        Resource(t, "Margin-Medium", (c, v) => c.Margin = (Thickness)v);
        return t;
    }

    /// <summary>An on/off switch row.</summary>
    public static Control OnOff(string label, string description, bool value, Action<bool> changed)
    {
        // The game's switch isn't public, so it's made by name; if a game update changes it,
        // a plain tick box is used instead and the setting still works.
        if (SwitchType() is { } type && type.GetField("IsCheckedProperty", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is AvaloniaProperty prop
            && Activator.CreateInstance(type) is Control s)
        {
            s.SetValue(prop, value);
            s.Classes.Add("OptionSubTitle");
            s.PropertyChanged += (_, e) => { if (e.Property == prop && e.NewValue is bool on) changed(on); };
            return Row(label, description, s);
        }
        var box = new CheckBox { IsChecked = value };
        box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
        return Row(label, description, box);
    }

    private static Type? _switchType;
    private static bool _switchLooked;

    private static Type? SwitchType()
    {
        if (!_switchLooked)
        {
            _switchLooked = true;
            _switchType = typeof(SliderControl).Assembly.GetType("Keen.Game2.Client.UI.Library.Controls.ContentControls.Switch");
            if (_switchType == null || !typeof(Control).IsAssignableFrom(_switchType) || _switchType.GetConstructor(Type.EmptyTypes) == null)
            {
                _switchType = null;
                Log.Write("Plugins tab: the game's on/off switch wasn't found; using tick boxes.");
            }
        }
        return _switchType;
    }

    /// <summary>
    /// A slider row (the game's slider, with its - and + buttons and the value shown).
    /// <paramref name="changed"/> runs a moment after the last change, so dragging doesn't
    /// save many times.
    /// </summary>
    public static Control Slider(string label, string description, double min, double max, double value, int decimals, Action<double> changed)
    {
        var s = new SliderControl { Minimum = min, Maximum = max, Rounding = decimals, FormatString = "F" + decimals };
        s.Value = value;
        s.Classes.Add("OptionSubTitle");
        var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        timer.Tick += (_, _) => { timer.Stop(); changed(s.Value); };
        s.PropertyChanged += (_, e) => { if (e.Property == SliderControl.ValueProperty) { timer.Stop(); timer.Start(); } };
        s.DetachedFromVisualTree += (_, _) => { if (timer.IsEnabled) { timer.Stop(); changed(s.Value); } };
        return Row(label, description, s);
    }

    /// <summary>A wide button row, like the key buttons on the game's Controls tab.</summary>
    public static Control ButtonRow(string label, string description, Button button)
    {
        button.Height = 40;
        button.MinWidth = 320;
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return Row(label, description, button);
    }

    /// <summary>
    /// One row: the name on the left, the control on the right, and the explanation shown on
    /// the right of the screen while you point at (or select) the row.
    /// </summary>
    public static Control Row(string label, string description, Control value)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var space = new ColumnDefinition { Width = new GridLength(40) };
        var valueCol = new ColumnDefinition { Width = new GridLength(420) };
        grid.ColumnDefinitions.Add(space);
        grid.ColumnDefinitions.Add(valueCol);
        Resource(grid, "Margin-Medium", (c, v) => c.Margin = (Thickness)v);
        Resource(grid, "SpaceWidth", (_, v) => { if (v is GridLength g) space.Width = g; });
        Resource(grid, "ValueWidth", (_, v) => { if (v is GridLength g) valueCol.Width = g; });

        var name = new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        name.Classes.Add("OptionSubTitle");
        Resource(name, "Margin-Large-Horizontal", (c, v) => c.Margin = (Thickness)v);
        Grid.SetColumn(name, 0);
        grid.Children.Add(name);

        var holder = new Grid();
        Grid.SetColumn(holder, 2);
        holder.Children.Add(value);
        grid.Children.Add(holder);

        var row = new DescriptionControl { Content = grid };
        var text = _description;
        if (text != null)
        {
            // The game clears the explanation and looks for its own text first; ours goes in after.
            void Show(object? s, RoutedEventArgs e) => text.Text = description;
            row.PointerEntered += Show;
            row.GotFocus += Show;
        }
        return row;
    }

    /// <summary>
    /// Applies one of the game's layout values (spacing, column widths) once the control is
    /// on screen, where the game's resources can be found. If it isn't found, the control
    /// keeps a sensible value of its own.
    /// </summary>
    private static void Resource<T>(T control, string key, Action<T, object> apply) where T : Control
    {
        void Attached(object? s, VisualTreeAttachmentEventArgs e)
        {
            control.AttachedToVisualTree -= Attached;
            try
            {
                if (control.TryFindResource(key, control.ActualThemeVariant, out var v) && v != null)
                    apply(control, v);
            }
            catch (InvalidCastException) { }    // a different kind of value in a later game version
        }
        control.AttachedToVisualTree += Attached;
    }
}
