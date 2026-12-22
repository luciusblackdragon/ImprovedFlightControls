# Improved Flight Controls

A plugin for **Space Engineers 2** that makes flying easier. By Lucius Blackdragon.
Version 0.5.8. It is a client plugin: it runs on your PC only, and a server does not need it.

What you get:

| Feature | What you see and do |
|---|---|
| **Ground altimeter** | The game's altimeter shows your height above sea level. This adds an amber **GROUND** readout under it with your height above the real ground, and a small **SEA LEVEL** label so the two cannot be mixed up. |
| **Auto-level** | Tap **O** and the game keeps your ship (or you, on a jetpack) wings-level in gravity, a planet's or a station's. You still control pitch and turning. |
| **Safe landing** | Tap **I** and you cannot come down faster than is safe for your height. Only your **vertical (downward) speed** is limited; forward and sideways speed never is. It gets slower the lower you are, down to a gentle touchdown. Your own thrusters do the braking. |
| **Cockpit zoom** | In a cockpit, hold **\\** and turn the mouse wheel to magnify the view up to 8x, in first or third person. Tap **\\** to go back to normal. |
| **Compass** | A strip across the top of the screen near a planet or moon shows which way you are looking (N, NE, E ... and the exact heading). |
| **Plugin settings** | A **Plugins** tab in the game's own **Settings** screen, with every switch, slider and key of this plugin. |

The collision warnings this plugin was once planned to have **do not exist**. There is only a design
note, see [the plan](docs/COLLISION-ASSIST-PLAN.md).

## Before you run it

This is a community plugin, not part of the game. **A plugin is code that runs inside the game
with the same access to your PC as any program you start.** Only run it if you trust where you
got it. If you are not sure, read the source code first: it is all in this repository, and it is
small. Back up any save you care about before trying a new plugin.

See [Privacy and security](docs/PRIVACY-AND-SECURITY.md) for exactly what this plugin reads and
writes. In short: no internet access, no personal data collected.

## Requirements

- Windows, and the Steam version of Space Engineers 2.
- A way to load plugins: the **SE2 Plugin Loader**, or the game's `-plugins:` start option (the
  zip has a `launch.cmd` that uses it).
- A game build the plugin was made for, or newer. If a game update changes something the plugin
  relies on, only that feature switches itself off and the game carries on normally (see
  [Troubleshooting](docs/TROUBLESHOOTING.md)).

## Install

With the SE2 Plugin Loader:

1. Get the folder `ImprovedFlightControls`. It holds `plugin.json`, `ImprovedFlightControls.dll`
   and `0Harmony.dll`.
