// =====================================================================================
// Game\GroundAltimeter.cs - a second altimeter on the flight HUD: height above the GROUND
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The game's own altimeter (right of the flight HUD) shows your height above "sea level" -
//   a fixed sphere around the planet - so over a mountain it can say 900 m while the rock is
//   just below you. This adds a small amber "GROUND" readout just UNDER that altimeter,
//   showing your height above the actual terrain beneath you, and labels the game's own one
//   "SEA LEVEL" so the two can't be mixed up.
//
//   Both only appear near a planet or moon, and hide themselves in space. Under them are
//   the auto-level status and the safe landing status (SAFE LANDING ON/OFF), each in its own
//   fixed spot so nothing overlaps.
//
//   The ground height is also handed to safe landing (Game\SafeLanding.cs).
//
// HOW
//   1. Every time the game updates the flight HUD's figures, this works out the distance from
//      the ship down to the ground (at most 10 times a second). Within 3 km of the ground it
//      casts an invisible line ("ray") straight down towards the planet's centre and takes the
//      first bit of real terrain it touches, so hills, cliffs and dug-out ground are measured
//      exactly. Higher up (or if the ray finds nothing), it falls back to the planet's terrain
//      formula, which is close enough at that height but can be tens of metres off on hills.
//   2. When the game builds its altimeter on screen, this adds the "SEA LEVEL" label above it
//      and the "GROUND" readout below it, and keeps them lined up with it.
//   3. Ten times a second the readout is given the latest ground height.
//
// THREADS
//   Step 1 runs wherever the game updates its HUD figures; it only stores one number.
//   Steps 2 and 3 run on the screen ("UI") thread.
// =====================================================================================
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.Game2.Client.UI.HUD.Flight;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Queries;
using Keen.VRage.Voxels.Components;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class GroundAltimeter
{
    private const string AltimeterType = "Keen.Game2.Client.UI.HUD.Flight.HUDAltimeter";

    private static Feature _feature = null!;
    private static PropertyInfo? _target;        // FlightHUDViewModel.Target: what you're flying
    private static FieldInfo? _tracker;          // FlightHUDViewModel._planetTracker

    // The latest ground height in metres; NaN = no ground in range (e.g. in space).
    // "volatile" makes sure the screen thread always sees the newest value.
    private static volatile float _ground = float.NaN;
    private static long _nextQuery;              // when the next ground query may run (ms)

    /// <summary>How far down the ray looks (m). Beyond this the terrain formula is used.</summary>
    private const float RayLength = 3000f;

    // The game's altimeters that already have a readout, so one is never added twice.
    private static readonly ConditionalWeakTable<Control, object> Partnered = new();

    private static bool _loggedLayout;

    /// <summary>Tells SE2Core what this feature hooks into (see Game\Hooks.cs).</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        f.Postfix(typeof(FlightHUDViewModel), "Update", typeof(GroundAltimeter), nameof(UpdatePostfix));
        f.Postfix(AltimeterType, "OnApplyTemplate", typeof(GroundAltimeter), nameof(ApplyTemplatePostfix));
        _target = f.NeedProperty(typeof(FlightHUDViewModel), "Target");
        _tracker = f.NeedField(typeof(FlightHUDViewModel), "_planetTracker");
        f.NeedType(AltimeterType);
    }

    // ---------------------------------------------------------------------------------
    // 1. Working out the ground height
    // ---------------------------------------------------------------------------------

    private static void UpdatePostfix(FlightHUDViewModel __instance) => _feature.Run(() =>
    {
        long now = Environment.TickCount64;
        if (now < _nextQuery)
            return;
        _nextQuery = now + 100;
        // A planet that's still loading (or being removed) can make the query fail; that just
        // means "no reading this time", not a reason to switch the feature off.
        try { _ground = Measure(__instance); }
        catch { _ground = float.NaN; }
        if (float.IsNaN(_ground)) SafeLanding.Report(default, default, float.NaN);
    });

    /// <summary>Height above the terrain under the ship, or NaN if there's no planet nearby.</summary>
    private static float Measure(FlightHUDViewModel vm)
    {
        if (_target!.GetValue(vm) is not Entity target || _tracker!.GetValue(vm) is not PlanetTrackerSessionComponent tracker)
            return float.NaN;
        Keen.VRage.Library.Mathematics.Vector3D pos = target.Data.GetWorldTransform().Position;
        // The velocity the game's own speedometer shows (the same entity, the same data).
        _targetVelocity = target.Data.TryGet<Keen.VRage.Physics.Data.RigidBodyData>(out var body) ? body.LinearVelocity : null;
        var closest = tracker.TryGetClosestPlanet(pos);
        if (closest is not { } found)
            return float.NaN;
        var (planet, distance) = found;
        // Same rule as the game's altimeter: beyond this the HUD counts you as "in space".
        if (distance > planet.Component.MaxAltimeterRadius)
            return float.NaN;

        // The ship's position relative to the planet's centre, then the formula's surface point below it.
        var local = (Vector3)Keen.VRage.Core.WorldTransform.TransformInv(pos, planet.Transform);
        bool haveSurface = planet.Component.QuerySurfacePosition(local, out Vector3 surface, 0, true);

        // Near the ground: measure the real terrain with a ray straight down.
        float estimate = haveSurface ? Vector3.Distance(local, surface) : 0;
        if (!haveSurface || estimate < RayLength)
        {
            Keen.VRage.Library.Mathematics.Vector3D toCentre = planet.Transform.Position - pos;
            double len = toCentre.Length();
            if (len > 1 && RayDown(pos, (Vector3)(toCentre / len)) is float hit)
                return Reported(pos, planet, hit);
        }
        if (!haveSurface)
            return float.NaN;
        float height = Vector3.Distance(local, surface);
        // Below the surface (e.g. in a cave or tunnel) counts as 0.
        if (local.LengthSquared() < surface.LengthSquared())
            height = 0;
        return float.IsFinite(height) ? Reported(pos, planet, height) : float.NaN;
    }

    private static Vector3? _targetVelocity;

    /// <summary>Hands the reading to safe landing too (with which way is down), then returns it.</summary>
    private static float Reported(Keen.VRage.Library.Mathematics.Vector3D pos, PlanetTrackerSessionComponent.Planet planet, float height)
    {
        Keen.VRage.Library.Mathematics.Vector3D toCentre = planet.Transform.Position - pos;
        double len = toCentre.Length();
        SafeLanding.Report(pos, len > 1 ? (Vector3)(toCentre / len) : default, height, _targetVelocity);
        return height;
    }

    /// <summary>
    /// Distance from <paramref name="from"/> to the first real terrain along <paramref name="down"/>,
    /// or null if there's none within <see cref="RayLength"/>. Every hit is returned, and only
    /// terrain (voxel) hits count, so the ship itself and anything else in the way are ignored.
    /// Reads the physics world only; changes nothing.
    /// </summary>
    private static float? RayDown(Keen.VRage.Library.Mathematics.Vector3D from, Vector3 down)
    {
        var session = Sessions.Client;
        var physics = session?.TryGet<IPhysics>();
        if (session == null || physics == null)
            return null;
        using Buffer<SweepQueryHit> hits = default;
        var args = new RayCastArgs { Position = from, Direction = down * RayLength };
        physics.CastRay(hits, in args, default);
        double best = double.PositiveInfinity;
        foreach (var hit in (BufferReference<SweepQueryHit>)hits)
            if (hit.Fraction < best && VoxelStorageComponentBase.IsEntityVoxel((Scene: session.Scene, Entity: hit.Body)))
                best = hit.Fraction;
        return double.IsFinite(best) ? (float)(best * RayLength) : null;
    }

    // ---------------------------------------------------------------------------------
    // 2. Placing the labels
    // ---------------------------------------------------------------------------------

    /// <summary>Runs right after any altimeter gets its look ("template") applied.</summary>
    private static void ApplyTemplatePostfix(TemplatedControl __instance) => _feature.Run(() =>
    {
        if (Partnered.TryGetValue(__instance, out _))
            return;
        if (__instance.Parent is not Grid grid)
        {
            LogLayoutOnce($"The game's altimeter isn't where expected (inside {__instance.Parent?.GetType().Name ?? "nothing"}) - ground altimeter not shown.");
            return;
        }
        Partnered.Add(__instance, new object());
        // Add it a moment later: templates are applied while the screen is being laid out,
        // and adding to the layout in the middle of that isn't safe.
        var original = __instance;
        Dispatcher.UIThread.Post(() => _feature.Run(() => AddPartner(original, grid)));
    });

    // Amber, so the ground reading can't be mistaken for the game's white sea-level one.
    private static IBrush Amber() => new SolidColorBrush(Color.FromArgb(0xFF, 0xF2, 0xB8, 0x3A));

    private static void AddPartner(TemplatedControl altimeter, Grid grid)
    {
        if (altimeter.Parent != grid)
            return; // the HUD was rebuilt in the meantime

        // "SEA LEVEL" just above the game's altimeter.
        var seaLabel = new TextBlock
        {
            Text = "SEA LEVEL", FontSize = 11, IsHitTestVisible = false, IsVisible = false,
            Foreground = new SolidColorBrush(Color.FromArgb(0xB0, 0xE6, 0xEC, 0xF0)),
        };

        // The ground readout just below it: an amber outlined box, "▼ GROUND" and the height.
        var value = new TextBlock { FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Amber(), Text = "-" };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = "▼ GROUND", FontSize = 11, Foreground = Amber(), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(value);
        var box = new Border
        {
            Child = row, BorderBrush = Amber(), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0x00, 0x00)),
            Padding = new Thickness(8, 3), IsHitTestVisible = false, IsVisible = false,
        };

        // Auto-level status, just under the GROUND readout (green, so it can't be mistaken for it).
        var statusText = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Green() };
        var status = new Border
        {
            Child = statusText, BorderBrush = Green(), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0x00, 0x00)),
            Padding = new Thickness(8, 2), IsHitTestVisible = false, IsVisible = false,
        };

        // Safe landing, in a box of its own just under that (blue, so it stands apart). Each line
        // has its own fixed spot, so none of them can overlap another or the game's readouts.
        var landingText = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold };
        var landing = new Border
        {
            Child = landingText, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0x00, 0x00)),
            Padding = new Thickness(8, 2), IsHitTestVisible = false, IsVisible = false,
        };

        // All four sit on a layer of their own in the altimeter's cell. That layer (a Canvas)
        // asks the HUD for no room at all, so however wide a box gets (SAFE LANDING - LIMITING
        // is much longer than SAFE LANDING ON), the game's own readouts never move.
        var layer = new Canvas { ClipToBounds = false, IsHitTestVisible = false };
        Grid.SetColumn(layer, Grid.GetColumn(altimeter));
        Grid.SetRow(layer, Grid.GetRow(altimeter));
        Grid.SetRowSpan(layer, Grid.GetRowSpan(altimeter));
        Grid.SetColumnSpan(layer, Grid.GetColumnSpan(altimeter));
        var items = new (Control Box, Func<double, double> Offset)[]
        {
            (seaLabel, half => -(half + 10)),   // centre of each box, measured from the altimeter's centre
            (box, half => half + 20),
            (status, half => half + 50),
            (landing, half => half + 78),
        };
        foreach (var (c, _) in items)
            layer.Children.Add(c);
        grid.Children.Add(layer);

        // Centre each box under the altimeter, just outside its top and bottom edges.
        void Place()
        {
            var a = altimeter.Bounds;
            double half = (a.Height > 0 ? a.Height : altimeter.Height) / 2;
            if (!double.IsFinite(half) || half <= 0) half = 100;
            double cx = a.X - layer.Bounds.X + a.Width / 2, cy = a.Y - layer.Bounds.Y + half;
            foreach (var (c, offset) in items)
            {
                var size = c.Bounds.Size;
                Canvas.SetLeft(c, Math.Round(cx - size.Width / 2));
                Canvas.SetTop(c, Math.Round(cy + offset(half) - size.Height / 2));
            }
        }
        Place();
        altimeter.PropertyChanged += (_, e) => { if (e.Property == Visual.BoundsProperty) _feature.Run(Place); };
        layer.PropertyChanged += (_, e) => { if (e.Property == Visual.BoundsProperty) _feature.Run(Place); };
        foreach (var (c, _) in items)
            c.PropertyChanged += (_, e) => { if (e.Property == Visual.BoundsProperty) _feature.Run(Place); };

        LogLayoutOnce("Ground altimeter placed under the sea-level altimeter.");
        StartFeeding(altimeter, seaLabel, box, value, status, statusText, landing, landingText);
    }

    private static void LogLayoutOnce(string message)
    {
        if (_loggedLayout) return;
        _loggedLayout = true;
        Log.Write(message);
    }

    // ---------------------------------------------------------------------------------
    // 3. Feeding it the latest height
    // ---------------------------------------------------------------------------------

    private static IBrush Blue() => new SolidColorBrush(Color.FromArgb(0xFF, 0x5A, 0xC8, 0xFF));
    private static IBrush Grey() => new SolidColorBrush(Color.FromArgb(0xC0, 0xA0, 0xA8, 0xB0));

    private static IBrush Green() => new SolidColorBrush(Color.FromArgb(0xFF, 0x5C, 0xE0, 0x8A));

    private static void StartFeeding(TemplatedControl original, Control seaLabel, Control box, TextBlock value, Control status, TextBlock statusText,
        Border landing, TextBlock landingText)
    {
        IBrush on = Blue(), off = Grey();
        string? shownLanding = null;
        Avalonia.Data.Converters.IValueConverter? converter = null;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) => _feature.Run(() =>
        {
            float g = _ground;
            // Shown only when the game's own altimeter is showing and there's ground in range.
            bool show = original.IsEffectivelyVisible && !original.Classes.Contains("Empty") && float.IsFinite(g);
            seaLabel.IsVisible = show;
            box.IsVisible = show;
            if (show)
                value.Text = g >= 10000 ? $"{g / 1000:0.0} km" : $"{g:#,0} m";

            string? message = FlightStatus.Current;
            status.IsVisible = message != null && original.IsEffectivelyVisible;
            if (message != null)
                statusText.Text = message;

            // Safe landing: always shown while flying (on or off), so you know which it is.
            // Its speed is written the way the game's speedometer writes speeds (m/s, km/h or
            // mph, whichever you picked in the game's settings), using the game's own converter.
            if (converter == null && landing.TryFindResource("UISpeedUnitConverter", landing.ActualThemeVariant, out var found))
                converter = found as Avalonia.Data.Converters.IValueConverter;
            if (converter is { } c)
                SafeLanding.FormatSpeed = v =>
                {
                    try { return c.Convert(v, typeof(string), null, System.Globalization.CultureInfo.CurrentCulture) as string is { Length: > 0 } text ? text : $"{v:0} m/s"; }
                    catch { return $"{v:0} m/s"; }
                };
            SafeLanding.UpdateHud();
            string? landingLine = FlightStatus.Landing;
            landing.IsVisible = landingLine != null && original.IsEffectivelyVisible;
            if (landingLine != null && landingLine != shownLanding)
            {
                shownLanding = landingLine;
                var brush = landingLine.EndsWith("OFF", StringComparison.Ordinal) ? off : on;
                landingText.Text = landingLine;
                landingText.Foreground = brush;
                landing.BorderBrush = brush;
            }
        });
        // Only tick while it's on screen; the HUD is rebuilt from time to time.
        box.AttachedToVisualTree += (_, _) => timer.Start();
        box.DetachedFromVisualTree += (_, _) => timer.Stop();
        if (TopLevel.GetTopLevel(box) != null) timer.Start();
    }
}
