# How it works

## The files

| File | What it does |
|---|---|
| `ImprovedFlightControlsPlugin.cs` | The front door. Waits for the game to start, opens the log and switches the features on. |
| `Game/Hooks.cs` | The list of features. Each is switched on separately, only if the game still has everything it needs. |
| `Game/GroundAltimeter.cs` | The GROUND readout and SEA LEVEL label on the flight HUD, and the green auto-level status under them. |
| `Game/AutoLevel.cs` | Keeps the ship level. |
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

Every game tick, the cockpit works out how fast you want the ship to turn (from your mouse and
keys) and hands that to the ship's gyroscopes as a "target turn rate" (`AngularControlData`).
That value is what the game sends to the server, and the gyroscopes push the ship towards it.

Straight after the cockpit sets it, while you're hands-off, auto-level replaces it:

1. It takes the cockpit's "up" and the direction straight up (away from gravity).
2. The turn that tips one onto the other is about the axis `up × skyward`. That axis is always at
   right angles to "up", so the extra turn has **no yaw** in it.
3. The turn rate is the angle off level × 2 × the strength setting, at most 1 rad/s
   (about 57°/s). Further from level turns faster, nearly level turns slowly, so it settles
   smoothly without overshooting.
4. The yaw part of the game's own turn is kept; its pitch and roll part is dropped and the
   levelling turn (in the ship's own directions) put in its place.

While you give pitch or roll input yourself (and for 80 ms after, to bridge the odd frame with
no mouse movement), it does nothing. After that, step 4 is the "rubber band": the game's
steering normally keeps pitching or rolling for a moment after you let go, fading out slowly;
auto-level drops that and pulls straight back to level. Below 0.5 m/s² of gravity it does
nothing.

### Target-based gyro mode

In this mode the cockpit keeps a target direction for the ship (`TargetControlData`, also what
the game sends to the server), and the gyroscopes steer the ship to it. Straight after the
cockpit updates the target, while you're hands-off, auto-level swings it towards level: the
same heading, nose on the horizon, cockpit up pointing at the sky. It moves a share of the way
each tick (about 6 × strength per second, so roughly instant), and updates the aim point that
goes with it. The gyroscopes then steer the ship there as they would for your own aiming.

## The key

The key is read from the game's raw input, the same way the game reads keys. A tap (pressed and
released within 3 seconds) switches auto-level on or off. Held for 3 seconds, the next key
pressed becomes the new key (keys already held are ignored, and Esc cancels). The key is saved in
`settings.txt`.

## When the game updates

Every part of the game the plugin relies on is checked at start-up. If an update renames or
removes something, only the feature that needs it switches off, the log says why, and the game
carries on normally.
