# Privacy and security

## What it reads

| What | Why |
|---|---|
| Your height above the ground beneath you | For the ground altimeter. |
| The orientation, gravity and turn rate of the ship you're piloting | For auto-level. |
| The keyboard (only whether the auto-level key, or a new one while you're changing it, is pressed) | For the auto-level key. |

It reads these from the game's memory on your PC. Nothing is stored apart from the files below.

## What it changes

Only while auto-level is on and you're piloting a ship: it adds a levelling turn to the same
"how fast to turn" value your cockpit sends, exactly as if you were steering a little yourself.
Nothing else in the game is changed. Game files, saves and content are never touched.

## What it writes

| File | What's in it |
|---|---|
| `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt` | The auto-level key and strength. Small, checked when read: odd values are ignored. |
| `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_*.log` | Which features are on, and errors. No ship, player or place names; your Windows user name is replaced by `%USERPROFILE%`. The last 10 are kept. |

## What it never does

- No internet or network access of its own. Nothing is uploaded or shared.
- No personal data, telemetry or analytics.

The released DLL contains no paths from the PC it was built on.
