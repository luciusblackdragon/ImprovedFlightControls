# Changelog

## 0.1.0

First version.

- **Ground altimeter** (moved here from Ship Stats 0.3.2): an amber ▼ GROUND readout under the
  game's altimeter, showing your height above the terrain, and a SEA LEVEL label on the game's
  own altimeter. Within 3 km of the ground it now measures the real terrain straight below
  with a ray, so it reads correctly when landed on hills and slopes (in Ship Stats it used the
  planet's terrain formula, which could be ~100 m off there).
- **Auto-level**: tap PageUp to keep a piloted ship level in gravity (pitch and roll), leaving
  yaw to you. Your own pitch and roll always take over, and it waits half a second after you
  let go. A green AUTO-LEVEL ON shows on the flight HUD.
- **Rebindable key**: hold the auto-level key for 3 seconds, then press the new key; or set
  `autolevel_key` in `settings.txt`.
