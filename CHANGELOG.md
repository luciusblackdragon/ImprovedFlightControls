# Changelog

## 0.7.2

- Auto-level's default key is now **[** instead of **O**. If you already changed the key, your
  choice is kept.

## 0.7.1

- Cockpit zoom: the default zoom key now works on UK keyboards too. Either \\ key counts
  (the one next to Enter, or the one next to left Shift).

## 0.7.0

- **New: cockpit zoom.** In a cockpit, hold **\\** and turn the mouse wheel to magnify the
  view: 1.5x, 2x, 3x, 4x, 6x or 8x, in first or third person. Let go and the zoom stays; tap
  **\\** to go back to normal. While the key is held, the wheel only zooms (the third-person
  camera distance and the toolbar are left alone). It switches off by itself shortly after you
  leave the seat. The key can be changed like the others, in Settings > Plugins or by holding it for
  3 seconds.

## 0.6.1

- **Auto-level now works at stations.** Coming in to a station with gravity, auto-level used to
  say "no gravity here" and do nothing. The game's gravity generator blocks only pull on a
  walking character, not on ships or jetpack flight, so the ship really did read zero. Auto-level
  now works out which way the station's gravity points where you are and levels you to that.
  A planet's gravity still comes first; nothing about how your ship flies or falls is changed.

## 0.6.0

- **Safe landing now limits your vertical (downward) speed only.** Before, in a steep descent
  it limited your whole speed, forward motion included. Forward and sideways speed is now
  never limited, and the braking always pushes straight up.
- The on-screen box now reads **SAFE LANDING - MAX DESCENT ...**, and the settings say
  "vertical", so it is clear which speed is meant.

## 0.5.9

- Hardening from a full security review (nothing you will see in play): settings are now
  saved to a spare file and swapped in, so a crash mid-save cannot damage them; an error in
  the once-a-second check can no longer reach the game; the safe-landing diagnostic lines
  in the log are capped.
- Documentation rewritten and checked line by line against the code.

## 0.5.8

- **Fixed: safe landing could go on believing "down" was still held after you let go**, if you
  released the key at a moment when it was sending almost no thrust. It would then keep a
  little down thrust on - even sitting on the ground, using power. It now takes your keys
  straight from the cockpit each time they change, so it can't mistake its own value for yours.

## 0.5.7

- **Fixed: a little sideways drift near the ground while safe landing was braking.** Its
  braking thrust had small sideways parts (a few percent) whenever the ship wasn't exactly
  level, and any thrust on an axis switches the game's inertia dampeners off for that axis.
  On a roughly level ship it now brakes with the up thrusters only, so the dampeners keep
  holding the ship still sideways.

## 0.5.6

- **Fixed: holding "down" from a hover made the ship drift sideways** when it wasn't perfectly
  level. Safe landing was removing the part of your key that points straight at the ground,
  which on a slightly tilted ship left a small sideways push behind. It now just turns your
  own key down, in the direction you pressed it.

## 0.5.5

- **Safe landing now holds back your "down" key as you near the safe speed**, instead of
  letting the ship race up to it and then trying to brake. On a ship with strong down
  thrusters the old way overshot badly (0.5.4 made that worse by reacting slowly) and the
  ship hit the ground hard.
- **Less sideways drift on a straight descent.** Going down now follows your own key exactly,
  and at low speed braking pushes straight up instead of against a jittery direction of travel.
- Braking reacts faster again (0.5.4 was too slow).

## 0.5.4

- **Safe landing is now calm instead of twitchy.** On a server the ship's speed, as your PC sees
  it, jumps about from reading to reading, and the plugin was reacting to every jump - full
  thrust, none, full again - which made the ship slow down and surge. It now smooths the speed
  over about half a second, changes thrust only gradually, and while you hold "down" it feeds
  the down thrust in itself (never more than you asked for) rather than handing your key back
  and forth.

## 0.5.3

- **Safe landing is smoother on ships with strong thrusters.** Such a ship gained speed faster
  than the plugin's readings arrived, shot past the safe speed, got braked hard, and did it
  again. Now the down key is eased off over a much wider range of speed, the speed is predicted
  a quarter of a second ahead, and the braking is softer.

## 0.5.2

- **Safe landing holds a steady descent** instead of slowing down, speeding up and slowing
  down again. It used to thrust fully while you were over the safe speed and let go completely
  the moment you were under it; with dampeners off (or a heavy ship) the ship then dropped
  again. It now works out the steady thrust that keeps this ship at the safe speed.

