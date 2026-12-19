# Troubleshooting

The log is `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_<date>.log`
(the newest one).

| Line | Meaning |
|---|---|
| `Feature "Ground altimeter (flight HUD)": ON (2 hooks)` | The ground altimeter is working. |
| `Feature "Auto-level": ON (1 hooks)`, `"Auto-level (target-based gyro)"`, `"Auto-level (character)"` | Auto-level can work in normal steering, target-based gyro mode, and as a character. |
| `Feature "Safe landing": ON (1 hooks)` | Safe landing can work in single player and when hosting. |
| `Feature "Safe landing (servers)": ON (2 hooks)` | Safe landing can work on servers too. |
| `Safe landing is braking through the cockpit's thrust input (first time this session).` | It braked from your PC (logged once). |
| `Feature "Compass (top of screen)": ON (1 hooks)` | The compass can work. |
| `Feature "Keys (auto-level, safe landing)": ON ...` | The keys work. |
| `Feature "Plugin settings (Settings > Plugins tab)": ON (1 hooks)` | The Plugins tab can be added. |
| `Plugins tab added to the Settings screen.` | The tab is there (first time the Settings screen opens). |
| `Keys ready (auto-level O, safe landing I).` | The keys are listening. |
| `Safe landing switched on.` / `off.` | Its key was tapped. |
| `Safe landing is limiting speed (first time this session).` | It held the ship back (logged once). |
| `Compass reading the heading (near a planet).` / `Compass placed at the top of the screen.` | The compass is working. |
| `Feature "...": OFF - ...` | A game update changed something that feature needs. The rest still works. |
| `Ground altimeter placed under the sea-level altimeter.` | The GROUND readout was added. |
| `Auto-level is on but not turning the ship: ...` | It's on, and the rest says why it isn't steering (see below). |
| `Auto-level switched on.` / `off.` | The key was tapped. |
| `Cockpit steering seen (normal steering)` / `(target-based gyro mode)` | Which steering mode the cockpit uses (each logged once). |
| `Character movement seen (...)` | Your character was seen, so jetpack levelling can work (logged once). |
| `Auto-level is levelling (first time this session).` | It has started levelling (logged once). |
| `AUTO-LEVEL key changed to ...` / `SAFE LANDING key changed to ...` | A new key was chosen. |

## Auto-level does nothing

- Check the log says `Auto-level switched on.` and `Auto-level is levelling (first time this session).`
- You need gravity: it does nothing in space.
- A ship with no working gyroscopes can't turn.

## Auto-level wobbles or is too slow

Set `autolevel_strength` in `settings.txt` (close the game first): lower (e.g. 0.5) if it
wobbles, higher (e.g. 2) if it's too slow. Please report wobbles with your log.

## Auto-level is on but does nothing

The HUD shows **AUTO-LEVEL ON - (reason)** and the log has the same reason:

| Reason | What to do |
|---|---|
| not flying a ship or jetpack | Sit in the cockpit, or switch the jetpack on. If you are, please send the log: the log line `Cockpit steering seen (...)` says which steering mode the game used. |
| no gravity here | There's no "level" in space. |
| nose straight up or down | Pitch back towards the horizon: with the nose vertical, "wings level" has no meaning. |

## GROUND looks wrong

- When landed, GROUND shows a few metres, not 0: it measures from the block you are flying from
  (usually the cockpit), not from the bottom of the ship.
- Higher than 3 km above the ground, the reading comes from the planet's terrain formula and can
  be a few tens of metres off. It switches to the exact measurement as you come down.

## The GROUND altimeter or the status is in a strange place

Its position is worked out from the game's own flight HUD layout. Please report it with a
screenshot and your log.

## Safe landing doesn't slow me down

- Check the HUD box says **SAFE LANDING ON**. If it says **SAFE LANDING UNAVAILABLE**, the log
  has a `Feature "Safe landing": OFF` line saying why.
- It needs the GROUND readout: it only works where that shows (near planets and moons, while
  piloting).
- On a server it needs the `Feature "Safe landing (servers)": ON` line, and thrusters that can
  push against your motion.
- A ship with weak thrusters brakes slowly, so it can take a while to get down to the limit.

## The compass isn't showing

- It shows only near planets and moons, not at the very poles, and not while the HUD is
  hidden. Check it's switched on in **Settings → Plugins**.

## There's no Plugins tab in Settings

- Look for `Plugins tab added to the Settings screen.` in the log, or a
  `Feature "Plugin settings (Settings > Plugins tab)": OFF` line saying why. The keys and settings.txt still
  work without it.
