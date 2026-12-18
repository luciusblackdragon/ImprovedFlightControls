# How it works

## The files

| File | What it does |
|---|---|
| `ImprovedFlightControlsPlugin.cs` | The front door. Waits for the game to start, opens the log and switches the features on. |
| `Game/Hooks.cs` | The list of features. Each is switched on separately, only if the game still has everything it needs. |
| `Game/GroundAltimeter.cs` | The GROUND readout and SEA LEVEL label on the flight HUD, and the green auto-level status under them. |
| `Game/AutoLevel.cs` | Keeps the ship (or your jetpacking character) wings-level. |
| `Game/LevelKey.cs` | The auto-level key: tap to switch, hold to change it. |
| `FlightStatus.cs` | The status message the HUD shows (AUTO-LEVEL ON, key changed, ...). |
| `Settings.cs` | Reads and writes `settings.txt`. |
| `SE2Core/` | A small shared safety library: the log, and checking that the game still has what a feature needs. |

## The ground altimeter

The game's altimeter measures from a fixed "sea level" sphere around the planet. At most ten
times a second, the plugin measures your height above the ground:

- **Within 3 km of the ground** it casts a ray (an invisible line) 3 km straight down towards
  the planet's centre and takes the nearest point where it touches terrain. Anything that isn't
  terrain (your own ship, other ships, characters) is skipped. This is the real ground, hills
  and digging included. The ray only reads the physics world; it changes nothing.
- **Higher up, or if the ray finds nothing**, it asks the planet's terrain formula for the
  surface point beneath you, the same way the game does for its own checks. That's accurate
  enough from high up, but it ignores small terrain detail, so on hills it can be tens of metres
  off. That is why it isn't used near the ground. It
shows the result in an amber **▼ GROUND** box just under the game's own altimeter, and adds a
**SEA LEVEL** label above the game's one.

## Auto-level

Auto-level only takes out **roll**: it keeps the cockpit's (or your character's) "up" tipped
neither left nor right. Pitch and yaw are never touched.

"Level" is worked out the same way everywhere: take the direction straight up (away from
gravity) and tip it forward or back until it's at right angles to the nose. That's where "up"
would be with the wings level and the nose where it is now. The roll error is the angle from
the current "up" to that, measured around the nose. With the nose within about 15° of straight
up or down there's no meaningful "level", so it waits.

It acts only while you're not rolling yourself (and 80 ms after you let go, to bridge the odd
frame with no input). Below 0.5 m/s² of gravity it does nothing.

### Normal ship steering

Every game tick, the cockpit works out how fast you want the ship to turn (from your mouse and
keys) and hands that to the ship's gyroscopes as a "target turn rate" (`AngularControlData`).
That value is what the game sends to the server, and the gyroscopes push the ship towards it.
Straight after the cockpit sets it, auto-level:

1. keeps its pitch and yaw parts;
2. drops its roll part (the game's steering normally keeps rolling for a moment after you let
   go, fading out slowly: dropping that is the "rubber band");
3. puts in a roll about the nose of the roll error × 2 × the strength setting, at most 1 rad/s
   (about 57°/s). Further from level rolls faster, nearly level slowly, so it settles without
   overshooting.

### Target-based gyro mode

In this mode the cockpit keeps a target direction for the ship (`TargetControlData`, also what
the game sends to the server), and the gyroscopes steer the ship to it. Straight after the
cockpit updates the target, auto-level rolls it towards wings-level, keeping where the nose
points. It moves a share of the way each tick (about 6 × strength per second, so roughly
instant); the gyroscopes then roll the ship there as they would for your own input.

### Character with jetpack

The game sends your character's movement keys as "inputs" (how hard each is pressed;
`ControlData`, sent to the server like a ship's). Every tick, after the game has sent them, when
you're flying with the jetpack and not rolling, auto-level sets the roll input itself: a full
roll key press when you're about 19° off level (× strength), less and less as you come upright,
nothing when level. Your other keys are passed on unchanged. As soon as you roll yourself, land,
or switch auto-level off, the game gets exactly your own keys back.

## The key

The key is read from the game's raw input, the same way the game reads keys. A tap (pressed and
released within 3 seconds) switches auto-level on or off. Held for 3 seconds, the next key
pressed becomes the new key (keys already held are ignored, and Esc cancels). The key is saved in
`settings.txt`.

## When the game updates

Every part of the game the plugin relies on is checked at start-up. If an update renames or
removes something, only the feature that needs it switches off, the log says why, and the game
carries on normally.
