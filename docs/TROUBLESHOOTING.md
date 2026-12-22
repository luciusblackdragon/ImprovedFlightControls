# Troubleshooting

## Where is the log?

`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\` (paste that into the Windows Explorer address
bar). Open the **newest** `ImprovedFlightControls_<date>_<time>_<id>.log` with Notepad. The game
starts twice, so you may see two files for one start: the newest is the real game. The newest 10
are kept.

The log has no ship, player or place names, and folder paths with your Windows user name are
replaced by `%APPDATA%`, so it is safe to share when you report a problem.

## What the log lines mean

| Line | Meaning |
|---|---|
| `Plugin loaded (v0.5.8).` | The plugin started. If this is missing, the loader did not load it: check it is enabled. |
| `Feature "Ground altimeter (flight HUD)": ON (2 hooks)` | The ground altimeter can work. |
| `Feature "Auto-level": ON (1 hooks)`, `"Auto-level (target-based gyro)"`, `"Auto-level (character)"` | Auto-level can work in normal steering, target-based gyro mode, and as a character. |
| `Feature "Safe landing": ON (5 hooks)` | Safe landing can work. |
| `Feature "Compass (top of screen)": ON (1 hooks)` | The compass can work. |
| `Feature "Keys (auto-level, safe landing)": ON (0 hooks)` | The keys can work (0 hooks is normal: it listens to the keyboard). |
| `Feature "Plugin settings (Settings > Plugins tab)": ON (1 hooks)` | The Plugins tab can be added. |
| `Feature "...": OFF - ...` | A game update changed something that feature needs. The reason follows. The rest still works. Please report it with the log. |
| `Feature "...": switched OFF: ...` | The feature failed while running and switched itself off. The error is in the log just above. |
| `Keys ready (auto-level O, safe landing I).` | The keys are listening. |
| `Ground altimeter placed under the sea-level altimeter.` | The GROUND readout was added to the HUD. |
| `Plugins tab added to the Settings screen.` | The tab is there (logged the first time you open Settings). |
| `Auto-level switched on.` / `off.` | The auto-level key was tapped. |
| `Cockpit steering seen (normal steering)` / `(target-based gyro mode)` | Which steering mode the cockpit uses (each logged once). |
| `Character movement seen (...)` | Your character was seen, so jetpack levelling can work (logged once). |
| `Auto-level is levelling (first time this session).` | It has started levelling (logged once). |
| `Auto-level is on but not turning the ship: ...` | It is on, and the reason follows (see below). |
| `Safe landing switched on.` / `off.` | The safe landing key was tapped, or its switch used. |
| `Safe landing is easing your descent (first time this session): ...` | It adjusted your thrust keys (logged once). |
| `Safe landing: ... m up, safe ... mph, speed ...` | Diagnostic numbers while you come down low (about 3 lines a second, at most 3000 per game). |
| `Compass reading the heading (near a planet).` / `Compass placed at the top of the screen.` | The compass is working. |
| `AUTO-LEVEL key changed to ...` / `SAFE LANDING key changed to ...` | A new key was chosen. |
| `... key '...' isn't a key the game knows - using the default.` | The key name in `settings.txt` is not valid; the default key is used. |
| `settings.txt unreadable, using defaults (...)` / `settings.txt couldn't be saved (...)` | The settings file could not be read or written. Check the folder is not read-only. |
| `NOTICE: ...` | A message meant for the player, for example that features are unavailable on this game build. |

## The plugin does nothing at all

1. Check the log exists and says `Plugin loaded`. No log means the game did not load the plugin:
   check it is enabled in the plugin loader, and that `ImprovedFlightControls.dll` and
   `0Harmony.dll` are in the same folder.
2. Look at the `Feature ...` lines. Lines saying `OFF` mean a game update changed something.
   Update the plugin, or report it with the log.

## Auto-level does nothing

- Check the log says `Auto-level switched on.` (it always starts off each game: tap **[**, or
  switch it on in Settings > Plugins).
- It needs gravity: it does nothing in space.
- A ship with no working gyroscopes cannot turn.
- Look at the green HUD box: **AUTO-LEVEL ON - (reason)**. The log has the same reason.

| Reason | What to do |
|---|---|
| not flying a ship or jetpack | Sit in the cockpit, or switch the jetpack on. If you are, send the log: the line `Cockpit steering seen (...)` says which steering mode the game used. |
| no gravity here | There is no "level" in space. |
| nose straight up or down | Pitch back towards the horizon: with the nose vertical, "wings level" has no meaning. |

If the box just says **AUTO-LEVEL ON**, it is working, or you are rolling yourself (it lets go
while you roll), or the ship is already level.

## Auto-level wobbles or is too slow

Change **Auto-level strength** in Settings > Plugins: lower (for example 50%) if it wobbles,
higher (for example 200%) if it is too slow. A big ship with few gyroscopes levels slowly. Please
report wobbles with your log.

## GROUND looks wrong or is missing

- It shows only near a planet or moon, while the game's own altimeter shows. In space it hides.
- When landed, GROUND shows a few metres, not 0: it measures from the block you fly from (usually
  the cockpit), not the bottom of the ship.
- Higher than 3 km above the ground the reading comes from the planet's terrain formula and can
  be tens of metres off. It switches to the exact measurement as you come down.
- If the boxes are in a strange place, or the log says `The game's altimeter isn't where
  expected ... ground altimeter not shown`, the game's HUD layout changed. Report it with a
  screenshot and your log.

## Safe landing does not slow me down

- Check the HUD box says **SAFE LANDING ON**. Tapping **I** when the feature is off shows
  **SAFE LANDING UNAVAILABLE (see log)** for a moment: the log has a
  `Feature "Safe landing": OFF` line saying why.
- It needs the ground reading, so it only works near planets and moons, while you pilot a ship.
  (If `Feature "Ground altimeter ...": OFF`, safe landing is off too.)
- It brakes with your up thrusters. A ship with weak ones brakes slowly: set **Safe landing
  braking** lower in Settings > Plugins.
- It only limits coming DOWN. Flying sideways, or climbing fast near the ground, is allowed.
- It is off by default; its choice is remembered between games.

## The compass is not showing

- It shows only near planets and moons, not at the very poles, not while the game's HUD is hidden
  and not while a game screen (inventory, control panel, Escape menu ...) is open.
- Check it is switched on in Settings > Plugins.
- Look for `Compass reading the heading` and `Compass placed at the top of the screen` in the log.
  `Compass: no place on screen to draw it yet` means the game's screen layer was not ready; it
  keeps trying.

## There is no Plugins tab in Settings

Look for `Plugins tab added to the Settings screen.` in the log, or a
`Feature "Plugin settings (Settings > Plugins tab)": OFF` line saying why. The keys and
`settings.txt` still work without it. If the game's on/off switch could not be found, the tab
uses plain tick boxes (the log says so).

## My key does not work

- Keys are ignored while you type in a text box.
- Hold the key for 3 seconds, then press the new key. Esc cancels. A key already used by the other
  feature is refused (the HUD says so).
- If you edited `settings.txt` and the key name is wrong, the log says it is not a key the game
  knows and the default is used. Delete the line, or the file, with the game closed.

## Start over

Close the game and delete `settings.txt` from the plugin's folder. It is created again, with the
defaults, the next time a setting changes.
