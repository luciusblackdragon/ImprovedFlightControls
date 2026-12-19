# Improved Flight Controls

A Space Engineers 2 client plugin for the SE2 Plugin Loader. Flight aids for piloting ships:

- **Ground altimeter.** The game's own altimeter shows your height above sea level. This adds
  an amber **▼ GROUND** readout just under it: your height above the actual ground beneath you.
  The game's altimeter gets a small **SEA LEVEL** label so the two can't be mixed up.
- **Auto-level.** Tap a key and, in gravity, your ship (or you, on a jetpack) is kept
  wings-level: roll is taken out, pitch and turning are yours.
- **Safe landing.** Tap a key and your ship can't come down faster than is safe for its height
  above the ground: 15 m/s under 100 m, a little faster higher up. Your own thrusters do the
  braking. The HUD always shows whether it's on.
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
3. Every height above the ground gets a safe descent speed: **15 m/s below 100 m**, and higher
   up a bit faster, so you can still slow to 15 m/s by 100 m. With the normal braking that's
   about **29 m/s at 200 m** and **40 m/s at 300 m**.
4. Hold "down" from 200 m and the ship comes down firmly, slowing as it gets lower. As you
   get close to the safe speed your down thrust is eased off, and at the safe speed it does
   nothing. If you're coming down faster than that (falling, or arriving fast from higher
   up), it thrusts upwards: gently just over, fully when well over. While it's doing either,
   the box says **SAFE LANDING - MAX DESCENT 29 m/s** (the safe speed where you are), in
   whichever unit your speedometer uses: 15 m/s is 54 km/h or 34 mph.
5. Only your downward speed is limited. Flying sideways or climbing near the ground isn't.
6. Tap **I** again to switch it off. It's remembered between games.

The height is your height above the GROUND, as the plugin's own ground altimeter shows it (not
the game's sea-level altimeter). It works like you would by hand, through your cockpit's
thrust keys: letting go of "down" and pressing "up". So it works the same in single player and
on any server, and the server doesn't need the plugin. Your own keys go back the moment it's no
longer needed. Under **Settings → Plugins** you can change the landing speed, the height, and
the braking: lower braking is gentler and slower from high up, higher is quicker but needs
stronger up thrusters.

- Auto-level only turns the ship as fast as its gyroscopes allow, so a big ship with few gyros
  levels slowly.
- In space (no gravity) auto-level does nothing; the HUD still shows it's on.
- The HUD messages appear with the ground altimeter, so they show near planets and moons.
- Safe landing brakes with your up thrusters, so it needs some. Set the braking lower if your
  ship can't slow down as fast as it allows.
- Safe landing measures from your cockpit, like the ground altimeter. A tall ship's lowest
  point is nearer the ground than the cockpit.
- A ship falling from very high up, or with weak up thrusters, can still arrive faster than
  the safe speed; it then brakes as hard as the thrusters can.
- The compass follows the camera, so in third person it shows where the camera looks.

## Logs

`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_<date>.log` (the last 10
are kept). See [Troubleshooting](docs/TROUBLESHOOTING.md).
