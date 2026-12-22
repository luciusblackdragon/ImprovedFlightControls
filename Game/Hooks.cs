// =====================================================================================
// Game\Hooks.cs - the list of the plugin's features
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The plugin is split into separate "features", each switched on on its own. Before a
//   feature is switched on, the plugin checks that every part of the game it relies on is
//   still there; if a game update has changed something, only that feature stays off (and
//   the log says why) - the game and the other features carry on normally.
//
//   The features:
//     Ground altimeter   height above the terrain on the flight HUD (Game\GroundAltimeter.cs)
//     Auto-level         keeps the ship level in gravity, normal steering (Game\AutoLevel.cs)
//     Auto-level (target-based gyro)   the same, in the cockpit's target-based gyro mode
//     Auto-level (character)           the same, flying as a character with the jetpack
//     Auto-level in station gravity    lets auto-level use a station's gravity generator
//                        blocks, which the game doesn't apply to ships (Game\StationGravity.cs)
//     Safe landing       a safe descent speed for every height above the ground, through
//                        the cockpit's thrust input, from your PC (Game\SafeLanding.cs)
//     Compass            line compass across the top of the screen (Game\Compass.cs)
//     Cockpit zoom       hold the zoom key and turn the mouse wheel to magnify the view
//                        while you pilot, first or third person (Game\CockpitZoom.cs)
//     Keys               tap to switch, hold to change the key (Game\Keys.cs)
//     Plugin settings    a Plugins tab in the game's Settings screen with this plugin's settings
//                        (Game\PluginSettingsTab.cs, Game\FlightSettingsPage.cs)
// =====================================================================================
using SE2Core;

namespace ImprovedFlightControls.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature Ground = null!, Level = null!, LevelTarget = null!, LevelCharacter = null!,
        Landing = null!, Station = null!, CompassFeature = null!, Zoom = null!, KeysFeature = null!, Menu = null!;

    public static void Declare()
    {
        Ground = Feature.Define("Ground altimeter (flight HUD)", GroundAltimeter.Declare);
        Level = Feature.Define("Auto-level", AutoLevel.Declare);
        LevelTarget = Feature.Define("Auto-level (target-based gyro)", AutoLevel.DeclareTarget, Level);
        LevelCharacter = Feature.Define("Auto-level (character)", AutoLevel.DeclareCharacter, Level);
        // On its own, so if it ever breaks, auto-level still works on planets.
        Station = Feature.Define("Auto-level in station gravity", StationGravity.Declare);
        // Safe landing needs the ground altimeter's height readings.
        Landing = Feature.Define("Safe landing", SafeLanding.Declare, Ground);
        CompassFeature = Feature.Define("Compass (top of screen)", Compass.Declare);
        Zoom = Feature.Define("Cockpit zoom", CockpitZoom.Declare);
        KeysFeature = Feature.Define("Keys (auto-level, safe landing, zoom)", Keys.Declare);
        Menu = Feature.Define("Plugin settings (Settings > Plugins tab)", PluginSettingsTab.Declare);
    }

    /// <summary>Once, right after the features are installed.</summary>
    public static void Init()
    {
        if (Landing.On) SafeLanding.Init();
        if (Menu.On) FlightSettingsPage.Register();
    }

    /// <summary>Once a second, on the game's thread.</summary>
    public static void Tick()
    {
        Keys.Tick();
        AutoLevel.Tick();
        CockpitZoom.Tick();
    }
}
