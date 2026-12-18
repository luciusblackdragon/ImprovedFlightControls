# Troubleshooting

The log is `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_<date>.log`
(the newest one).

| Line | Meaning |
|---|---|
| `Feature "Ground altimeter (flight HUD)": ON (2 hooks)` | The ground altimeter is working. |
| `Feature "Auto-level": ON (1 hooks)` | Auto-level can steer. |
| `Feature "Auto-level key": ON ...` | The key works. |
| `Feature "...": OFF - ...` | A game update changed something that feature needs. The rest still works. |
| `Ground altimeter placed under the sea-level altimeter.` | The GROUND readout was added. |
| `Auto-level key ready (O).` | The key is listening. |
| `Cockpit steering seen (auto-level can work here).` | You sat in a cockpit using the game's normal steering (logged once). |
| `Auto-level is on but not turning the ship: ...` | It's on, and the rest says why it isn't steering (see below). |
| `Auto-level switched on.` / `off.` | The key was tapped. |
| `Auto-level is steering a ship.` | It has started levelling a ship (logged once). |
| `Auto-level key changed to ...` | A new key was chosen. |

## Auto-level does nothing

- Check the log says `Auto-level switched on.` and `Auto-level is steering a ship.`
- You need gravity: it does nothing in space.
- The cockpit's "target-based gyro" option must be off.
- A ship with no working gyroscopes can't turn.

## Auto-level wobbles or is too slow

Set `autolevel_strength` in `settings.txt` (close the game first): lower (e.g. 0.5) if it
wobbles, higher (e.g. 2) if it's too slow. Please report wobbles with your log.

## Auto-level is on but does nothing

The HUD shows **AUTO-LEVEL ON - &lt;reason&gt;** and the log has the same reason:

| Reason | What to do |
|---|---|
| not piloting (or target-based gyro mode) | Sit in the cockpit. If you are, switch off the cockpit's "target-based gyro" option: auto-level only works with normal steering. |
| you're steering (pitch ..., roll ...) | It waits for your own pitch and roll to stop. If it says this with your hands off the controls, please send the log: the numbers show what the game is still doing. |
| no gravity here | There's no "level" in space. |

## GROUND looks wrong

- When landed, GROUND shows a few metres, not 0: it measures from the block you are flying from
  (usually the cockpit), not from the bottom of the ship.
- Higher than 3 km above the ground, the reading comes from the planet's terrain formula and can
  be a few tens of metres off. It switches to the exact measurement as you come down.

## The GROUND altimeter or the status is in a strange place

Its position is worked out from the game's own flight HUD layout. Please report it with a
screenshot and your log.