## 0.5.1

- **Safe landing limits the speed your speedometer shows when you're coming down steeply.** A
  tilted ship holding "down" slides down at an angle, and only the straight-down part was being
  limited - so the speedometer read 20-25 mph at touchdown while the straight-down part was
  about 7-12 mph. Now the whole speed counts, and braking pushes against the way you're
  actually moving. Flying nearly level near the ground still isn't limited.
- Braking responds more firmly when you're over the safe speed.
- The ship's velocity now comes from how far it actually moved (the reading on your PC could
  stick at about 12 mph near the ground on a server).
- The HUD box now says **SAFE LANDING - MAX 31 mph**.

## 0.5.0

- **Safe landing now brings you down to a gentle touchdown.** The safe descent speed keeps
  shrinking all the way to the ground - about 45 mph at 100 m, 31 mph at 50 m, 14 mph at 10 m
  and 7 mph (3 m/s) as you touch down - instead of levelling off at 15 m/s (34 mph) below
  100 m, which was still a hard landing.
- **Speeds are in your speedometer's unit everywhere**: on the HUD and on the Settings → Plugins
  tab. The touchdown speed is kept in miles per hour and converted to whatever the game's
  speedometer is set to (m/s, km/h or mph).
- Settings: **Touchdown speed** replaces "landing speed" and "height". Braking now starts at 2.
  (`safelanding_speed` and `safelanding_height` in settings.txt are no longer used.)

## 0.4.3

- **The HUD shows the safe descent speed in your speedometer's unit** (m/s, km/h or mph, from
  the game's own settings). 15 m/s is 54 km/h or 34 mph, so on a mph speedometer the old
  "15 m/s" message never matched the number beside it.
- **A tilted ship no longer drifts sideways while safe landing holds it.** The whole "down" key
  is now eased off, not just its straight-down part, so total speed comes down with it.
- The once-a-second log lines are only written while you're actually coming down.

## 0.4.2

- **Safe landing reads your descent speed the way the game's speedometer does**, and uses the
  fastest of three readings (the ship's physics, the speedometer's, and the altimeter's), so a
  reading that lags behind can't let you come down too fast. On a server it was reading about
  11 m/s while the speedometer showed 45, so it barely acted.
- While you're under 400 m with safe landing on, the log gets one line a second with the
  heights and speeds it's working from, to help track down problems. It contains only
  heights, speeds and key values.

## 0.4.1

- **Safe landing now actually reaches the server.** It changed your thrust keys from inside the
  game's own per-tick work, where the change is seen on your PC but never sent to the server -
  so on a server the ship kept coming down at full speed. It now makes the change just before
  your PC's world ticks, the same point where your own key presses take effect.
- The log line when it first eases your descent now includes the height, the safe speed and
  the key values, to help track down problems.

## 0.4.0

- **Safe landing is now a descent profile.** Every height above the ground has a safe descent
  speed: 15 m/s below 100 m, and higher up a bit faster, so you can always slow to 15 m/s by
  100 m (about 29 m/s at 200 m, 40 m/s at 300 m). Close to that speed your down thrust is
  eased off; over it, it thrusts up. So holding "down" from 200 m no longer builds up speed you
  can't stop in time. It replaces the fixed "below 100 m" limit and the look-ahead switch.
- **Only your downward speed is limited**, so flying sideways or climbing near the ground isn't
  slowed any more.
- **Works the same everywhere**, through your cockpit's thrust keys, in single player and on
  servers. The old single-player method (handing the game a speed limit) is gone.
- New setting **Safe landing braking** (1-8 m/s², 3 to start with): how quickly it lets you come
  down from higher up.
- Leaving the seat (or switching ship) while safe landing is easing your descent hands the
  ship your own keys back, so it isn't left thrusting.
- The safe landing height can now be set to any whole metre (it was shown in 1 m steps but
  saved in 10 m steps).
- The HUD box says **SAFE LANDING - MAX DESCENT 29 m/s** (the safe speed where you are) while
  it's working.

## 0.3.5

- **The HUD no longer shifts sideways when safe landing starts limiting.** The plugin's boxes
  under the altimeter took room in the game's HUD layout, so the longer
  **SAFE LANDING - LIMITING** text widened it and pushed the game's readouts (and the battery
  box) along. They now sit on a layer of their own that takes no room.

## 0.3.4

- **The LIMITING box stays up the whole time safe landing is braking** on a server. It used to
  flash once and disappear while the braking carried on, which looked like it wasn't working.

