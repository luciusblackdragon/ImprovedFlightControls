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
//     Auto-level key     tap to switch auto-level, hold to change the key (Game\LevelKey.cs)
// =====================================================================================
using SE2Core;

namespace ImprovedFlightControls.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature Ground = null!, Level = null!, LevelTarget = null!, LevelCharacter = null!, LevelKeyFeature = null!;

    public static void Declare()
    {
        Ground = Feature.Define("Ground altimeter (flight HUD)", GroundAltimeter.Declare);
        Level = Feature.Define("Auto-level", AutoLevel.Declare);
        LevelTarget = Feature.Define("Auto-level (target-based gyro)", AutoLevel.DeclareTarget, Level);
        LevelCharacter = Feature.Define("Auto-level (character)", AutoLevel.DeclareCharacter, Level);
        LevelKeyFeature = Feature.Define("Auto-level key", LevelKey.Declare, Level);
    }

    /// <summary>Once a second, on the game's thread.</summary>
    public static void Tick()
    {
        LevelKey.Tick();
        AutoLevel.Tick();
    }
}
