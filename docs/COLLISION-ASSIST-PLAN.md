# Collision Assist: PLAN ONLY (not a feature)

> **This is a design note for an idea. It is NOT built.** Improved Flight Controls 0.5.8 has no
> collision detection, no warnings and no auto-brake, and nothing in this file describes
> something you can use. It is kept as a record of the research. Everything below is
> "planned" or "proposed".

**Status:** planned, not built. A client plugin for the SE2 Plugin Loader, researched against
game build 4.1.1.97.

## Goal

Reduce the chance of crashing your ship:

- **Warn early.** Warnings come with plenty of time to correct the manoeuvre, not once it's too late.
- **Brake automatically (optional).** As a last resort, fire emergency braking to prevent an
  impact that would destroy a large part of the ship.
- **Leave normal flying alone.** Never react to minor bumps, grazes, landings or docking.
- **Stay unobtrusive.** Minimal UI that doesn't break immersion.

## What the research established

| Need | How (game code, 4.1.1.97) | Where it runs |
|---|---|---|
| See what's ahead | `IPhysics.CastCollider(BufferReference<SweepQueryHit>, in ColliderCastArgs, CollisionPreset)`, which sweeps a shape (sphere or box) along a path and returns `Position`, `Normal`, `Fraction` and `Body`. The client's own third-person camera uses this in `ThirdPersonCameraComponent.CastColliderObstacles`, with `AllocateCollider<SphereColliderArgs>`. `CastRay` and `CastAABB` also exist. | **Client.** Confirmed that the client session has `IPhysics`. |
| Ground further away | `VoxelPlanetComponent.QuerySurfacePosition(Vector3 localPos, out Vector3 surfacePos, int lod, bool pinned)`, plus `Radius` | Probably client (VRage.Voxels); to verify |
| Ship state | Grid `Data`: `RigidBodyData.LinearVelocity`, `RigidBodyMassProperties.Mass`, `GravityEffectData.GravitySum`, `GetWorldTransform()` | Client (replicated) |
| Braking power | Grid `Data.Get<MaxThrustData>().Regular`, which gives max thrust per direction, already scaled for efficiency | Client (replicated) |
| Fire thrusters | `ControlData { Vector3 Movement; Vector3 Rotation; }` is `[SyncFromClients]`. It's written by `EntityMovementExtensions.UpdateControlData(in DEntityContext, in MovementInputs, Quaternion?, bool)`, which the cockpit's `CockpitInputHandlerComponent.UpdateControlData` calls. The server's `ThrustComponent.ComputeThrust` turns it into thrust, capped by max thrust. | Client writes, server applies |
| Dampeners | `CubeGridComponent.ToggleDampeners(Entity controlled)` is a network request, checked by the server as "controlled by you". Read the state with `GetDampenerState()`, which returns `Absolute`, `Off` or `Relative`. | Client request, server applies |
| How crashes do damage | `GridImpactDamageReceiverComponent`: impacts above a hardness threshold (`HealthToBreachImpulse` = 325) do damage in proportion to how far they push in (`PenetrationProportionToDamage` = 0.05 m gives full block health). Settings are in `GameData\...\GridImpactDamageSettingsConfiguration.def`. | Server |
| Built-in warnings | None. There's no collision, terrain or altitude warning and no autopilot; only `CockpitComponent.StallWarningEnabled`. A HUD notification API exists (`HudNotification.CreateTextNotification`), but its entry point wasn't found yet. | Client |

**Not proven yet:**
- Whether a **dedicated server** accepts `ControlData` that the plugin changes. If not, servers fall
  back to warnings only.
- The exact client-side physics range for terrain and asteroids.

## Design

### 1. Look ahead (client, about 10 Hz)

- Predict the path for the next few seconds from velocity and gravity, as a curve in 3 to 4 segments.
- Sweep a sphere roughly the size of the ship's bounding box along each segment, ignoring your own
  grid. Moving targets use relative velocity.
- Beyond physics range, check the planet surface height along the path.
- The result is **time to impact (TTI)**, the **closing speed** straight into the surface
  (`v · n`), and what was hit.

### 2. Time needed to stop

- Braking deceleration `a` = max thrust in the direction opposite to travel ÷ mass, minus
  gravity along the path.
- **Time to stop** = `v / a`; **stopping distance** = `v² / 2a`.
- The warnings are based on this, not on fixed seconds, so a heavy, under-powered ship is warned
  much earlier.

### 3. Severity filter (ignores bumps, grazes and landings)

React only when every one of these is true:

- **Speed:** the closing speed is above a landing speed. The default is about 5 m/s, to be
  calibrated.
- **Angle:** the impact isn't a glancing one. The angle to the surface is more than about 20°.
- **Damage:** the estimated impact severity is over the damage line. The estimate is roughly
  ½ · mass · closing speed², converted to an estimated share of the ship's blocks destroyed. It's
  calibrated by test crashes (see the phases below).
- **Not parked or docking:** the ship isn't parked, has no landing gear locked, and no connector
  is engaged or about to lock.

### 4. Stages

| Stage | Trigger | Effect |
|---|---|---|
| Caution | TTI < time to stop + 5 s | Small amber text near the crosshair, e.g. `TERRAIN · 9 s`, plus a soft tone |
| Warning | TTI < time to stop + 2 s | The same text in red, plus a sharper tone |
| Emergency (opt-in) | TTI ≤ time to stop × 1.1 | Auto-brake: dampeners on and full braking `Movement` until safe or stopped, then control returns |

### 5. Pilot always in charge

- Auto-brake is **off by default**.
- Strong pilot input cancels it.
- It never steers; it only brakes.
- If even full thrust can't stop the ship in time, it still brakes: impact energy grows with the
  square of speed, so halving speed means about a quarter of the energy.

### 6. Turning it on per ship

- No new block. A new block would need new game content, and ships using it would break for
  players without the plugin.
- Instead, add `[CAS]` to the cockpit's name, the same tag idea as Improved GPS Markers.
- Optional idea: require a working sensor or antenna block, for game balance.

## Phases

1. **Detector:** an on-screen debug readout (TTI, time to stop, closing speed, target) and a log.
   Fly around and check it's right. Calibrate the damage line with single-player test crashes,
   hooking `GridImpactDamageReceiverComponent.DamageBlock` to record damage against speed and mass.
2. **Warnings:** visual and sound.
3. **Auto-brake:** single-player first, then a dedicated-server test of the `ControlData` override.
4. **Tuning and settings:** thresholds, warning margins, mute, and auto-brake on or off.

## Structure (same as Improved GPS Markers)

- Its own loader folder, with `plugin.json` id `collision-assist`.
- Its own Harmony id (`se2.collisionassist`), Harmony 2.4.2 and no key bindings.
- The SE2Core safety layer, with features declared separately: Detector, Warnings and AutoBrake.
  An update that breaks auto-brake then leaves the warnings working.
- Privacy: no network access, and logs hold no personal data, as in Improved GPS Markers.