## 0.3.3

- **Safe landing look-ahead** (Settings → Plugins, off to start with): coming down fast, safe
  landing also starts braking above the set height, early enough to be at the top speed by
  the time you reach it. Below the set height it always limits, whether this is on or off.
- The log now says once per session when safe landing hands the game its speed limit on your
  PC, to help track down problems.

## 0.3.2

- **Safe landing starts at the height above the ground**, exactly as the plugin's ground
  altimeter shows it. It used to "look ahead" and start braking hundreds of metres higher on
  a fast descent, which felt like it was going by sea level.
- **Settings now live in the game's own Settings screen**, on a new **Plugins** tab after
  Controls, built from the game's own switches, sliders and buttons so it looks like the other
  tabs. Point at a setting to see what it does. This replaces the Plugin settings button and
  its pop-up panel. Auto-level strength is now shown as a percentage (20-200%).

## 0.3.1

- **Plugin settings button works.** It was greyed out: the game's menu style shows a button
  without a "command" as disabled. These settings are all on your PC, so it works the same in
  single player and on any server.
- **Safe landing works on dedicated servers.** There, the server works out your thrust, so
  safe landing now also brakes from your PC: while you're low and too fast, it changes the
  thrust input your cockpit sends - letting go of any key that would make you faster and
  thrusting against your motion - and hands your keys straight back once you're under the
  limit.
- **The compass hides when a game screen is open** (control panel, inventory, Escape menu,
  toolbar setup... anything that shows the mouse pointer) and when the HUD is hidden.

## 0.3.0

- **Safe landing** (key **I**): while it's on, your ship can't go faster than 15 m/s under 100 m
  above the ground (both can be changed). It hands the game its own speed limit, so your
  thrusters brake smoothly, and starts braking early when you're coming down fast. A blue
  **SAFE LANDING ON** / grey **SAFE LANDING OFF** box on the flight HUD shows which, in its own
  spot so it doesn't overlap anything. (A toolbar slot isn't possible: the game saves toolbar
  slots into your world, and a made-up one could stop the world loading without the plugin.)
- **Line compass** across the top of the screen near planets: which way you're looking, with
  the exact heading. Same north as Planet Maps.
- **Plugin settings** button in the main menu and the Escape menu: every setting of this
  plugin, including **Change key** buttons for both keys. Other plugins by the same author can
  add their own sections to the same panel later.

## 0.2.0

- **Auto-level now levels roll only** (keeps the wings level). Pitch - where the nose points
  up or down - is left to you, as is yaw. With the nose nearly straight up or down it waits,
  as there's no "level" for the wings there.
- **Works for your character too**, when flying with the jetpack in gravity: it rolls you back
  upright the moment you let go of the roll keys.
- Only your roll keys make it let go; pitching and turning never interrupt it.

## 0.1.2

- **Rubber-band levelling**: the moment you let go of pitch or roll, auto-level pulls the ship
  straight back to level, instead of waiting for the game's own turn to fade out first.
- **Works in target-based gyro mode** too: it swings the aiming target back to the horizon,
  keeping your heading, and the gyroscopes follow.

## 0.1.1

- **The auto-level key is now O** (was PageUp, which needs Fn on most laptops). O isn't used by
  the game's own controls. If you changed the key yourself, your choice is kept.
- The key now switches auto-level whatever you're doing (except typing in a text box).
- **Says why when it can't steer**: the HUD shows "AUTO-LEVEL ON - <reason>" (for example "not
  piloting (or target-based gyro mode)" or "no gravity here"), and the log notes each reason.
- Auto-level levels a little more gently; strength now goes up to 2.

## 0.1.0

First version.

- **Ground altimeter** (moved here from Ship Stats 0.3.2): an amber ▼ GROUND readout under the
  game's altimeter, showing your height above the terrain, and a SEA LEVEL label on the game's
  own altimeter. Within 3 km of the ground it now measures the real terrain straight below
  with a ray, so it reads correctly when landed on hills and slopes (in Ship Stats it used the
  planet's terrain formula, which could be ~100 m off there).
- **Auto-level**: tap a key to keep a piloted ship level in gravity (pitch and roll), leaving
  yaw to you. Your own pitch and roll always take over, and it waits half a second after you
  let go. A green AUTO-LEVEL ON shows on the flight HUD.
- **Rebindable key**: hold the auto-level key for 3 seconds, then press the new key; or set
  `autolevel_key` in `settings.txt`.
