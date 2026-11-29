# Hullbreach.Game reference

Status: current

Per-type reference for `Assets/Scripts/Hullbreach.Game`, linked from the code by
`// frob:doc docs/reference/hullbreach-game.md#<anchor>`. One heading per
public type; each heading carries the `describes:` lines for that
type and its public members. Architecture-level context lives in
[architecture.md](../architecture.md).

### AuthoredBlock

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::AuthoredBlock -->

One block of the Inspector-authored ship, before it goes into the grid. A
plain serializable struct rather than a ScriptableObject or prefab-per-ship,
because Phase A only needs "a ship exists to fly", not a builder UI (that
is Hullbreach.Builder's job later).

### BuilderController

<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.Session -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.HoverValid -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.HoverVerdictText -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.HoverIndicator -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.TryPlaceAt -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.TryRemoveAt -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.VerdictAt -->
<!-- describes: Assets/Scripts/Hullbreach.Game/BuilderController.cs::BuilderController.PreviewHoverAt -->

The MonoBehaviour adapter for `BuilderSession` (S30-S33). Lifecycle,
mouse-to-grid conversion and Gizmo drawing ONLY: every rule about what is a
legal click lives in `BuilderSession`/`PlacementRules`, which have no
UnityEngine dependency and are exercised in edit-mode tests. NOT compiled by
`tools/plaincs/run_tests.sh` (it depends on UnityEngine), so keep this file
thin and let the harness catch regressions in the logic it calls into.

`Awake` builds over the SAME grid a `ShipController` is simulating, when one
is wired up (otherwise the builder and the flying ship would silently
diverge onto two different grids), falling back to a private grid so this
component still works standalone. `OnDisable` hides the hover preview and
cancels a pending placement: without it the red/green cell outline stayed
on screen through the whole of Fly mode (Update stops running, so nothing
ever cleared it) and a pending Orienting state came back the next time
Build opened. `TryPlaceAt`/`TryRemoveAt` are public because mouse position
cannot be synthesised in a play-mode test, and a builder only reachable
through the mouse cannot be proven to work; `PreviewHoverAt` exists for the
same reason, pinning the hover preview to a key since a test cannot move
the OS cursor. `UpdateHoverIndicator` builds a runtime-only quad over the
hovered cell so the preview is visible in a running build, not just the
Scene view (`OnDrawGizmos` never renders in Play mode's Game view).
`OnDrawGizmos` colours from the same cached `_hoverValid` verdict, never
re-running PlacementRules. Hover and mouse clicks are skipped while
`EventSystem.current.IsPointerOverGameObject()` is true, so clicks on HUD
panels never edit the grid beneath them.

### CameraFollow

<!-- describes: Assets/Scripts/Hullbreach.Game/CameraFollow.cs::CameraFollow -->
<!-- describes: Assets/Scripts/Hullbreach.Game/CameraFollow.cs::CameraFollow.SetTarget -->

Smoothly follows a target transform on the XY plane, keeping the camera's
own Z (its distance from the 2D scene). Orthographic size is left to the
Inspector/scene value rather than hardcoded here, so designers can still
tune framing without touching code.

### DemoState

<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoState -->

Which of the two demo scene states is active: `Build` or `Fly`.

### DemoMode

<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.State -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.InputSource -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.PlayerShip -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.PlayerRenderer -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.PlayerStructure -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.Builder -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.OrbitStartPosition -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.StartsInOrbit -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.Warning -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.MaxStressRatio -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.CriticalBlockCount -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.CriticalBlockName -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.ActivePowerups -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.CriticalRatio -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.StrainRatio -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.CriticalLoadFactorFloor -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.SetState -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.ToggleState -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.ResetPlayer -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoMode.cs::DemoMode.OrbitStartVelocity -->

Top-level demo scene conductor: toggles between Build (ship frozen exactly
where it is, `BuilderController` editing the live grid) and Fly (simulation
on, WASD + arrows + Space + O + R). The status panel and hull warning
banner are uGUI views (`StatusPanelView`, `HullWarningBanner`) driven by the
read-only state exposed here (see [ui-port.md](../design/ui-port.md#2-decisions)
D8).

**Build-mode pause semantics ("Tab teleports me").** Build mode PAUSES the
ship rather than resetting it: switching modes must never move the ship.
Only R repositions anything. The pause is implemented on two independent
tracks that must both stop: `ShipController.SimulationEnabled` (the plain-C#
`ShipBody` integration) and `Rigidbody2D.simulated` (the Unity physics
body). Early versions only cleared input, which let `ShipBody` keep
integrating gravity every tick while `Rigidbody2D.simulated` was false; the
transform stayed put (`MovePosition` was a no-op) while `ShipBody` quietly
drifted underneath it, and the first Fly-mode `FixedUpdate` then snapped the
transform onto that drifted position - the ship visibly "teleported" the
instant Tab was pressed. `SimulationEnabled` closes that gap by also
stopping `ShipBody.Step` itself, so nothing drifts while paused and
resuming is exactly where the player left off.

### GravityWorld

<!-- describes: Assets/Scripts/Hullbreach.Game/GravityWorld.cs::GravityWorld -->
<!-- describes: Assets/Scripts/Hullbreach.Game/GravityWorld.cs::GravityWorld.Field -->

Scene-level gravity setup: builds a single `GravityField` from the
Inspector-authored `PlanetSpec` list on Awake and exposes it as a static
singleton so `ShipController` and `Projectile` can pick it up without a
scene-graph reference. Also spawns one visible disc per planet, since the
field itself is invisible plain data.

"Singleton-ish": `Field` is null until some `GravityWorld`'s Awake has run,
and `DemoMode`/`ShipController` read it lazily (null-safe) rather than
requiring load order: there is exactly one `GravityWorld` in any scene that
uses gravity, same convention as the rest of the demo.

`GravityWorld` also ticks its field in `FixedUpdate`, so temporary wells
(`GravityField.AddTemporary`, e.g. projectile and gun wells) expire in the
client; the server ticks its own field. `OnDestroy` clears the static
`Field` only if it is still the field this instance published, so destroying
a stale or duplicate `GravityWorld` cannot blank the live one.

### PlanetSpec

<!-- describes: Assets/Scripts/Hullbreach.Game/GravityWorld.cs::PlanetSpec -->

One planet/moon authored in the Inspector: its `GravityBody` plus the color
used for its runtime-generated disc, so the scene needs no baked sprites to
show planets.

### IDemoInput

<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput.ThrustAxis -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput.Steer -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput.FirePressed -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput.TogglePressed -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput.ResetPressed -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::IDemoInput.OverlayPressed -->

Every player intent the demo scene reads, behind one interface so a
play-mode test can script it. `UnityEngine.Input` cannot be driven from a
test (there is no way to synthesise a key press the legacy Input Manager
will report), so the only way to prove the demo is playable is to make
"where input comes from" a seam instead of a hardcoded call. Level-triggered
axes are read every frame; the `*Pressed` members are EDGE-triggered and
must report true for exactly one Update, the same contract
`Input.GetKeyDown` has, because `ShipController` latches them.

### LegacyDemoInput

<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.Instance -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.ThrustAxis -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.Steer -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.FirePressed -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.TogglePressed -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.ResetPressed -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::LegacyDemoInput.OverlayPressed -->

The shipping implementation: the legacy Input Manager bindings the demo has
always used (W/S or Up/Down, A/D or Left/Right, Space, Tab, R, O).
Stateless, so one shared instance serves every component.

### ScriptedDemoInput

<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput.Thrust -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput.SteerAxis -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput.PressFire -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput.PressToggle -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput.PressReset -->
<!-- describes: Assets/Scripts/Hullbreach.Game/DemoInput.cs::ScriptedDemoInput.PressOverlay -->

A scripted `IDemoInput` whose every member is a settable field, for
play-mode tests. The edge-triggered members auto-clear after one read so a
test can write `input.FirePressed = true` and get exactly the one-frame
pulse a real key press produces, rather than a key that is held down
forever.

### OrbitStarter

<!-- describes: Assets/Scripts/Hullbreach.Game/OrbitStarter.cs::OrbitStarter -->

Puts a non-player ship onto a circular orbit around one of `GravityWorld`'s
bodies at its authored position, on the first frame. Without this a scene
ship simply starts at rest inside a gravity field and falls into the planet
within seconds, which is why the demo scene's target ship was parked far
from the action: the only place it could survive was somewhere nothing else
was happening. The orbit velocity is derived from the transform, so moving
the ship in the Inspector can never leave a stale velocity behind.

### Powerup

<!-- describes: Assets/Scripts/Hullbreach.Game/Powerup.cs::Powerup -->
<!-- describes: Assets/Scripts/Hullbreach.Game/Powerup.cs::Powerup.Preset -->
<!-- describes: Assets/Scripts/Hullbreach.Game/Powerup.cs::Powerup.Configure -->

A floating pickup: a spinning tinted disc with a trigger collider. Always
created by `PowerupSpawner.Spawn`, which calls `Configure` immediately
after `AddComponent`: never place one in a scene directly, since it has
nothing to show/apply until configured.

**Contact resolution.** On contact with a ship (`OnTriggerEnter2D`) it looks
up the ship's `ShipCollider`/`ShipController` and calls
`ShipBody.ApplyPowerup(Preset.variant, Preset.baseTypeId, contactPoint,
Preset.seconds)`, which transforms the ship's nearest block of
`Preset.baseTypeId` into `Preset.variant` for `Preset.seconds`. If
`ApplyPowerup` reports the transform was applied, the powerup notifies its
parent `PowerupSpawner` (so a replacement spawns after a delay) and
destroys itself; if no eligible block was found, the pickup is left in
place for another attempt.
A ship has one trigger collider per block, so several can fire in one step
before `Destroy` takes effect; the first successful pickup marks the powerup
collected and later triggers are ignored, so it applies and respawns once.

### PowerupSpawner

<!-- describes: Assets/Scripts/Hullbreach.Game/PowerupSpawner.cs::PowerupSpawner -->
<!-- describes: Assets/Scripts/Hullbreach.Game/PowerupSpawner.cs::PowerupSpawner.NotifyCollected -->

Spawns every authored `PowerupPreset` as a `Powerup` GameObject on Start,
and respawns one at the same place after `respawnSeconds` once it is
collected: this lets the demo scene keep a fixed lineup of pickups visible
near the player's orbit start without hand-placing prefabs.

### PowerupPreset

<!-- describes: Assets/Scripts/Hullbreach.Game/PowerupSpawner.cs::PowerupPreset -->

One powerup pickup authored in the Inspector: where it floats, which
variant it applies to which block type, how long the transform lasts, and
its color/label; the disc itself is generated at runtime
(`ShipRenderer.MakeSprite`), same convention as `GravityWorld`'s planets.

### Projectile

<!-- describes: Assets/Scripts/Hullbreach.Game/Projectile.cs::Projectile -->
<!-- describes: Assets/Scripts/Hullbreach.Game/Projectile.cs::Projectile.Configure -->

A single spawned cannon round: a small yellow circle with a `Rigidbody2D`
carrying it in a straight line, that applies the firing ship's own
recoil-free hit (impulse + damage) to whatever `ShipCollider` it touches,
then destroys itself. Spawned only by `ProjectileSpawner`: never construct
one directly, since `Configure` must run before the first `FixedUpdate`.
A ship has one trigger collider per block, so a round overlapping several
blocks gets several `OnTriggerEnter2D` calls before `Destroy` takes effect;
the first valid hit marks the round spent and later ones are ignored, so
impulse, damage and any gravity well are delivered once.

### ProjectileSpawner

<!-- describes: Assets/Scripts/Hullbreach.Game/ProjectileSpawner.cs::ProjectileSpawner -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ProjectileSpawner.cs::ProjectileSpawner.SpawnFromSink -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ProjectileSpawner.cs::ProjectileSpawner.Refresh -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ProjectileSpawner.cs::ProjectileSpawner.Register -->

Subscribes to every `ShipController`'s `ShotFired` in the scene and turns
each `ShotRequest` into a real `Projectile` GameObject. The Inspector fields
are written into every ship's `ShipBody.Projectile` at Start, so one
spawner tunes every ship's cannon uniformly for the demo. `FindOwner`
attributes a shot to whichever ship's position is nearest the shot's world
origin: simpler and robust enough for the demo's two ships, since ships are
never coincident.

Ships are wired through `Register` (idempotent: applies the Inspector spec to
`ShipBody.Projectile` and subscribes to `ShotFired`); `Start` and `Refresh`
register every `ShipController` in the scene, and `WorldSink.Refresh` calls
`Refresh`, so a ship spawned after Start is wired too. `SpawnFromSink` is
safe before Start. `WorldSink.SpawnProjectile` logs one error when no spawner
is assigned instead of silently dropping shots.

### ShipCollider

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipCollider.cs::ShipCollider -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipCollider.cs::ShipCollider.ColliderToKey -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipCollider.cs::ShipCollider.MarkDirty -->

Maintains one `BoxCollider2D` per block on the ship's grid, sized to one
cell and offset to that cell's center, so `Projectile` can hit-test against
real per-block geometry instead of one big hull box. Rebuilt whenever
`MarkDirty` is called (`BuilderController` after an edit, `ShipStructure`
after a detach).

### ShipContactsRunner

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipContactsRunner.cs::ShipContactsRunner -->

Runs `ShipContacts.Resolve` over every pair of ships in the scene once per
FixedUpdate. Ordered AFTER `ShipController` (-100) and `ShipStructure` (-50)
so it acts on the positions this tick's integration produced, and its
corrections land before the next tick rather than a frame late. Ship
rigidbodies are kinematic (`ShipBody` is the only integrator), so nothing
else in the scene is resolving these overlaps: `ShipContacts.Resolve` is
the entire contact-resolution path for ship-vs-ship collision in this demo.

### ShipController

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.Ship -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.InputEnabled -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.SimulationEnabled -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.InputSource -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.ShotFired -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.ApplyImpulse -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.ApplyDamage -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.ReplaceBlocks -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.RequestFire -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.ResetToOrigin -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipController.cs::ShipController.ResetTo -->

The MonoBehaviour adapter. Lifecycle and Inspector wiring ONLY: every line
of actual simulation belongs in `ShipBody`, which has no UnityEngine
dependency and is therefore testable in edit mode, Burst-compilable, and
runnable on the headless server.

This replaces PlayerSingle. Two things it fixes:

1. Forces move from Update to FixedUpdate. Update runs once per RENDERED
   frame with a variable delta; the 2D physics step runs on a fixed timer.
   Applying force from Update makes acceleration depend on framerate.
2. Input is LATCHED. `Input.GetButtonDown` is true for exactly one rendered
   frame, so polling it from FixedUpdate misses presses outright. Edge
   -triggered input is read in Update, stored, and consumed in
   FixedUpdate.

See [DemoMode](#demomode) for the "Tab teleports me" bug that
`SimulationEnabled` fixes.

`Awake` takes ownership of mass (`body.useAutoMass = false`):
`useAutoMass` recomputes from collider geometry on every change, which is
slower and gives no control over the value the netcode has to agree on.
`WorldSink.Instance` is read here rather than assigned eagerly because
`WorldSink`'s own Awake (`[DefaultExecutionOrder(-150)]`, earlier than this
class's -100) must run first; a scene with no `WorldSink` falls back to
`ShipBody`'s `NullWorldSink` field initializer.

`FixedUpdate` only pushes mass properties (`body.mass`, `centerOfMass`,
`inertia`) when `body.bodyType == Dynamic`: ship bodies are kinematic
(`ShipBody` integrates them, and `ShipContacts` resolves ship-ship overlap)
precisely so Box2D never solves for them, so writing mass at a kinematic
body would be writing numbers nothing reads. `ShipBody` is authoritative for
ship motion - it is the plain C# sim the headless server (S47) will run too
- so the `Rigidbody2D` follows it via `MovePosition`/`MoveRotation` (not
`transform.position`) to stay compatible with interpolation and other
colliders' contact resolution, while velocity is set directly so
ricochets/collisions read a physically consistent rigidbody.

`ReplaceBlocks` exists so a play-mode test can fly a SHAPE the demo scene
does not author: the structural calibration has two ends to prove (a small
ship must never break itself, a long unsupported arm must break) and only
one of them can be the scene's default ship. The core is preserved:
`BlockGrid` refuses to remove it and refuses a second one, so `newBlocks`
must put its own core where the existing one already is. A layout with no
core at that cell is rejected whole (error logged, grid untouched, returns
false). Otherwise `ReplaceBlocks` returns true only if every block was
applied; each rejected block (out of the -128..127 range, occupied cell,
second core) is logged as a warning. The inspector `blocks` array in
`Awake` is validated the same way, so a bad authored block is reported
instead of vanishing.

`RequestFire` lets a caller (`DemoMode`) bind fire to a key not guaranteed
to be wired to the "Fire1" virtual axis in the Input Manager, e.g. Space.

`ResetToOrigin`/`ResetTo` are used by `DemoMode`'s R key so a mangled or
drifted ship can be brought back for another pass, onto dead rest or a
preset orbital pass respectively.

### ShipRenderer

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.Overlay -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.ExtraRatioSource -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.Solver -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.FlashRatioThreshold -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.ColorblindPalette -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.MarkDirty -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.MakeSprite -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.ForwardFlameColor -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::ShipRenderer.RetroFlameColor -->

Builds and maintains one child GameObject per block on a ship's
`BlockGrid`, using a runtime-generated 1x1 white sprite tinted per type,
plus small nose/flame children for directional blocks. No prefabs, no asset
dependencies: every visual here is code-generated so the demo scene needs
nothing baked in the Editor.

Rebuild is driven by `MarkDirty`, called by whatever mutates the grid
(`BuilderController`, `ShipStructure` after a detach); this class does not
poll `BlockGrid.TopologyDirty` itself since that flag is owned by
`ShipBody`'s own Step/RebuildDerivedViews lifecycle and gets cleared before
a renderer polling on its own schedule could see it.

Forward thrusters read RED (the main drive is the loud, hot one, and it
must be unmistakable from the retro plumes); retro thrusters read GREEN,
the opposite channel, so which way the ship is pushing is readable at a
glance without looking at the HUD. A retro thruster pushes the ship
backward by exhausting FORWARD out two SIDE nozzles, so both plumes point
+y but sit outboard at the block's own +x/-x edges: straight above the
block is where the hull it is bolted to lives, so a plume centered there
would be drawn underneath solid hull and never seen.

### OverlayMode

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipRenderer.cs::OverlayMode -->

Which per-block overlay `ShipRenderer` tints with, cycled by `DemoMode`'s O
key: `None`, `Stress`, `LoadBearing`, `Damage`, `Buckling`.

#### Stress-to-color mapping (S37)

The mapping lives in one place, `ShipRenderer`, so every scene that shows
a ship (Build and combat share the same component) uses the same colors.

- `Stress`: ratio = max(`BlockStress.DuctileRatio`, `BlockStress.BrittleRatio`,
  `ExtraRatioSource(key)`), clamped to 0..1. 0 is green, 0.5 is yellow, 1
  (at or past the failure threshold) is red, linear in between.
  With `ColorblindPalette` set the ramp is blue, yellow, vermillion
  (`Hullbreach.Hud.StressPalette`, Okabe-Ito) instead.
- Critical flash: any block whose ratio is at or above
  `FlashRatioThreshold` (default 0.8, `DemoMode.CriticalRatio` overrides)
  pulses toward alarm red on top of the active overlay.
- `Buckling`: `ExtraRatioSource` ratio, blue (no risk) to red (>= 1).
- `Damage`: white (intact) to black (`DamageFraction` 1).
- `LoadBearing`: magenta for articulation points, a darkened type color
  otherwise.

Known limits: the palette is green-yellow-red only, with no red-green
colorblind alternative yet (S37-2 is open). In Build mode `ShipStructure`
returns early without solving, so the Stress overlay there shows the last
solve rather than a live one.

### ShipStructure

<!-- describes: Assets/Scripts/Hullbreach.Game/ShipStructure.cs::ShipStructure -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipStructure.cs::ShipStructure.DefaultLoadScale -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipStructure.cs::ShipStructure.DefaultMaterialStiffnessScale -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipStructure.cs::ShipStructure.Authoritative -->
<!-- describes: Assets/Scripts/Hullbreach.Game/ShipStructure.cs::ShipStructure.Solver -->

Runs the plain-C# `StructuralSolver` over a ship's grid every FixedUpdate,
using the forces `ShipBody` recorded this Step, and applies damage/detach
when a block's ratios cross `DamageModel`'s thresholds. Ordered AFTER
`ShipController` (-100) so `ship.AppliedForcesThisStep` for this tick is
already populated, and BEFORE `ShipRenderer` (default 0) so the Stress
overlay reads this tick's solve, not the previous one.

While `ShipController.SimulationEnabled` is false (Build mode) the ship is
frozen and `FixedUpdate` returns early without solving, so the stale
`AppliedForcesThisStep` cannot keep damaging or detaching blocks; the
buckling-hold and failing timers are cleared and restart on resume.

**Calibration.** `DefaultLoadScale` (0.06) is the gameplay-force to
material-unit conversion (`StructuralSolver.LoadScale`); the default is
measured, not guessed: at 1.0 the stock demo ship peaked at 1.08 of yield
under its own full thrust and shed both thrusters within 0.2s of the player
pressing W, which is the "play mode instantly breaks" report. 0.06 puts
that same peak near 0.34, inside the 0.3-to-0.5 band the demo is tuned to,
and gravity alone near 0.02.

`DefaultMaterialStiffnessScale` (40) is the E-over-yield ratio missing from
`BlockType`'s normalized material table (`StructuralSolver.MaterialStiffnessScale`).
Without it the demo ship read as buckling at a small fraction of its own
thrust and `ShipStructure` dutifully detached the "buckled" blocks. 200
would be a plausible E/yield for a stiff-but-not-steel structural material,
but 40 is the knob that SEPARATES the two ends of the calibration: it moves
buckling without touching stress at all, so the stock blob keeps a critical
load factor in the tens while a slender 1-wide arm still folds. Measured at
1.0 the stock ship read a load factor of 0.13 under its own thrust and
`ShipStructure` detached the blocks that "buckled": a rubber ship folding
up, not a metal one.

`Authoritative` gates whether this instance may act on
`Solver.BuckledBlocks` by detaching blocks: the FE solve is not
bit-identical across machines, so a client independently detaching from
`BuckledBlocks` can desync from the server (see
`StructuralSolver.BuckledBlocks`). Non-authoritative instances (clients)
still tint `BucklingRatio` via `ShipRenderer` but skip the break; they act
only on explicit block-died events broadcast by the server (see
`NetMessages.cs`).

`bucklingHoldSeconds` (Inspector-only, 0.4s default) is the delay between a
block entering `Solver.BuckledBlocks` and it actually detaching. Buckling
is published by an eigen-solve that only runs every `BucklingEveryNTicks`
and only once its subspace iteration has converged, so the first tick that
reports a sub-unity load factor is ALSO the first tick the player could
have been told anything. Detaching on that tick means the HUD warning and
the failure arrive in the same frame, which reads as "it just exploded". A
real column does not collapse instantaneously either: it deflects, then
goes. This hold is that deflection, and it is what makes the warning
actionable rather than a post-mortem.

### WorldSink

<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink -->
<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink.Instance -->
<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink.Ships -->
<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink.Refresh -->
<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink.SpawnProjectile -->
<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink.AddTemporaryGravity -->
<!-- describes: Assets/Scripts/Hullbreach.Game/WorldSink.cs::WorldSink.TryNearestEnemy -->

The game-side `IWorldSink`: routes block-behaviour requests (spawn a
projectile, drop a temporary gravity well, find the nearest enemy) onto the
actual scene: `ProjectileSpawner`, `GravityWorld.Field`, and every
`ShipController` found in the scene. One instance per scene, exposed as a
static `Instance` (same convention as `GravityWorld.Field`) so
`ShipController.Awake` can wire it up without a scene-graph reference.
