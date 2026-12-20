// =====================================================================================
// Game\Compass.cs - a line compass across the top of the screen, on planets
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Near a planet or moon, a strip across the top centre of the screen shows which way
//   you're LOOKING: N, NE, E ... with tick marks every 5° and the exact heading under the
//   centre mark. It slides as you turn, like a compass in a flight sim. "North" is the
//   planet's north pole - the same north as the Planet Maps plugin uses - so the compass
//   and the map agree.
//
//   It hides itself in space, at the poles (where "north" stops meaning anything), whenever
//   a game screen is open over the HUD (control panel, inventory, Escape menu, toolbar,
//   map... - anything that shows the mouse pointer), while the game's HUD is hidden, and
//   when switched off in settings.
//
// HOW
//   1. Every frame the game draws its GPS markers (only while the HUD is showing). Just
//      after that, this reads where the camera is pointing and works out the heading on
//      the nearest planet. It only stores two numbers.
//   2. The strip itself is drawn once, then simply slid sideways on the screen thread about
//      60 times a second - cheap, so it can't slow the game down.
//
// THREADS
//   Step 1 on the game's thread (inside its HUD step); step 2 on the screen ("UI") thread.
// =====================================================================================
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.UI.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;
using SE2Core;
using Path = Avalonia.Controls.Shapes.Path;

namespace ImprovedFlightControls.Game;

internal static class Compass
{
    private const double PixelsPerDegree = 4;     // the strip shows 150° across its 600 pixels
    private const double Width = 600, Height = 46;
    private const long StaleMs = 250;             // no reading this long: the HUD isn't showing

    private static Feature _feature = null!;
    private static FieldInfo? _camera;            // GPSMarkerRenderSessionComponent._cameraComponent

    // The latest heading (degrees, 0 = north, 90 = east) and when it was read.
    private static double _heading;
    private static long _readAt;
    private static bool _loggedFirst, _loggedNoPlace;
    private static long _nextShowTry;

