# How it works

This page explains the inside of Improved Flight Controls (version 0.5.8). Plain English first;
the game's technical names are in `code font`. You do not need any of this to use the plugin.

## The life cycle

1. **The game starts the plugin.** The plugin loader creates `ImprovedFlightControlsPlugin`. Its
   constructor does almost nothing: it only starts a timer. (The game starts itself twice, and
   the first copy has no engine yet, so nothing may be set up at this point.)
2. **Waiting for the engine.** Once a second the timer asks "is the game's engine running?"
   (`VRageCore.HasValue`). Only the real game process says yes.
3. **Set-up, once.** The plugin opens its log, deletes old logs (the newest 10 are kept), and
   asks `Feature.InstallAll` to switch on each feature (see below). It logs one
   `ON` or `OFF - reason` line per feature. Then `Hooks.Init` registers the settings page and
   starts safe landing's settings copy.
4. **A tick every second.** Each second the timer queues a small job on the **game's own
   (engine) thread**. That job refreshes the session list, then calls `Keys.Tick` (hooks the
   keyboard when the game's input is ready) and `AutoLevel.Tick` (keeps the status box honest).
   The job is wrapped in a try/catch so an error can never escape into the game.
5. **Everything else is hooks.** The rest of the work happens inside small pieces of code the
   plugin adds to the game's own methods, using the Harmony library. See "Features" below.
6. **Unloading.** `Dispose` stops the timer, unhooks the keyboard and closes the log.

### Features: switched on one at a time

The plugin is split into **features**. Before a feature is switched on, the plugin checks that
every game method, field and type it needs still exists. If a game update changed something,
only that feature stays off, the log says exactly what is missing, and the game and the other
features carry on. Only when all checks pass are the hooks added, and each hook is wrapped by a
guard: an error from the plugin's own hook code is caught and logged instead of reaching the
game. A hook that runs before the game's code and fails switches its feature off at once; other
hooks switch their feature off after 5 errors.

Only one of the plugin's hooks can stop a piece of the game's own code from running: cockpit
zoom's hook on the game's input actions, which holds back the two plain mouse-wheel actions
(third-person camera distance and toolbar step) while you hold the zoom key in a cockpit.
Every other hook is a "before" or "after" hook that returns nothing.

| Feature (as named in the log) | Needs | Hooks added |
|---|---|---|
| Ground altimeter (flight HUD) | | 2 |
| Auto-level | | 1 |
| Auto-level (target-based gyro) | Auto-level | 1 |
| Auto-level (character) | Auto-level | 1 |
| Auto-level in station gravity | | 2 |
| Safe landing | Ground altimeter | 5 |
| Compass (top of screen) | | 1 |
| Cockpit zoom | | 3 |
| Keys (auto-level, safe landing, zoom) | | 0 (it listens to the keyboard instead) |
| Plugin settings (Settings > Plugins tab) | | 1 |

## The files

| File | What it does |
|---|---|
| `ImprovedFlightControlsPlugin.cs` | The front door: waits for the engine, sets everything up, runs the one-second tick. |
| `Game/Hooks.cs` | The list of features and what each depends on. |
| `Game/GroundAltimeter.cs` | Measures the height above the ground; adds the SEA LEVEL label and the GROUND, auto-level and safe landing boxes to the flight HUD. |
| `Game/AutoLevel.cs` | Keeps the ship (or your jetpacking character) wings-level. |
| `Game/StationGravity.cs` | Works out what a station's gravity generators pull with at a spot, for auto-level. |
| `Game/SafeLanding.cs` | Safe landing: a safe descent speed for every height. |
| `Game/Compass.cs` | The compass strip. |
| `Game/CockpitZoom.cs` | Cockpit zoom: the mouse wheel and the camera's field of view. |
| `Game/SpeedUnits.cs` | Writes speeds in your speedometer's unit with the game's own converter. |
| `Game/Keys.cs` | The three keys: tap to switch, hold to change. |
| `Game/PluginSettingsTab.cs` | The **Plugins** tab in the Settings screen, built from the game's own controls. |
| `Game/FlightSettingsPage.cs` | This plugin's section of that tab. |
| `FlightStatus.cs` | The status text the HUD shows (AUTO-LEVEL ON, SAFE LANDING ON, key messages). |
| `Settings.cs` | Reads and writes `settings.txt`. |
| `SE2Core/` | A small shared safety library: the log, the feature checks and guards, and game-version notes. |

Threads in short: the **engine thread** runs the one-second tick and most game hooks; the
**UI (screen) thread** builds and updates everything on screen; the **timer thread** only runs
the one-second pump. Numbers passed between them are single values or small read-only
snapshots, and the settings use a lock.

## The ground altimeter

*File: `Game/GroundAltimeter.cs`. Hooks: `FlightHUDViewModel.Update` (after), `HUDAltimeter.OnApplyTemplate` (after).*

The game's altimeter measures from a fixed "sea level" sphere around the planet. At most ten
times a second (when the game updates the flight HUD's figures), the plugin measures your height
above the ground:

- **Within 3 km of the ground** it casts a ray (an invisible line) 3 km straight down towards the
  planet's centre and takes the nearest point where it touches terrain (voxels). Anything that is
  not terrain (your ship, other ships, characters) is skipped. The ray only reads the physics
  world; it changes nothing.
- **Higher up, or if the ray finds nothing**, it asks the planet's terrain formula
  (`QuerySurfacePosition`) for the surface point beneath you. That is accurate enough from high
  up but can be tens of metres off on hills. Below the formula's surface (a cave) it counts as 0.
- **In space** (further than the game's own `MaxAltimeterRadius`) there is no reading and the
  boxes hide.

The reading is stored as one number, and also handed to safe landing together with your position,
which way is down (towards the planet's centre) and your speed.

When the game builds its altimeter control (`OnApplyTemplate`), the plugin waits a moment (adding
to the layout in the middle of laying out is not safe) and then adds a layer next to it with four
boxes: the **SEA LEVEL** label above, and **GROUND**, auto-level and safe landing boxes below,
each in its own fixed spot. The layer asks the HUD for no room, so the game's own readouts never
move. A timer on the screen thread (10 times a second, only while the boxes are on screen) fills
the boxes in. Safe landing's box is blue when on and grey when off.

## Auto-level

*File: `Game/AutoLevel.cs`. Hooks: `CockpitInputHandlerComponent.UpdateRotationData`,
`CockpitInputHandlerComponent.ComputeReticlePositioning`,
`CharacterMovementControlComponent.ComposeRecoilControlInput` (all after).*

Auto-level only takes out **roll**: it keeps the cockpit's (or your character's) "up" tipped
neither left nor right. Pitch and yaw are never touched.

"Level" is worked out the same way everywhere: take the direction straight up (away from
gravity) and tip it forward or back until it is at right angles to the nose. That is where "up"
would be with the wings level and the nose where it is now. The roll error is the angle from the
current "up" to that, measured around the nose. With the nose within about 15 degrees of straight
up or down there is no meaningful "level", so it waits.

It acts only while auto-level is on, you are not rolling yourself (it waits 80 ms after you let
go of roll, to bridge a frame with no input), and gravity is at least 0.5 m/s squared. Whether it
is on is **not** saved: it starts off every game.

### Which gravity

*File: `Game/StationGravity.cs`. Hooks: `GravityGeneratorComponent.CreateEffectAreaTrigger`,
`GravityGeneratorComponent.OnStoppedWorking` (both after).*

First the game's own reading for the ship or character (`GravityEffectData`). That holds a
planet's or moon's gravity. It does **not** hold a station's: in the game's content files,
gravity generator blocks produce a kind of gravity that only a walking character is affected
by, so a ship or a jetpacking character beside a station reads zero.

So when the game's reading is below 0.5 m/s squared, the plugin adds what the generator blocks
would pull with at the cockpit (or the character). The two hooks tell it when a generator
starts and stops working, and it keeps a list of the working ones. For each one in your world
it checks that the spot is inside the generator's range, using the same shape the game uses (a
ball for a spherical generator, otherwise a box, both of the generator's set range and lined up
with the block), then asks the game's own `GetGravityAtPoint` for the pull there. The pulls
are added up, and "down" is the direction of the total.

This only reads. It does not make the generators pull on your ship, and it changes nothing
about how anything moves. If this feature is off, auto-level works on planets as before. The
first time it finds any working generator it writes one line to the log with how many it sees.

### Normal ship steering

Every game tick the cockpit works out how fast you want the ship to turn (from your mouse and
keys) and stores it for the ship's gyroscopes as a target turn rate (`AngularControlData`).
Straight after, auto-level:

1. keeps its pitch and yaw parts;
2. drops its roll part (the game's own steering keeps rolling for a moment after you let go; that
   is what the rubber band cuts short);
3. puts in a roll about the nose of: roll error x 2 x the strength setting, at most 1 rad/s
   (about 57 degrees a second).

### Target-based gyro mode

The cockpit keeps a target direction for the ship (`TargetControlData`) and the gyroscopes steer
to it. Straight after the cockpit updates the target, auto-level swings it towards wings-level,
keeping where the nose points, by a share each tick (about 6 x strength per second).

### Character with jetpack

The game sends your character's movement keys as "inputs" (how hard each is pressed). After the
game has sent them (`ComposeRecoilControlInput`), when you fly with the jetpack, in gravity, and
are not rolling, auto-level sets the roll input itself: a full roll key press at about 19 degrees
off level (x strength), less and less as you come upright, nothing when level. Everything else is
passed on unchanged. When you roll yourself, land or switch it off, the game gets exactly your
own input back. It does nothing on the tick when a weapon's recoil was added.

### Why the HUD says what it says

Once a second `AutoLevel.Tick` sets the green box: **AUTO-LEVEL ON**, or
**AUTO-LEVEL ON - (reason)** when it has not turned the ship for a second. The reasons are
"not flying a ship or jetpack", "no gravity here" and "nose straight up or down". Each reason is
also written to the log when it changes.

## Safe landing

*File: `Game/SafeLanding.cs`. Hooks: `CockpitInputHandlerComponent.UpdateRotationData`,
`ComputeReticlePositioning` and `UpdateControlData` (after); `Scene.Tick` and
`CockpitInputHandlerComponent.Deactivate` (before).*

Every height above the ground has a safe descent speed: the touchdown speed (7 mph, about 3 m/s,
by default) at the ground, and above it the fastest descent that can still be slowed to the
touchdown speed by the time you are down, braking at the set rate (2 m/s squared by default):
`v = sqrt(touchdown^2 + 2 x braking x height)`. That gives about 14 mph at 10 m, 31 mph at 50 m
and 45 mph at 100 m. The altimeter measures from the cockpit, so the last 3 m count as "on the
ground". The touchdown speed is kept in miles per hour; the sums are in metres per second.

How it works, step by step:

1. About ten times a second the ground altimeter hands over a reading: height, position, which
   way is down, and speed. It is one small read-only snapshot, shared safely between threads.
2. The three "after" hooks only note which ship you are flying and what the cockpit just wrote for
   your keys. They change nothing (a change made inside the game's per-tick work would not be
   passed on to the server).
3. Just **before your PC's world ticks** (`Scene.Tick`, your PC's scene only, the same point where
   your own key presses take effect) safe landing looks at the cockpit's "movement" value: which
   thrust keys you press, in the ship's own frame (`ControlData.Movement`). That is the value the
   game uses for thrust and sends to the server.
4. It works out how fast you come down: **only the vertical (downward) part of your speed**,
   never your forward or sideways speed. Braking always pushes straight up. The speed is lightly
   smoothed (about a fifth of a second), because on a server it jumps a little between readings.
   The safe speed is read for where you will be 0.6 seconds from now.
5. Two jobs follow:
   - **Going down.** While you hold "down", only part of that key gets through: all of it when far
     under the safe speed, less and less as you near it, none at it. It is cut back at once and
     let back gently. It uses your own key's direction, so it adds no sideways push.
   - **Braking.** Over the safe speed it thrusts against your motion in proportion to how far over
     you are, plus a slowly learned "hold" part, until the ship stays at the safe speed. Level
     ships brake along one axis only, because any thrust on an axis switches the game's inertia
     dampeners off for that axis.
6. The adjusted value is written back into the ship's `ControlData` (movement only; rotation is
   left as it was). The moment it is not needed, or you leave the seat (`Deactivate`), or the
   cockpit stops reporting for 0.3 seconds, your own value is put back.

