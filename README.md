# Improved Flight Controls

A Space Engineers 2 client plugin for the SE2 Plugin Loader. Flight aids for piloting ships:

- **Ground altimeter.** The game's own altimeter shows your height above sea level. This adds
  an amber **▼ GROUND** readout just under it: your height above the actual ground beneath you.
  The game's altimeter gets a small **SEA LEVEL** label so the two can't be mixed up.
- **Auto-level.** Tap a key and, in gravity, your ship (or you, on a jetpack) is kept
  wings-level: roll is taken out, pitch and turning are yours.
- **Safe landing.** Tap a key and your ship can't go faster than 15 m/s while it's under 100 m
  above the ground. Your own thrusters do the braking. The HUD always shows whether it's on.
- **Compass.** Near a planet or moon, a line compass across the top of the screen shows which
  way you're looking (N, NE, E ... and the exact heading). It hides while a game screen is open.
- **Plugin settings.** A **Plugins** tab in the game's own **Settings** screen, in the game's
  style, with every setting and key of this plugin.

(This plugin was planned as "Collision Assist". The collision warnings are still planned; see
[the plan](docs/COLLISION-ASSIST-PLAN.md).)

## Before you run it

This is a community plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start. Only run it if you trust
where you got it, and back up any save you care about first.

## Privacy in one line

No internet access and no personal data collected. The only files it writes are its own
settings file and its local log, which contains no ship, player or place names and has your
Windows user name removed. See [Privacy and security](docs/PRIVACY-AND-SECURITY.md).

## Install (SE2 Plugin Loader)

Use the folder `ImprovedFlightControls`, which contains `plugin.json`,
`ImprovedFlightControls.dll` and `0Harmony.dll`. Add it to the loader as a local plugin, or copy
the folder into `%APPDATA%\SpaceEngineers2\PluginLoader\Plugins\`, enable it, and start the game.

It runs alongside other loader plugins: it uses its own Harmony id and the same Harmony version
(2.4.2) as the other loader plugins. If you used the ground altimeter in Ship Stats before 0.4.0,
it now lives here; update Ship Stats too, so you don't get two.

## Use it

### Ground altimeter

Fly near a planet or moon. The amber **▼ GROUND** readout appears just under the game's own
altimeter on the right of the flight HUD. Both hide themselves in space. Within 3 km of the
ground it measures the real terrain straight below you (towards the planet's centre), so hills,
cliffs and dug-out ground read correctly; in a cave it shows your height above the cave floor.
Higher up it uses the planet's terrain formula, which can be a few tens of metres off.

### Auto-level

Auto-level keeps you **wings-level**: it takes out roll, so you're never tipped to one side.
Pitch (nose up and down) and yaw (left and right) are always yours.

1. Sit in a cockpit, or fly as a character with the jetpack, near a planet or moon (anywhere
   with gravity).
2. Tap **O**. The flight HUD shows a green **AUTO-LEVEL ON** under the GROUND readout.
3. The ship (or you) rolls back upright and stays there. Pitching and turning work as normal.
4. Roll yourself whenever you like: auto-level lets go while you do and, like a rubber band,
   rolls straight back to level the moment you let go. With the nose pointing nearly straight
   up or down there's no "level" for the wings, so it waits until you pitch back.
5. Tap **O** again to switch it off.

If the HUD says **AUTO-LEVEL ON - ...**, auto-level is on but can't steer right now, and the
rest says why: for example "not flying a ship or jetpack" or "no gravity here".

It works with both of the game's steering modes: normal steering and the cockpit's
"target-based gyro" mode. In target-based mode it rolls the aiming target back to level (keeping
where the nose points) and the gyroscopes follow it.

### Safe landing

1. Fly a ship near a planet or moon.
2. Tap **I**. The flight HUD shows a blue **SAFE LANDING ON** box (grey **SAFE LANDING OFF**
   when it's off), in its own spot under the other readouts.
3. While you're less than 100 m above the ground, the ship won't go faster than 15 m/s. When
   it's holding you back, the box says **SAFE LANDING - LIMITING TO 15 m/s**.
4. "100 m" is the height above the GROUND, as the plugin's own ground altimeter shows it
   (not the game's sea-level altimeter). Braking starts at that height, not before, so come
   down at a sensible speed: a ship that hits 100 m at 100 m/s may not slow to 15 m/s in time.
   For that, switch on **Safe landing look-ahead** (Settings → Plugins, off to start with):
   coming down fast, it then also starts braking higher up, early enough to be at 15 m/s by
   100 m. Below 100 m it always limits, whether look-ahead is on or off.
5. Tap **I** again to switch it off. It's remembered between games.

It uses the game's own speed limit, so the thrusters brake smoothly; it never grabs the ship.
The limit is on your total speed (climbing and sideways too), and it also applies with the
cockpit's speed boost on. Only your ship is affected, plus anything docked to it.
If your inertia dampeners are off, it uses them only while you're too fast. It works in
single player, when hosting, and on dedicated servers (there it brakes through your cockpit's
thrust input, as if you pressed the keys). The speed and the
height can be changed in **Settings → Plugins**.

### Compass

Near a planet or moon, a strip across the top centre of the screen shows the direction you're
**looking**, with N, NE, E... and the exact heading (000-359°) under the centre mark. North is
the planet's north pole, the same north as the Planet Maps plugin. It hides in space, at the
very poles, while the HUD is hidden, and whenever a game screen (control panel, inventory,
Escape menu, toolbar setup...) is open. Switch it off in **Settings → Plugins**.

### Plugin settings

Open the game's **Settings** (main menu, or the menu you get with Escape in game) and pick
the **Plugins** tab, after Controls. It looks and works like the game's own tabs: point at a
setting to see what it does on the right. It has auto-level on/off and strength, safe landing
on/off, top speed and height above the ground, the compass, and a button for each key (click
it, then press the new key). Changes are saved straight away; there's no need to press Apply.

## Keys

| Key | What it does | Change it |
|---|---|---|
| **O** (tap) | Auto-level on/off | **Settings → Plugins** → click the key button, or hold the key for **3 seconds** and press the new key (Esc cancels). |
| **I** (tap) | Safe landing on/off | The same. |

O and I aren't used by the game's own controls and need no Fn key on a laptop. Tapping does
nothing while you're typing in a text box. Everything is also in
`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt` (see
[How it works](docs/HOW-IT-WORKS.md#settings)).

## Known limits

- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can switch a feature off;
  the log says which.
- The ground altimeter measures from the block you are controlling the ship from (usually the
  cockpit), not from the lowest point of the ship.
- Auto-level keeps the **cockpit** level. A cockpit built at an angle on its ship levels the
  cockpit, not the ship.
- Auto-level only turns the ship as fast as its gyroscopes allow, so a big ship with few gyros
  levels slowly.
- In space (no gravity) auto-level does nothing; the HUD still shows it's on.
- The HUD messages appear with the ground altimeter, so they show near planets and moons.
- On a server, safe landing brakes by adjusting your cockpit's thrust input (like pressing
  the keys yourself), so it's a little less smooth than in single player, and needs thrusters
  pointing the right way to brake.
- Safe landing measures from your cockpit, like the ground altimeter. A tall ship's lowest
  point is nearer the ground than the cockpit.
- A ship coming down very fast with weak brakes can still reach 100 m faster than 15 m/s; the
  limit then brakes it as hard as the thrusters can.
- The compass follows the camera, so in third person it shows where the camera looks.

## Logs

`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_<date>.log` (the last 10
are kept). See [Troubleshooting](docs/TROUBLESHOOTING.md).