    /// <summary>Tells SE2Core what this feature hooks into (see Game\Hooks.cs).</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        f.Postfix(typeof(GPSMarkerRenderSessionComponent), "DrawHUDMarkers", typeof(Compass), nameof(DrawPostfix));
        _camera = f.NeedField(typeof(GPSMarkerRenderSessionComponent), "_cameraComponent");
        // Optional: without these the compass still works, it just can't tell a menu is open.
        _uiEngine = Bind.Field(typeof(GPSMarkerRenderSessionComponent), "_uiEngineComponent", out _);
        _cursorScreens = Bind.Field(typeof(SharedUIComponent), "_cursorVisibleScreenHandles", out _);
    }

    private static FieldInfo? _uiEngine;         // GPSMarkerRenderSessionComponent._uiEngineComponent
    private static FieldInfo? _cursorScreens;    // SharedUIComponent._cursorVisibleScreenHandles: screens showing the mouse pointer
    private static volatile SharedUIComponent? _sharedUI;
    private static object? _sharedUIFor;

    // ---------------------------------------------------------------- 1. the heading

    /// <summary>Runs after the game draws its GPS markers: works out the heading and stores it (game thread).</summary>
    private static void DrawPostfix(GPSMarkerRenderSessionComponent __instance)
    {
        if (!Settings.Compass)
            return;
        _feature.Run(() =>
        {
            // The game's own HUD switch: when the HUD is hidden, so is the compass.
            if (_uiEngine?.GetValue(__instance) is UIEngineComponent ui && !ui.ScreenManager.UIVisible)
                return;
            if (_camera!.GetValue(__instance) is not CameraComponent camera || Sessions.Client is not { } session)
                return;
            if (!ReferenceEquals(session, _sharedUIFor)) { _sharedUI = session.TryGet<SharedUIComponent>(); _sharedUIFor = session; }   // once per world
            var tracker = session.TryGet<PlanetTrackerSessionComponent>();
            if (tracker == null)
                return;
            var transform = camera.Data.GetWorldTransform();
            if (tracker.TryGetClosestPlanet(transform.Position) is not { } found || found.Distance > found.Planet.Component.MaxAltimeterRadius)
                return;                                   // in space: no compass
            var planet = found.Planet.Transform;

            // Everything in the planet's own frame, where its north pole is straight "up" (+Y).
            var local = Keen.VRage.Core.WorldTransform.TransformInv(transform.Position, planet);
            double len = local.Length();
            if (len < 1) return;
            Vector3 up = (Vector3)(local / len);
            Vector3 forward = Keen.VRage.Core.WorldTransform.TransformDirectionInv(Vector3.Transform(Vector3.Forward, transform.Orientation), planet);

            Vector3 north = Vector3.UnitY - up * up.Y;        // towards the north pole, along the ground
            if (north.LengthSquared() < 1e-4f) return;        // at a pole
            north = Vector3.Normalize(north);
            Vector3 east = Vector3.Cross(north, up);
            float n = Vector3.Dot(forward, north), e = Vector3.Dot(forward, east);
            if (n * n + e * e < 1e-4f) return;                // looking straight up or down: keep the last heading

            double heading = Math.Atan2(e, n) * 180 / Math.PI;
            Volatile.Write(ref _heading, heading < 0 ? heading + 360 : heading);
            Interlocked.Exchange(ref _readAt, Environment.TickCount64);
            if (!_loggedFirst) { _loggedFirst = true; Log.Write("Compass reading the heading (near a planet)."); }
            // Put it on screen if it isn't yet (tried again every couple of seconds until it works).
            if (_root == null && Environment.TickCount64 >= _nextShowTry)
            {
                _nextShowTry = Environment.TickCount64 + 2000;
                Dispatcher.UIThread.Post(() => _feature.Run(Show));
            }
        });
    }

    // ---------------------------------------------------------------- 2. the strip

    private static Control? _root;
    private static TranslateTransform? _slide;
    private static TextBlock? _readout;

    private static IBrush White(byte a = 0xE6) => new SolidColorBrush(Color.FromArgb(a, 0xE6, 0xEC, 0xF0));
    private static IBrush Amber() => new SolidColorBrush(Color.FromArgb(0xFF, 0xF2, 0xB8, 0x3A));

    /// <summary>Builds the compass and puts it on screen (once), then keeps it sliding.</summary>
    private static void Show()
    {
        if (_root != null)
            return;
        var window = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (window == null || OverlayLayer.GetOverlayLayer(window) is not { } layer)
        {
            if (!_loggedNoPlace) { _loggedNoPlace = true; Log.Write("Compass: no place on screen to draw it yet - will keep trying."); }
            return;
        }

        // The strip: 720° worth (one full turn either side), so it can slide without a gap.
        var strip = new Canvas { Width = 720 * PixelsPerDegree, Height = Height, IsHitTestVisible = false };
        // Tick marks, in a few shapes of up to ~50 lines each (the game's UI dislikes big shapes).
        for (int part = 0; part < 4; part++)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
                for (int deg = -180 + part * 180; deg < part * 180; deg += 5)
                {
                    double x = (deg + 180) * PixelsPerDegree;
                    double tall = deg % 45 == 0 ? 14 : deg % 15 == 0 ? 9 : 5;
                    g.BeginFigure(new Point(x, 18), false);
                    g.LineTo(new Point(x, 18 + tall));
                    g.EndFigure(false);
                }
            strip.Children.Add(new Path { Data = geometry, Stroke = White(0xB0), StrokeThickness = 1.5 });
        }
        // Labels: compass points every 45°, numbers in between every 15°.
        for (int deg = -180; deg < 540; deg += 15)
        {
            int d = ((deg % 360) + 360) % 360;
            string? point = d switch { 0 => "N", 45 => "NE", 90 => "E", 135 => "SE", 180 => "S", 225 => "SW", 270 => "W", 315 => "NW", _ => null };
            var label = new TextBlock
            {
                Text = point ?? d.ToString(), FontSize = point != null ? 14 : 10,
                FontWeight = point != null ? FontWeight.Bold : FontWeight.Normal,
                Foreground = d == 0 ? Amber() : White(point != null ? (byte)0xF0 : (byte)0xA0),
                Width = 40, TextAlignment = TextAlignment.Center,
            };
            Canvas.SetLeft(label, (deg + 180) * PixelsPerDegree - 20);
            Canvas.SetTop(label, point != null ? 0 : 3);
            strip.Children.Add(label);
        }
        _slide = new TranslateTransform();
        strip.RenderTransform = _slide;

        // The window onto the strip (only the middle 150° shows), fading to clear at the ends.
        var window150 = new Border
        {
            Width = Width, Height = Height, ClipToBounds = true, Child = new Canvas { Children = { strip } },
            OpacityMask = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, 0.18), new GradientStop(Colors.Black, 0.82), new GradientStop(Colors.Transparent, 1) },
            },
        };

        // The centre mark and the exact heading under it.
        var mark = new Path
        {
            Data = Geometry.Parse("M 0,0 L 6,0 L 3,7 Z"), Fill = Amber(), Width = 6, Height = 7,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 10, 0, 0),
        };
        _readout = new TextBlock { FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Amber(), Text = "000°" };
        var readoutBox = new Border
        {
            Child = _readout, BorderBrush = Amber(), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0x00, 0x00)), Padding = new Thickness(6, 0),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, Height, 0, 0),
        };

        var panel = new Grid { Width = Width, Height = Height + 22, IsHitTestVisible = false, IsVisible = false };
        panel.Children.Add(window150);
        panel.Children.Add(mark);
        panel.Children.Add(readoutBox);
        _root = panel;
        layer.Children.Add(panel);

        void Centre()
        {
            Canvas.SetLeft(panel, Math.Max(0, (layer.Bounds.Width - Width) / 2));
            Canvas.SetTop(panel, 6);
        }
        Centre();
        layer.PropertyChanged += (_, e) => { if (e.Property == Visual.BoundsProperty) _feature.Run(Centre); };

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) => _feature.Run(Update);
        timer.Start();
        Log.Write("Compass placed at the top of the screen.");
    }

    private static string _shownText = "";
    private static PropertyInfo? _countProperty;

    /// <summary>
    /// Is a game screen open over the HUD? The game shows the mouse pointer exactly while one
    /// is (control panel, inventory, Escape menu...), and keeps a list of those screens.
    /// Read on the screen thread, where the game changes that list.
    /// </summary>
    private static bool MenuOpen()
    {
        if (_cursorScreens == null || _sharedUI is not { } shared)
            return false;
        try
        {
            if (_cursorScreens.GetValue(shared) is not { } set)
                return false;
            _countProperty ??= set.GetType().GetProperty("Count");
            return _countProperty?.GetValue(set) is int n && n > 0;
        }
        catch { return false; }
    }

    /// <summary>About 60 times a second on the screen thread: slide the strip, or hide it.</summary>
    private static void Update()
    {
        if (_root == null || _slide == null || _readout == null)
            return;
        bool show = Settings.Compass && Environment.TickCount64 - Interlocked.Read(ref _readAt) < StaleMs && !MenuOpen();
        if (_root.IsVisible != show)
            _root.IsVisible = show;
        if (!show)
            return;
        double heading = Volatile.Read(ref _heading);
        // Strip position: heading h sits at x = (h + 180) * ppd; put it in the middle of the window.
        double x = Width / 2 - (heading + 180) * PixelsPerDegree;
        if (Math.Abs(_slide.X - x) > 0.05)
            _slide.X = x;
        string text = $"{Math.Round(heading) % 360:000}°";
        if (text != _shownText) { _shownText = text; _readout.Text = text; }
    }
}
