# Privacy and security

This page was checked against every source file of version 0.5.8, including the shared `SE2Core`
folder. It says what the plugin reads, writes and changes, and what it never does.

## A note first

A plugin is code that runs inside the game with the same access to your PC as any program you
start. Nothing on this page replaces trust: only run plugins from sources you trust, and read the
source if you are unsure. This plugin's source is small and in this repository.

## What it reads

| What | Where from | Why |
|---|---|---|
| Your height above the ground, your position and speed | The game's physics and the ship you are flying | Ground altimeter and safe landing |
| The ship's orientation, gravity and turn rate (and your character's, on a jetpack) | The game | Auto-level |
| Which way the camera points and where you are on the planet | The game | Compass |
| Whether the plugin's two keys are pressed (or, while you change a key, which key you press) | The game's input system | Keys |
| Your speed unit (m/s, km/h, mph) | The game's speedometer converter | Showing speeds in your unit |
| `settings.txt` | Its own folder | Settings |
| The plugin's own `.dll` file (read-only) | Where the plugin is installed | A start-up check that the game still has every part the plugin uses |

All of this is read from the game's memory on your PC. It does not read your name, Steam id,
chat, other players, server addresses, or anything about your PC (no user name, machine name or
hardware). It does not read the clipboard or other programs.

## What it changes

- **Auto-level (only while on):** adds a levelling turn to the "how fast to turn" value your
  cockpit sends (or the jetpack roll input), as if you were steering a little yourself.
- **Safe landing (only while on, and only when you would come down too fast):** turns down your
  "down" thrust key and presses "up", in the same movement value your keys set. Your own value is
  put back as soon as it is not needed.
- **Cockpit zoom (only while zoomed in a cockpit):** narrows your camera's field of view with
  the game's own temporary-zoom setting, and puts it back when you zoom out or leave the seat.
  While you hold the zoom key in a cockpit, the mouse wheel's two game actions (third-person
  camera distance, toolbar step) are held back. Nothing is saved.
- It adds a **Plugins** tab to the Settings screen and its own readouts and compass to the screen.

Nothing else in the game is changed. It does not edit game files or your saves, and as far as
the code shows nothing it changes is stored in a ship or a save (these are live control values).

## What it writes

Only to `%APPDATA%\SpaceEngineers2\ImprovedFlightControls\`:

| File | What is in it |
|---|---|
| `settings.txt` | The settings and keys (see [How it works](HOW-IT-WORKS.md#settings-and-what-is-written)). About 200 bytes. Saved through a temporary file (`settings.txt.tmp`) that is swapped in. |
| `ImprovedFlightControls_<date>_<time>_<id>.log` | Which features are on or off, errors, and short notes such as "Safe landing switched on". While safe landing is easing a descent it also logs heights, speeds and key values (about 3 lines a second, at most 3000 lines per game session). |

The `<id>` in the log name is the game's process number. The newest 10 logs are kept; older ones
are deleted. The log holds no ship, player, server or place names. Any folder path that would
contain your Windows user name is replaced by `%APPDATA%`, `%LOCALAPPDATA%` or `%USERPROFILE%`
before a line is written, so a log can be shared. The settings file holds no personal data.

## When it reads a file

It reads `settings.txt`, and at start-up its own `.dll` (to check the game's parts, read-only, nothing is sent or stored). A file over 4 KB is ignored. Every value is checked (a number in
range, or a key name of letters and digits starting with `Keyboard::` or `Mouse::`); a bad line
is skipped. A file that cannot be read gives the default settings and a line in the log. The file
name is fixed, so no name from outside can lead it to another file.

## What it sends to a game server

Nothing of its own. It has no network code. The only link to a server is the game's own: the
control values it adjusts (thrust keys, turn rate, jetpack roll) are sent by the game exactly as
if you had pressed the keys, with values in the normal range. The plugin does not send anything
else, and a server does not need the plugin.

## What it never does

I searched all the source (including `SE2Core`) for network, process, file, registry, clipboard,
user and machine information, reflection by name from files, and code loading. Result:

- **No internet or network access.** No HTTP, sockets, listeners or downloads. Nothing is uploaded.
- **No personal data, telemetry or analytics.** No user name, Steam id, player names, chat or
  server addresses are read or stored.
- **No starting other programs, and no clipboard.**
- **No loading of code or data from files.** The settings file is only numbers, on/off words and
  key names. No reflection runs from file contents.
- **No changes to game files or saves.**

The Release build contains no paths from the PC that built it (no user name or folders).

## Things worth knowing (not problems)

- The game's own hooks: the plugin patches game methods with Harmony. All of its hooks only run
  before or after the game's code and cannot skip it. Errors in the plugin's hooks are caught and
  logged; a feature that keeps failing switches itself off.
- The shared **Plugins** tab: plugins from the same author share a list in the game's memory
  (never written to disk) so they can add sections to one tab. Any code in the game process can
  read that list, as it can read anything else in the process; that is how plugins work.
- Timers that draw the compass and the HUD boxes run on the game's screen thread and are not
  stopped when the plugin unloads, because the game only unloads plugins when it exits.
