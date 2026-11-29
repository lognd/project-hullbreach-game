# Design: port the IMGUI HUD to Unity UI (uGUI)

Status: current

U0-U4 landed (Sprint 1); the IMGUI HUD is gone. This document
was the spec for that work; it is kept for the decisions (section 2)
and as the schedule of record for what follows.

Related: [architecture](../architecture.md) (the engine-free rule this
design extends), [demo scene layout](../demo-scene.md),
[testing](../testing.md), [roadmap](../roadmap.md),
[Jira export](#jira-stories-this-touches).

## 1. Why

Every on-screen element in the game today is immediate-mode GUI
(`OnGUI`) drawn from code:

| Element | Where | What it draws |
| --- | --- | --- |
| Builder palette panel | `Assets/Scripts/Hullbreach.Game/BuilderHud.cs` (`OnGUI`) | Palette entries with mass/cost, selection marker, total mass, block count, session state, hover verdict |
| Status panel | `Assets/Scripts/Hullbreach.Game/DemoMode.cs` (`DrawStatusPanel`) | Mode, control hints, mass/blocks, speed, thrust/reverse/steer bars, active powerups |
| Hull warning banner | `Assets/Scripts/Hullbreach.Game/DemoMode.cs` (`DrawHullWarning`) | OK/STRAIN/CRITICAL banner with pulsing red, worst block, advice |

IMGUI was the right call for a first playable (no scene setup, no
assets), but it has three costs that now matter:

1. **Nobody but a programmer can change it.** Layout, colors, fonts and
   sizes are literals in C#. Angie (UI art) and Steven (client screens)
   cannot open a prefab and move a panel.
2. **It does not scale to the Sprint 2-3 screens.** Title (S26),
   settings (S27), sign-in (S07-2), lobby (S28-2), queue (S29-2),
   results (S46-3) and radar (S45-2) all need buttons, focus, navigation
   and an `EventSystem`. Building those in IMGUI would be a second
   rewrite later.
3. **Layout is hand-computed.** `BuilderHud` subtracts
   `DemoMode.StatusPanelHeight` from `Screen.height` so the two panels do
   not overlap; anchors and layout groups do this for free.

## 2. Decisions

- **D1: uGUI (`com.unity.ugui` 2.0.0, already in `Packages/manifest.json`)**,
  not UI Toolkit. uGUI is what the Unity learning material our team uses
  teaches, it is editable in the Scene view with anchors, and its
  prefabs are how the rest of the scene is already authored. UI Toolkit
  stays an option for later menu screens; nothing here blocks it.
- **D2: TextMeshPro text** (`TMPro`, shipped inside ugui 2.0 in Unity 6).
  The TMP Essential Resources are imported once and committed under
  `Assets/TextMesh Pro/`. If the import cannot be done headlessly, fall
  back to `UnityEngine.UI.Text` with the built-in `LegacyRuntime.ttf`
  and record that as a deviation here.
- **D3: split each HUD into an engine-free model and a thin view,** the
  same split [architecture.md](../architecture.md#the-one-rule-engine-free-simulation-unity-only-adapters)
  mandates for simulation. A new assembly `Hullbreach.Hud` (no
  `UnityEngine` reference) holds pure functions and value types that
  turn simulation state into exactly what is shown: strings, 0..1 fill
  fractions, warning bands, palette rows. It is compiled by
  `tools/plaincs` and covered by edit-mode tests, so every piece of HUD
  logic is tested without a Unity license. Colors live in the model as
  plain RGBA structs (`HudColor`), not `UnityEngine.Color`.
- **D4: views are `MonoBehaviour`s with `[SerializeField]` references**
  to `TMP_Text`/`Image`/`RectTransform` children of a prefab. A view
  only copies model output into those references in `LateUpdate`; it
  contains no formatting or thresholds. Views never create UI objects at
  runtime (except for list rows cloned from a serialized row template).
- **D5: prefabs are the source of truth for layout.** One root
  `Assets/Prefabs/UI/HudCanvas.prefab` (Screen Space Overlay canvas,
  `CanvasScaler` scale-with-screen-size at 1920x1080, match 0.5) with
  nested prefabs `BuilderPanel`, `StatusPanel`, `HullWarningBanner` and
  the reusable widget `ChannelBar`. `DemoScene` holds one `HudCanvas`
  instance and one `EventSystem`.
- **D6: the prefabs are generated once by an Editor script, then owned
  by hand.** `Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs`
  (Editor-only asmdef) builds the prefabs and wires them into
  `DemoScene`, run headlessly with `-executeMethod`. This makes the first
  version reproducible and reviewable without hand-writing scene YAML.
  After that, teammates edit the prefabs in the Editor; the builder is
  kept only as a "reset to default layout" menu item
  (`Hullbreach > UI > Rebuild default HUD prefabs`), and it refuses to
  overwrite an existing prefab unless asked to.
- **D7: behavior parity first.** The port reproduces what the IMGUI HUD
  shows today (same text, same thresholds, same colors, same pulse) so
  the existing play-mode tests and screenshots stay meaningful. Visual
  redesign is Angie's follow-up (S26-3 art pass), not part of the port.
- **D8: `DemoMode` stops drawing.** `DemoMode.OnGUI`, `DrawStatusPanel`,
  `DrawHullWarning`, the bar helpers and `StatusPanelHeight` are
  deleted; `DemoMode` keeps computing `Warning`/`MaxStressRatio`/
  critical-block state (tests already read them) and exposes what the
  views need as read-only properties. `BuilderHud` keeps its class name
  and its enable/disable contract with `DemoMode.ApplyState`, so
  `docs/demo-scene.md` wiring stays recognisable.
- **D9: comments are plain, docs are linked.** Code comments in anything
  U1 or later touches are one or two `//` lines, WHY not WHAT, with no
  XML `<summary>` blocks. Every public type/member instead carries a
  `// frob:doc docs/<page>.md#<anchor>` line pointing at a docs/ heading,
  and that heading lists the symbols it documents with one
  `<!-- describes: Assets/Scripts/<Asm>/<File>.cs::<Type>[.<Member>] -->`
  line each (mirrors `../platform/docs/index.md`'s convention). frob will
  check these links once it is wired into this repo (see the schedule);
  until then they are just discoverable cross-references.

## 3. Module map

### `Hullbreach.Hud` (new, engine-free, `Assets/Scripts/Hullbreach.Hud/`)

#### Hullbreach.Hud module reference

<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.HudColor -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.ThrustRed -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.ReverseGreen -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.SteerWhite -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.TrackDark -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.WarningOkGreen -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.WarningStrainYellow -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.WarningCriticalRed -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/BuilderHudModel.cs::BuilderHudModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/BuilderHudModel.cs::BuilderHudModel.Build -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HudColor.cs::HudColor.CenterTickGrey -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StressPalette.cs::StressPalette -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StressPalette.cs::StressPalette.Sample -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/GameSettings.cs::GameSettings -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/GameSettingsStore.cs::GameSettingsStore -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::ChannelBarValue -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::ChannelBarValue.Label -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::ChannelBarValue.Fill -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::ChannelBarValue.Centered -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::ChannelBarValue.FillColor -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::ChannelBarValue.TrackColor -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::FlightTelemetryModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::FlightTelemetryModel.SpeedLine -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::FlightTelemetryModel.Thrust -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::FlightTelemetryModel.Reverse -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::FlightTelemetryModel.Steer -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/FlightTelemetryModel.cs::FlightTelemetryModel.Build -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::ActivePowerup -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::ActivePowerup.ActivePowerup -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.ModeLine -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.ControlLines -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.OverlayLine -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.MassBlocksLine -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.PowerupLines -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.VariantLabel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/StatusPanelModel.cs::StatusPanelModel.Build -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/CameraRigModel.cs::CameraRigModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/CameraRigModel.cs::CameraRigModel.LeadDistance -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/CameraRigModel.cs::CameraRigModel.ZoomSize -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/CameraRigModel.cs::CameraRigModel.StarOffset -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/BuildCooldownModel.cs::BuildCooldownModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/BuildCooldownModel.cs::BuildCooldownModel.Remaining -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/BuildCooldownModel.cs::BuildCooldownModel.Line -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/BuildCooldownModel.cs::BuildCooldownModel.Fill -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarning -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel.Headline -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel.Detail -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel.Hint -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel.Color -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel.ShowDetails -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/HullWarningModel.cs::HullWarningModel.Build -->

- `HudColor` -- readonly RGBA float struct; the palette constants used
  by the HUD today (thrust red, reverse green, steer white, track dark,
  OK green, STRAIN yellow, CRITICAL red, center-tick grey).
- `StressPalette` -- `Sample(ratio, colorblind)`: green-yellow-red stress
  ramp, or the Okabe-Ito blue-yellow-vermillion ramp when colorblind is on.
- `GameSettings` / `GameSettingsStore` -- engine-free player settings (master,
  music and effects volume, resolution, fullscreen, colorblind palette),
  clamped on set and saved as key=value lines; a missing or unreadable file
  gives defaults and failures are logged, never thrown. The settings screen
  UI binds to this model; `ShipRenderer` reads the colorblind flag at start.
- `BuilderHudModel` -- from a `BuilderSession`, the palette
  (`BlockPalette.All()`) and the hover verdict string: title line,
  palette rows (name, mass, cost, selected), total mass, block count,
  state, optional hover line. Format strings identical to today's. The
  title's key range is `min(9, BlockTypes.Count)`, matching
  `BuilderController`'s bindings; a null session throws
  `ArgumentNullException` (callers guard, as `BuilderHud` does).
- `FlightTelemetryModel` -- from ship telemetry (speed components,
  angular velocity, forward/reverse/steer throttle means): speed line,
  channel bar values (label text + clamped fill, steer as signed
  -1..1 with center-origin fill). `Build` copies its format strings and
  clamp order verbatim from the old `DrawStatusPanel`/`DrawChannelBar`/
  `DrawSteerBar` so the rendered text is unchanged.
  Non-finite inputs are sanitised: NaN throttle means clamp to 0 fill,
  +/-Infinity throttles clamp to the range ends, and non-finite velocity
  or angular speed reads as 0, so `Fill` is always finite.
- `StatusPanelModel` -- the exact text the old `DrawStatusPanel`/
  `DrawActivePowerups` drew, minus the control bars (`FlightTelemetryModel`
  already covers those): mode line, control-hint lines for Build/Fly,
  overlay line, mass/blocks line, and the active powerup lines, built
  from a list of plain `ActivePowerup` structs (type name, x, y, type
  id, variant, time left) so the model needs no `ShipBody`; `DemoMode`
  gathers them (`DemoMode.ActivePowerups`). `VariantLabel` moved here
  from `DemoMode`.
- `HullWarningModel` -- from (warning band, max ratio, critical block
  count, worst block name, unscaled time): headline, detail, hint,
  color including the CRITICAL pulse, and whether detail lines show.
  `HullWarning` enum moved here from `Hullbreach.Game.DemoMode`; the
  play-mode tests' `using Hullbreach.Hud;` picks it up.

All numeric text in these models is formatted with the invariant culture,
so the HUD reads `12.3` on every OS locale (covered by `HudCultureTests`).

### `Hullbreach.Game` views (`Assets/Scripts/Hullbreach.Game/Hud/`)

#### Hullbreach.Game Hud ChannelBar

<!-- describes: Assets/Scripts/Hullbreach.Game/Hud/ChannelBar.cs::ChannelBar -->
<!-- describes: Assets/Scripts/Hullbreach.Game/Hud/ChannelBar.cs::ChannelBar.Set -->

- `ChannelBar` -- `Image` fill driven by a 0..1 or centered -1..1 value
  plus label; reusable by any later meter (S45 radar warning, S27 volume).
  `Set(ChannelBarValue)` copies the label, clamped fill and colors and
  moves the fill `RectTransform`'s anchors (0..1, or center-origin when
  `Centered`); it does not use `Image.fillAmount`, which needs a sprite
  this project does not have. `Assets/Prefabs/UI/ChannelBar.prefab` is
  the standalone widget prefab U3 nests three copies of.
- `BuilderHud` -- rewritten as a view over `BuilderHudModel`; palette
  rows cloned from a row template.

<!-- describes: Assets/Scripts/Hullbreach.Game/Hud/StatusPanelView.cs::StatusPanelView -->
<!-- describes: Assets/Scripts/Hullbreach.Game/Hud/HullWarningBanner.cs::HullWarningBanner -->

- `StatusPanelView` -- view over `StatusPanelModel` and
  `FlightTelemetryModel`; owns three nested `ChannelBar` instances
  (thrust, reverse, steer) and a powerup row list cloned from a row
  template, grown once and destroyed back down when powerups expire.
- `HullWarningBanner` -- view over `HullWarningModel`; shown only in Fly.

#### StormHudView

Storm minimap and HUD (`Hullbreach.Game/Hud/StormHudView.cs`). One component builds its own uGUI at
runtime and draws from an `IStormHudSource` on the same object, so the demo and the online scene share it.

- Radar (top-right): planets, own ship (cyan), enemy (red; pinned to the rim when far), the current storm
  ring (white), the next ring (green) and the danger side tinted red. `M` toggles an enlarged map.
- Top-centre: `Shrink in 0:18` (or `Closing 0:07`, `NO SAFE ZONE`) and the stage line (`Storm: ring 2 holding`).
- Full-screen red tint: faint pulse in the warning band, stronger outside the ring.
- Edge arrow toward an off-screen enemy; cyan `SAFE ZONE` arrow along `StormState.PullDirection` when outside.
- Maths (engine-free, tested in `MinimapAndStormHudTests`): `MinimapView`, `MinimapRaster`, `StormHudModel`, `EdgeArrowModel`.
- Sources: `DemoStormHudSource` (local `StormZone` from the scene's gravity bodies, fixed seed, advanced by
  physics ticks while flying) and `HullbreachStormHudSource` (online: `ClientReplica.Storm`, `StormStart`,
  `LatestServerTick`; planets are the storm's candidate points since clients do not know body radii).
- Wiring: `HudPrefabBuilder.WireDemoScene` adds the `StormHud` object to DemoScene; `LobbySceneBuilder` adds it to MultiplayerGame.

### Editor (`Assets/Editor/Hullbreach.Editor/`, Editor-only asmdef)

#### HudPrefabBuilder (Editor)

<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.HudCanvasPrefabPath -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.BuilderPanelPrefabPath -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.DemoScenePath -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.RebuildDefaultHudPrefabsMenuItem -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.Build -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.BuildForce -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.Run -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.BuildHudCanvasPrefab -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.WireDemoScene -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.ChannelBarPrefabPath -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.BuildChannelBar -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.BuildChannelBarForce -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.BuildChannelBarPrefab -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.StatusPanelPrefabPath -->
<!-- describes: Assets/Editor/Hullbreach.Editor/HudPrefabBuilder.cs::HudPrefabBuilder.HullWarningBannerPrefabPath -->

- `HudPrefabBuilder` -- builds the prefabs and wires `DemoScene` (D6).
  U3 adds `AddStatusPanel` and `AddHullWarningBanner`, following
  `AddBuilderPanel`'s shape, called from `BuildHudCanvasPrefab`
  alongside it; `AddStatusPanel` instantiates `ChannelBar.prefab` three
  times (thrust, reverse, steer) as nested children. Neither view's
  `demoMode` field can be wired at build time (the prefab is built
  standalone, before `DemoScene`'s `Demo` object exists), so
  `WireDemoScene` wires it after instantiating `HudCanvas` into the
  scene, the same way it wires `BuilderHud.controller`.
  `Run`/`WireDemoScene` report every missed binding (missing `Demo`,
  `PlayerShip`, `BuilderController`, prefab or view) as an error and
  leave the scene unsaved; the batch entry points (`Build`, `BuildForce`)
  exit non-zero in `-batchmode`. The skip guard checks all five prefab
  paths, `Run` builds `ChannelBar.prefab` first, and the views log an
  error in `Awake` and idle when their serialized reference is unset.

**Adding a panel**: write one more `AddXxxPanel(GameObject
canvasRoot)` method following `AddBuilderPanel`'s shape (build the
hierarchy, wire any view component's serialized fields via
`SerializedObject`, save it as its own nested prefab, return the panel
root), then call it from `BuildHudCanvasPrefab` alongside the existing
`AddBuilderPanel` call. If the view needs a `DemoMode` reference, wire
it in `WireDemoScene` instead (see `AddStatusPanel`/`AddHullWarningBanner`).

### Settings screen

<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.SettingsScreenModel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.Resolutions -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.Settings -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.Message -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.IsError -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.Changed -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.PercentLabel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.ResolutionLabel -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.ResolutionIndex -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.SetMaster -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.SetMusic -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.SetEffects -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.SetFullscreen -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.SetColorblind -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.StepResolution -->
<!-- describes: Assets/Scripts/Hullbreach.Hud/SettingsScreenModel.cs::SettingsScreenModel.Apply -->
<!-- describes: Assets/Scripts/Hullbreach.NetCode.Entities/HullbreachSettingsView.cs::HullbreachSettingsView -->

`SettingsScreenModel` is the engine-free logic behind the settings screen: it
edits a `GameSettings` (master, music and effects volume, fullscreen,
colorblind palette, resolution stepped through `Resolutions`) and `Apply`
saves it through `GameSettingsStore`. `Message` and `IsError` carry the save
result, and `Changed` tells the view to redraw. `HullbreachSettingsView` is
the uGUI binding, built by `LobbySceneBuilder` as `SettingsCanvas` in the
blueprint style (cyan sliders, orange only for the primary Apply button).

## 4. Work units and owners

Owners follow the Jira areas in the team section of the export
(`jira-export.md`): Steven owns ship builder and client screens, Angie
owns in-game UI art and overlays, Chase owns flight physics, Derrick owns
game CI and releases, Logan owns process and course deliverables. Each
unit lands on its owner's branch, merges to `main`, and `main` is merged
back into every open branch.

| Unit | Owner (branch) | Scope | Depends on |
| --- | --- | --- | --- |
| U0 | Logan (`lognd/ui-port-design`) | This document, schedule, docs index links | - |
| U1 | Steven (`stevendangkhoi/hud-foundation`) | `Hullbreach.Hud` assembly + plaincs wiring, `HudColor`, `BuilderHudModel` + tests, TMP resources, `HudPrefabBuilder`, `HudCanvas` + `BuilderPanel` prefabs, `EventSystem` in `DemoScene`, `BuilderHud` view | U0 |
| U2 | Chase (`GingerVHS/flight-telemetry-hud`) | `FlightTelemetryModel` + tests, `ChannelBar` widget + prefab | U1 |
| U3 | Angie (`a-carten/status-and-warning-hud`) | `StatusPanelModel`, `HullWarningModel` + tests, `StatusPanelView`, `HullWarningBanner`, their prefabs, delete `DemoMode` drawing (D8) | U2 |
| U4 | Derrick (`mcnairrobotics/hud-tests-ci`) | Play-mode tests for the new HUD, `check_unity_tree.sh` rule rejecting new `OnGUI` in `Assets/Scripts`, CI and testing docs | U3 |

## 5. Acceptance criteria (whole port)

1. `grep -rn "OnGUI\|GUILayout\|GUI\." Assets/Scripts` finds nothing.
2. `tools/plaincs/run_tests.sh` passes, including new `Hullbreach.Hud`
   tests; every public model member has a test.
3. The project compiles in the Unity 6000.0.43f1 editor with zero
   errors, and every existing play-mode test passes (headless run per
   [testing.md](../testing.md)).
4. New play-mode tests prove: `DemoScene` has exactly one `HudCanvas`
   and one `EventSystem`; the builder panel is visible only in Build and
   the hull banner only in Fly; the text shown matches the model output
   after a mode switch and after thrusting.
5. `scripts/check_unity_tree.sh` passes (every asset has a `.meta`).
6. [demo-scene.md](../demo-scene.md), [architecture.md](../architecture.md),
   [testing.md](../testing.md) and [roadmap.md](../roadmap.md) describe
   the new layout; a "Editing the HUD" section in
   [getting-started.md](../getting-started.md) tells a non-programmer
   which prefab to open.

## 6. Out of scope

- Visual redesign, art, fonts beyond TMP's default (S26-3, Angie, Sprint 2).
- New screens (title, settings, lobby, results): they build on this
  foundation per the schedule below.
- Replacing the legacy `Input` class with the Input System (tracked in
  roadmap's engineering-debt section; uGUI's `EventSystem` uses
  `StandaloneInputModule` until then).
- Wiring frob into this repository and importing the Jira backlog as
  tickets: deferred, see the schedule.

## 7. Schedule

Dates are targets, not history: the port itself lands now (Sprint 1,
which ends 2026-09-28); everything after it is planned work that builds
on it. Sprint dates are from the Jira export.

| Target | Owner | Work | Jira |
| --- | --- | --- | --- |
| Sprint 1 (by 2026-09-28) | all five | **Done.** U0-U4 above: IMGUI to uGUI port | SCRUM-108 (S33-2) |
| Sprint 1 (pulled forward) | all five | **Done.** frob wiring, comment sweep, Jira backlog import: see [frob-and-backlog.md](frob-and-backlog.md) for what is still open on the frob side | P1-1 |
| Sprint 2 week 1 (2026-10-05 to 10-09) | Steven | Title screen scene on the `HudCanvas` foundation | SCRUM-130 (S26-1), SCRUM-131 (S26-2) |
| Sprint 2 week 2 (2026-10-12 to 10-16) | Angie | Title screen art and layout; HUD art pass | SCRUM-132 (S26-3) |
| Sprint 2 week 2 (2026-10-12 to 10-16) | Steven | Settings screen; sign-in screen | SCRUM-133 (S27-1), SCRUM-100 (S07-2) |
| Sprint 2 week 3 (2026-10-19 to 10-23) | Derrick | Host/join lobby screen | SCRUM-124 (S28-2) |
| Sprint 2 week 3 (2026-10-19 to 10-23) | Angie | Colorblind-safe palette toggle (uses `HudColor`) | SCRUM-156 (S37-2) |
| Sprint 2 week 3 (2026-10-19 to 10-23) | Chase | Document the stress-to-color mapping shared by overlay and banner | SCRUM-157 (S37-3) |
| Sprint 3 (2026-11-02 to 11-20) | Steven | Queue screen; builder save/load UI | SCRUM-169 (S29-2), SCRUM-176 (S35-3) |
| Sprint 3 (2026-11-02 to 11-20) | Angie | Results screen; radar with hazard warning | SCRUM-122 (S46-3), SCRUM-200 (S45-2) |

## Jira stories this touches

From `jira-export.md` (project SCRUM,
https://aliens-against-humanity.atlassian.net/jira/software/projects/SCRUM/boards/1/backlog):
SCRUM-54 S33 "Choose from a block palette" (SCRUM-108, BuilderHud),
SCRUM-58 S37 "See where my ship is about to fail" (hull warning), and
epic SCRUM-15 E8 "Game shell" for the screens this foundation enables.

## Feel layer

`FeelFx` (Hullbreach.Game) is created on first use and plays the hit/shot/storm feedback: impact flash and sparks, floating
damage numbers, camera shake scaled by damage (`FeelModel.TraumaForDamage`), muzzle flash and a shot trail, a throttle-driven
thruster loop, a storm warning beep, and a red flash plus alarm when the local core is hit. Sound is synthesised in code
(`ProceduralAudio`, no asset licences). The numbers live engine-free in `Hullbreach.Hud/FeelModel.cs`. Settings keys in
`settings.txt` (all default on): `shake=0|1`, `hitfx=0|1`, `sfx=0|1`; master and effects volumes also apply.
