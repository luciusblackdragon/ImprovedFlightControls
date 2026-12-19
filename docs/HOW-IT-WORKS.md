# How it works

## The files

| File | What it does |
|---|---|
| `ImprovedFlightControlsPlugin.cs` | The front door. Waits for the game to start, opens the log and switches the features on. |
| `Game/Hooks.cs` | The list of features. Each is switched on separately, only if the game still has everything it needs. |
| `Game/GroundAltimeter.cs` | The GROUND readout and SEA LEVEL label on the flight HUD, and the auto-level and safe landing status boxes under them. Also hands the ground height to safe landing. |
| `Game/AutoLevel.cs` | Keeps the ship (or your jetpacking character) wings-level. |
| `Game/SafeLanding.cs` | Safe landing: a safe descent speed for every height above the ground. |
| `Game/Compass.cs` | The line compass at the top of the screen. |
| `Game/SpeedUnits.cs` | Writes speeds in your speedometer's unit (m/s, km/h, mph), with the game's own converter. |
| `Game/Keys.cs` | The two keys (auto-level, safe landing): tap to switch, hold to change. |
| `Game/PluginSettingsTab.cs` | The **Plugins** tab in the game's Settings screen, built from the game's own controls. |
| `Game/FlightSettingsPage.cs` | This plugin's section of that tab. |
| `FlightStatus.cs` | The status lines the HUD shows (AUTO-LEVEL ON, SAFE LANDING ON, key changed, ...). |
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

## Safe landing

Every height above the ground has a safe descent speed: the touchdown speed (7 mph, about
3 m/s) at the ground, and above it the fastest descent that can still be slowed to the
touchdown speed by the time you're down, braking at the set rate (2 m/s²):
`v = sqrt(touchdown² + 2 × braking × height)`. That gives about 14 mph at 10 m, 31 mph at 50 m
and 45 mph at 100 m. The altimeter measures from the cockpit, so the last 3 m count as "on the
ground".

The touchdown speed is kept in miles per hour (`settings.txt`) and shown in your speedometer's
unit, using the game's own speed converter (`Game/SpeedUnits.cs`); the sums are done in metres
per second.

1. Ten times a second, the ground altimeter's height reading is handed to safe landing, with
   the ship's position and which way is down (towards the planet's centre).
2. Every game tick while you're in the cockpit (on your PC), just before your PC's world
   ticks - the same point where your own key presses take effect, so the change is used and
   sent to the server like a key press (a change made inside the game's per-tick work isn't
   sent) - safe landing looks at the
   cockpit's "movement" value: which thrust keys you're pressing, in the ship's own frame, the
   value the game uses for thrust and sends to the server. It reads the ship's velocity and
   works out how fast you're coming down.
3. What's compared with the safe speed depends on how steeply you're coming down. Steeply
   (more than about 30° below level), it's your whole speed, as on the speedometer, and the
   direction it works against is the way you're moving; nearly level, it's only the downward
   part; in between, a smooth blend. (A tilted ship holding "down" slides along its own
   "down", so without this the speedometer would read well above the limit.)
   The speed is lightly smoothed (about a fifth of a second), because on a server the
   ship's speed as seen from your PC jumps a little from reading to reading. The safe speed
   is read for where you'll be about half a second from now. Then two separate jobs:
   - **Going down.** While you hold "down", only part of that key is let through: all of it
     when you're far under the safe speed, less and less as you near it, none at it. So speed
     can't build faster than the brakes could undo, however strong the down thrusters are.
     It follows your own key exactly, so it adds no sideways push.
   - **Braking.** Over the safe speed, it thrusts against your motion in proportion to how
     far over you are, plus a "hold" part that builds up slowly until it's what this ship
     needs to stay at the safe speed (whatever its weight, thrusters or dampener setting).
     At low speed it brakes straight up rather than against the direction of travel, which
     is too uncertain there and would push the ship sideways.
4. The moment it isn't needed, your own value is put back exactly. If you press or release a
   key meanwhile, that's noticed and used.

Nothing is stored in the ship or your save. Because it works through the same value your keys
set, it behaves the same in single player, when hosting and on dedicated servers, and the
server doesn't need the plugin.

**Why not a toolbar slot?** The game saves each toolbar slot into your world as "this block
setting on that block", and runs it on the server. A slot for a setting the game doesn't have
could stop the world loading for anyone without the plugin, so safe landing uses a key and
the Settings → Plugins tab instead.

## The compass

Every frame while the HUD is showing, just after the game draws its GPS markers, the compass
reads where the camera is pointing. In the planet's own frame (where the north pole is "up",
the same frame Planet Maps uses) it works out north and east along the ground below you, and
the heading is the angle of your view between them. The strip of marks and letters is drawn
once; about 60 times a second it is only slid sideways, which costs almost nothing. With no
fresh reading for a quarter of a second (HUD hidden, paused), it hides. It also hides while a
game screen is open: the game keeps a list of the screens that show the mouse pointer
(control panel, inventory, Escape menu...), and the compass hides while that list isn't empty.

## The keys

The keys are read from the game's raw input, the same way the game reads keys. A tap (pressed
and released within 3 seconds) switches its feature on or off. Held for 3 seconds, or after
clicking the key's button on the Settings → Plugins tab, the next key pressed becomes the new key (keys already
held are ignored, Esc cancels, and a key already used by the other feature is refused). Keys
are saved in `settings.txt`.

## Plugin settings

Each time the game makes its Settings screen (`OptionsScreen`), right after it has built its
six tabs, the plugin adds a seventh, **Plugins**, to the same tab strip. The game shows the
selected tab's contents in its own content area, so the plugin's page sits exactly where the
others do. The page is built the way the game's own tabs are (checked against the game's code):
each row is the game's description wrapper, a name on the left with the game's text style, and
the game's own on/off switch, slider (with - and + buttons) or wide button on the right, with
the spacing and column widths taken from the game's resources. Pointing at a row shows its
explanation in the game's description area. Settings are saved as you change them, so the
game's Apply button isn't involved. If a game update renames the switch, plain tick boxes are
used instead.

The tab is shared: plugins by the same author each add a section to one list that .NET keeps
in memory while the game runs (it's never written anywhere). Whichever plugin gets there first
adds the tab; the others only add their section, so there is only ever one Plugins tab.

## Settings

`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt` (all of it can be changed on the
Settings → Plugins tab instead):

| Line | Default | Meaning |
|---|---|---|
| `autolevel_key=Keyboard::O` | O | Auto-level's key (the game's key names). |
| `autolevel_strength=1.0` | 1.0 | How firmly it levels, 0.2 (gentle) to 2 (firm). |
| `safelanding=off` | off | Safe landing on or off. |
| `safelanding_key=Keyboard::I` | I | Safe landing's key. |
| `safelanding_touchdown_mph=7` | 7 | Descent speed at the ground, in miles per hour, 2 to 34 (7 mph is about 3 m/s or 11 km/h). |
| `safelanding_braking=2` | 2 | Higher up, it allows only descent speeds it can slow down from at this rate before the ground, 1 to 8 m/s². |
| `compass=on` | on | The line compass. |

## When the game updates

Every part of the game the plugin relies on is checked at start-up. If an update renames or
removes something, only the feature that needs it switches off, the log says why, and the game
carries on normally.
