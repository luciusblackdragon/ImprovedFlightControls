# Changelog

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
