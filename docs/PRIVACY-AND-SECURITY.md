# Privacy and security

## What it reads

| What | Why |
|---|---|
| Your height above the ground beneath you | For the ground altimeter. |
| The orientation, gravity and turn rate of the ship you're piloting | For auto-level. |
| The position and speed of the ship you're flying | For safe landing (is it low and too fast?). |
| Which way the camera is pointing, and where you are on the planet | For the compass. |
| The keyboard (only whether the plugin's two keys, or a new one while you're changing a key, are pressed) | For the keys. |

It reads these from the game's memory on your PC. Nothing is stored apart from the files below.

## What it changes

- Only while auto-level is on: it adds a levelling turn to the same "how fast to turn" value
  your cockpit (or jetpack) sends, exactly as if you were steering a little yourself.
- Only while safe landing is on and your ship is low and too fast: it gives the game's thrust
  calculation a speed limit (and dampening, if yours is off) for that moment. Nothing is
  stored in the ship or the save.
- It adds a **Plugin settings** button to the game's menus and its own readouts to the screen.

Nothing else in the game is changed. Game files, saves and content are never touched. The
settings panel shared between plugins is a list in memory only; it's never written anywhere.

## What it writes

| File | What's in it |
|---|---|
| `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt` | The plugin's settings and keys (listed in [How it works](HOW-IT-WORKS.md#settings)). Small, checked when read: odd values are ignored. |
| `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\ImprovedFlightControls_*.log` | Which features are on, and errors. No ship, player or place names; your Windows user name is replaced by `%USERPROFILE%`. The last 10 are kept. |

## What it never does

- No internet or network access of its own. Nothing is uploaded or shared.
- No personal data, telemetry or analytics.

The released DLL contains no paths from the PC it was built on.