2. Add it to the loader as a local plugin, or copy the whole folder into
   `%APPDATA%\SpaceEngineers2\PluginLoader\Plugins\`.
3. Enable the plugin in the loader.
4. Start the game.

Without the loader (zip download): unzip it, keep the files together and double-click
`launch.cmd`. It finds the game through Steam and starts it with the plugin.

It works next to other loader plugins. It uses the same Harmony version (2.4.2) as they do. If
you used the ground altimeter in Ship Stats before this plugin had it, update Ship Stats too, so
you do not get two.

## Keys

| Key | What it does | How to change it |
|---|---|---|
| **O** | Tap: auto-level on or off. | Hold it for 3 seconds, then press the new key (Esc cancels). Or use the button in Settings > Plugins. |
| **I** | Tap: safe landing on or off. | The same way. |
| **\\** | Either \\ key (next to Enter, or next to left Shift on UK keyboards). In a cockpit: hold it and turn the mouse wheel to zoom in (wheel forward) or out (wheel back). Tap it to go back to normal view. | The same way (hold it for 3 seconds without turning the wheel). |

The keys do nothing while you are typing in a text box. A key already used by another of the
plugin's features is refused. The HUD tells you what happened ("AUTO-LEVEL ON", "PRESS NEW AUTO-LEVEL KEY (Esc cancels)",
"AUTO-LEVEL KEY: P", ...).

## Settings

Open **Settings > Plugins** (from the main menu or the Escape menu). Changes work at once and are
saved at once; the game's Apply button is not needed.

| Setting | Range | Default | Remembered between games |
|---|---|---|---|
| Auto-level on/off | | off | **No**: it always starts off. |
| Auto-level strength | 20% to 200% | 100% | Yes |
| Auto-level key | | O | Yes |
| Safe landing on/off | | off | Yes |
| Safe landing touchdown speed | 2 to 34 mph (shown in your speedometer's unit) | 7 mph | Yes |
| Safe landing braking | 1 to 8 | 2 | Yes |
| Safe landing key | | I | Yes |
| Compass on/off | | on | Yes |

Speeds are shown in the unit of your speedometer (m/s, km/h or mph, set under the game's
Settings > Game). The touchdown speed is stored in miles per hour.

## Files it writes

Only these two kinds, both in `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\`:

| File | What it is |
|---|---|
| `settings.txt` | The settings above, as plain text. You can edit it with the game closed; odd values are ignored. |
| `ImprovedFlightControls_<date>_<time>_<id>.log` | A plain-text diary for troubleshooting. One file per game start; the newest 10 are kept. |

It never touches game files or your saves.

## How to use it

### Ground altimeter

1. Fly near a planet or moon.
2. The amber **GROUND** readout appears just under the game's altimeter on the right of the
   flight HUD. Both hide themselves in space.

Within 3 km of the ground it measures the real terrain straight below you, so hills, cliffs and
dug-out ground read correctly. Higher up it uses the planet's terrain formula, which can be tens
of metres off on hills. It measures from your cockpit, so a landed ship shows a few metres, not 0.

### Auto-level

Auto-level keeps you **wings-level**: it removes roll. Pitch (nose up and down) and yaw (turning
left and right) are always yours.

1. Sit in a cockpit, or fly as a character with the jetpack, where there is gravity: near a
   planet or moon, or inside the range of a station's gravity generators.
2. Tap **O**. A green **AUTO-LEVEL ON** box appears under the GROUND readout.
3. The ship rolls back upright and stays there.
4. Roll yourself whenever you like. It lets go while you roll and, like a rubber band, rolls
   straight back to level when you let go.
5. Tap **O** again to switch it off.

If the box says **AUTO-LEVEL ON - (reason)**, it is on but cannot steer right now: "not flying a
ship or jetpack", "no gravity here" or "nose straight up or down" (with the nose nearly vertical
there is no "level"). It works in both of the game's steering modes (normal and target-based
gyro) and as a character with the jetpack.

**At a station.** The game's gravity generator blocks pull only on a character who is walking,
not on ships or jetpack flight. Auto-level still works out which way the station's gravity
points where you are, and levels you to that, so you arrive the right way up for its floors. A
planet's gravity comes first: the station's is only used where the planet's is too weak to
count. Nothing about how your ship flies or falls is changed.

### Safe landing

1. Fly a ship near a planet or moon.
2. Tap **I**. A blue **SAFE LANDING ON** box appears (grey **SAFE LANDING OFF** when off) in its
   own spot under the other readouts.
3. Every height has a safe descent (vertical) speed that shrinks all the way down. With the defaults:
   about 45 mph at 100 m, 31 mph at 50 m, 14 mph at 10 m and 7 mph at the ground.
4. While you come down slower than that, your keys work as normal. As you get close to the safe
   speed the "down" key is eased off, and at the safe speed it does nothing.
5. If you are coming down faster than the safe speed (falling, or arriving fast from higher up),
   it also thrusts upwards: gently just over, fully when well over.
6. While it is doing either, the box says **SAFE LANDING - MAX DESCENT 31 mph** (the safe vertical speed where you
   are, in your speedometer's unit).
7. Tap **I** again to switch it off. The on/off choice is remembered.

**The limit applies to your vertical speed only** - how fast you are losing height. Your forward
and sideways speed is never limited, so the number on your speedometer can be higher than the
safe speed while you fly along. Climbing is not limited either. A lower **braking** setting is gentler and slower from high up;
a higher one is quicker but needs strong up thrusters.

### Cockpit zoom

Sit in a cockpit, hold the zoom key (**\\**) and turn the mouse wheel. Forward zooms in, back
zooms out, in steps of 1.5x, 2x, 3x, 4x, 6x and 8x; the HUD shows each step ("ZOOM 4x", "ZOOM
OFF"). Let go of the key and the zoom stays, so you can fly zoomed in. Tap the key to go back
to normal view at once. It works in first and third person.

While the key is held, the wheel only zooms: the game's own uses of the wheel (moving the
third-person camera in and out, stepping through the toolbar) wait until you let go.

The zoom narrows the camera's field of view, like a telescope, starting from your own
field-of-view setting. It switches itself off within two or three seconds of leaving the seat, and is not
saved: every flight starts at normal view.

### Compass

Near a planet or moon the strip appears at the top centre of the screen. North is the planet's
north pole. It hides itself in space, at the poles, while a game screen is open (inventory,
control panel, Escape menu ...) and while the game's HUD is hidden. Switch it off in Settings > Plugins.

## Known limits

- The HUD boxes appear with the ground altimeter, so they show near planets and moons only.
- Safe landing needs the ground reading (near a planet or moon) and brakes with your up
  thrusters. A ship with weak ones can still arrive faster than the safe speed; it then brakes
  as hard as it can.
- Safe landing measures from the cockpit. A tall ship's lowest point is nearer the ground.
- Auto-level only turns as fast as the ship's gyroscopes allow; in space, away from any
  gravity generator, it does nothing.
- The compass follows the camera, so in third person it shows where the camera looks.
- Cockpit zoom does not slow your mouse steering down: zoomed right in, small mouse movements
  turn the view a lot. It asks the game to slow mouse-look by the same amount, but the
  cockpit's steering does not use that.
- Keys can be keyboard keys. Mouse buttons can be written into `settings.txt` by hand, but the
  "press the new key" step only accepts the keyboard.

## Single player and multiplayer

The plugin changes only your own PC's controls: the same values your keys and mouse would set
(thrust keys, turn rate, jetpack roll). The game sends those to the server like normal input, so
it works the same in single player, when hosting and on a dedicated server, and **the server
does not need the plugin**. The plugin has no network code of its own and sends nothing else.
Nothing is stored in your ship or save. (Servers may have their own rules about client plugins:
that is up to the server.)

## Build from source

You need Windows, the .NET 9 SDK (a newer SDK also works) and Space Engineers 2 installed from Steam
(the plugin is compiled against the game's own files).

1. Clone this repository.
2. Run `dotnet build -c Release` in the repository folder. The first build finds your game through
   Steam and remembers its folder in `Game2Dir.local.props` (this file stays on your PC).
3. The result is in `bin\Release\`, and a ready-to-import loader folder is created in
   `dist\loader\ImprovedFlightControls\`.
4. Optional: `deploy.cmd` builds, copies and starts the game with the plugin (`deploy.cmd --no-launch`
   only builds and copies). `package.ps1` makes the zip.

The Release build contains no paths from your PC (no user name or folder names).

## Logs and help

The log is in `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\`. See
[Troubleshooting](docs/TROUBLESHOOTING.md). To understand the inside, see
[How it works](docs/HOW-IT-WORKS.md).

## Licence

MIT, see `LICENSE`. This plugin includes Harmony (MIT); its licence text is `0Harmony-LICENSE.txt`.
Repository: https://github.com/luciusblackdragon/ImprovedFlightControls