It works only on the ship you are flying, on your PC. Because it goes through the same value
your keys set, it behaves the same in single player, when hosting and on a server. As far as the
plugin's code shows, nothing is stored in the ship or your save: the value is a live control
input. (This is the code's design; the game's save format was not inspected.)

While you are low and coming down it writes about three diagnostic lines a second to the log
(heights, speeds and key values only). It stops after 3000 lines per game session so the log
cannot grow without limit.

**Why not a toolbar slot?** The game saves each toolbar slot into your world, and a slot for a
setting the game does not have could stop the world loading for anyone without the plugin. So
safe landing uses a key and the Settings > Plugins tab.

## The compass

*File: `Game/Compass.cs`. Hook: `GPSMarkerRenderSessionComponent.DrawHUDMarkers` (after).*

Every frame the HUD shows, just after the game draws its GPS markers, the plugin reads where the
camera points. In the planet's own frame (north pole is "up") it works out north and east along
the ground below you; the heading is the angle of your view between them. It stores two numbers
(heading, time). Looking straight up or down keeps the last heading; at a pole it shows nothing.

The strip of marks and letters is drawn once (on the screen thread, in the game's overlay layer)
and then simply slid sideways about 60 times a second. With no fresh reading for a quarter of a
second (HUD hidden, paused) it hides. It also hides while the game's list of screens that show the
mouse pointer is not empty (inventory, control panel, Escape menu ...) and when the game's HUD
switch is off. It is created the first time it is needed and tried again every two seconds if
the screen layer is not ready.

## The keys

*File: `Game/Keys.cs`. No hook: it subscribes to the game's `InputDeviceManager.OnBeforeProcessInput`
event, once the game's input is ready, and unsubscribes in `Dispose`.*

Each input frame it checks whether the three keys are down. A **tap** (released before 3 seconds)
switches the feature on or off; the switch is done on the game's thread, and skipped while a text
box has the keyboard. **Held for 3 seconds**, or after clicking the key's button on the Settings >
Plugins tab, the HUD asks for a new key: the next key newly pressed becomes the key (keys already
held are ignored, Esc cancels, and a key used by another feature is refused). It is saved
straight away. The zoom key is the exception: while it is held, the mouse wheel zooms, and once
the wheel has been used, letting go is not a tap and holding on does not ask for a new key.

## Cockpit zoom

*File: `Game/CockpitZoom.cs`. Hooks: `CockpitInputHandlerComponent.UpdateRotationData` and
`ComputeReticlePositioning` (after), `InputContext.Dispatch` (before).*

The game's camera has its own way of setting a temporary field of view, which the game uses
for aiming down a gun's sights: `CameraComponent.SetCustomFOV`, and `ResetCustomFOV` to go back.
The zoom uses exactly those, on the camera the cockpit's own steering code already holds. That
steering code runs every tick while you pilot (one of the two hooked methods, depending on the
gyro mode), so the hook after it both notes that you are seated and sets the zoom. First and
third person use the same camera, so the zoom works in both.

The field of view is worked out the way a telescope magnifies: `2 x atan(tan(normal / 2) / zoom)`,
where "normal" is your own field-of-view setting, so the zoom follows that setting. It is set
again every tick while zoomed, which is cheap and wins the zoom back if anything else resets the
camera.

The wheel is read on the same input frames as the keys, only while the zoom key is held and
you are seated. While that is true, a hook before `InputContext.Dispatch` (the one place every
game input action passes through) holds back the game's two plain-wheel actions, by their
content IDs: `ThirdPersonZoomChange` (`7256c48a-ae15-42eb-80b4-3489e8a953ad`) and
`SelectAdjacentTile` (`d7e89256-139e-4394-ba9f-094829416245`). Everything else goes through.

The one-second tick puts the camera back (`ResetCustomFOV`) and the zoom to normal once you have
not been seated for one and a half seconds, or if the feature has been switched off after an error. The zoom is never saved.

## Plugin settings

*File: `Game/PluginSettingsTab.cs`, `Game/FlightSettingsPage.cs`. Hook: `OptionsScreen` constructor (after).*

Each time the game makes its Settings screen, right after it has built its own tabs, the plugin
adds a **Plugins** tab to the same tab strip. The page is built the way the game's own tabs are:
the game's description wrapper, text styles, on/off switch, slider and wide buttons, with the
spacing taken from the game's resources. Pointing at a row shows its explanation in the game's
description area. Changes are saved as you make them (sliders a moment after you stop moving).
If a game update renames the game's switch, plain tick boxes are used instead.

The tab is shared: plugins by the same author each add a section to one list that .NET keeps in
memory while the game runs (`AppDomain` data, never written anywhere). Whichever plugin gets
there first adds the tab; the others only add their section.

## Settings and what is written

`%APPDATA%\SpaceEngineers2\ImprovedFlightControls\settings.txt` is read once, the first time a
setting is needed (files over 4 KB are ignored; every value is range-checked; anything odd is
skipped). It is rewritten in full on every change, through a temporary file that is then swapped
in. You can edit it with the game closed:

| Line | Default | Meaning |
|---|---|---|
| `autolevel_key=Keyboard::OemOpenBrackets` | [ | Auto-level's key (the game's key names). |
| `autolevel_strength=1.0` | 1.0 | How firmly it levels, 0.2 (gentle) to 2 (firm). |
| `safelanding=off` | off | Safe landing on or off. |
| `safelanding_key=Keyboard::I` | I | Safe landing's key. |
| `safelanding_touchdown_mph=7` | 7 | Descent speed at the ground, in miles per hour, 2 to 34. |
| `safelanding_braking=2` | 2 | Rate (m/s squared, 1 to 8) it assumes it can slow down at. |
| `compass=on` | on | The line compass. |

The log (`ImprovedFlightControls_<date>_<time>_<id>.log`) is written by `SE2Core/Log.cs`: lines
are queued by any thread and written once a second by the pump. Folder paths are replaced by
`%APPDATA%`, `%LOCALAPPDATA%` or `%USERPROFILE%` before they are written.

## When the game updates

Every part of the game the plugin relies on is checked at start-up, and the log has a "Reference
check" line and one ON/OFF line per feature. If an update renames or removes something, only the
feature that needs it switches off, the log says why, and the game carries on normally.
