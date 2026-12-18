# Improved Flight Controls

A Space Engineers 2 client plugin for the SE2 Plugin Loader. Flight aids for piloting ships:

- **Ground altimeter.** The game's own altimeter shows your height above sea level. This adds
  an amber **▼ GROUND** readout just under it: your height above the actual ground beneath you.
  The game's altimeter gets a small **SEA LEVEL** label so the two can't be mixed up.
- **Auto-level.** Tap a key and, while you pilot a ship in gravity, the ship is gently kept level
  with the horizon: no nose-up or nose-down tilt and no roll. Turning left and right is still
  yours, and your own pitch and roll always win.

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

## Keys

| Key | What it does | Change it |
|---|---|---|
| **O** (tap) | Auto-level on/off | Hold the key for **3 seconds**: the HUD says "PRESS NEW AUTO-LEVEL KEY". Press the new key (Esc cancels). Saved straight away. |

O isn't used by the game's own controls and needs no Fn key on a laptop. Tapping does nothing
while you're typing in a text box. You can also set the key by hand in
`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt`, for example
`autolevel_key=Keyboard::I`, using the game's key names. In the same file,
`autolevel_strength=1.0` sets how firmly it levels (0.2 = gentle, 2 = firm).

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

## Logs

`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_<date>.log` (the last 10
are kept). See [Troubleshooting](docs/TROUBLESHOOTING.md).
