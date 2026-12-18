# Changelog

## 0.1.1

- **The auto-level key is now O** (was PageUp, which needs Fn on most laptops). O isn't used by
  the game's own controls. If you changed the key yourself, your choice is kept.
- The key now switches auto-level whatever you're doing (except typing in a text box).
- **Says why when it can't steer**: the HUD shows "AUTO-LEVEL ON - <reason>" (for example "not
  piloting (or target-based gyro mode)" or "no gravity here"), and the log notes each reason.
- Auto-level waits until the ship's own pitch and roll turn has died away, and levels a little
  more gently; strength now goes up to 2.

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
