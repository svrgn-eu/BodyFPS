# 43 Game Objects, UI Widgets & World Entities — BodyFPS

* **Entity Namespace:** `Entities.Player` (`src/Runtime/Entities/Player/`)
* **HUD Widget Namespaces:** `UI.Crosshair` (`src/Runtime/UI/Crosshair/`), `UI.ShowcaseOverlay` (`src/Runtime/UI/ShowcaseOverlay/`)
* **Modal Menu Namespaces:** `UI.Menus.PauseMenu` (`src/Runtime/UI/Menus/PauseMenu/`), `UI.Menus.CharacterSelect` (`src/Runtime/UI/Menus/CharacterSelect/`)
* **Showcase Level:** `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`

---

## 1. Player Entity (`EntPlayer`)

* **Scene:** `src/Runtime/Entities/Player/EntPlayer.tscn`
* **Controller:** `src/Runtime/Entities/Player/EntPlayerController.cs` (`public partial class EntPlayerController : CharacterBody3D`)
* **Spawn Transform in `Lvl01Showcase`:** `Position = (0.0, 0.0, 3.5)`, `Rotation = (0, 0, 0)` (facing `-Z` toward the room center; restored deterministically via `ResetToSpawnPose()`)

### 1.1 Internal Node & Component Contract

| Node Path | Type | Key Properties | Runtime Role |
|---|---|---|---|
| `EntPlayer` | `CharacterBody3D` | `floor_snap_length = 0.1`, `WalkSpeed = 4.0f`, `SprintSpeed = 6.5f`, `CrouchWalkSpeed = 2.0f`, `JumpVelocity = 4.2f`, `CrouchTransitionSpeed = 10.0f`, `SprintTransitionSpeed = 10.0f`, `BaseFovDegrees = 80.0f`, `SprintFovOffsetDegrees = 4.0f`, `ToggleCrouch = false`, `ToggleSprint = false`, `MouseSensitivity = 0.0025f`, `Gravity = 9.8f` | Physics-driven first-person body rotating in yaw around `+Y`, supporting directional walking, pure-forward sprinting (`Run`), grounded jumping, smooth crouch transitions, overhead clearance validation, dynamic N-model `.glb` rig loading, spawn reset, and `CaptureTelemetrySnapshot(...)` |
| `CollisionShape3D` | `CollisionShape3D` | `CapsuleShape3D` (`resource_local_to_scene = true`, duplicated per instance in `_Ready()`, `radius = 0.30 m`, standing `height = 1.70 / 1.85 m`, crouched `1.15 / 1.22 m`), `position = (0, Height * 0.5, 0)` | Keeps capsule base flush at `Y = 0.00 m` across all stances and character swaps while preventing near-plane wall clipping |
| `CeilingCheck` | `ShapeCast3D` | `SphereShape3D` (`radius = 0.28 m`), `enabled = false` (queried on demand via `ForceShapecastUpdate()`), `position = (0, 0.50, 0)` | Evaluates unobstructed standing headroom (`1.72 m` Female / `1.87 m` Male) before allowing uncrouch, crouched jump, or taller character rig selection |
| `MdlFemaleBase` *(or active `Mdl*`)* | Instanced `.glb` (`Node3D`) | Loaded from `CharacterRigProfile.ModelResourcePath` (`res://assets/models/MdlFemaleBase.glb` default, `MdlMaleBase.glb`, or future catalog rigs) | Full-body 51-bone humanoid rig with 9 cached `StringName` locomotion clips (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`); `HeadMesh` scoped to `ShadowCastingSetting.ShadowsOnly`, `BodyMesh` set to `ShadowCastingSetting.On` |
| `CameraPivot` | `Node3D` | Standing `(0, 1.57 / 1.72, -0.10)`, Sprinting `(0, 1.555 / 1.705, -0.12)`, Crouched `(0, 1.02 / 1.14, -0.14)` | Eye-height pitch hinge rotated around local `+X` within `[-85°, +85°]` (scaled by `ISettingsService.MouseSensitivityMultiplier` and `InvertYAxis`) |
| `CameraPivot/Camera3D` | `Camera3D` | `current = true`, `fov = 80.0°` (`84.0°` full sprint), `near = 0.04 m`, `far = 200.0 m` | Active first-person camera delivering unobstructed horizon sightlines and unclipped `-85°` downward chest/arm/hand/leg/foot framing |

---

## 2. HUD Widgets (`SysMainGameWindow/UILayer`)

### 2.1 Center-Screen Reticle (`UiCrosshair`)

* **Scene & Controller:** `src/Runtime/UI/Crosshair/UiCrosshair.tscn` & `src/Runtime/UI/Crosshair/UiCrosshair.cs` (`TextureRect`)
* **Behavior:** Renders `res://assets/ui/IcnCrosshair.png` (`32x32` right-to-center and bottom-to-center half-crosshair per [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)) at `1:1` pixel scale (`Nearest` filter, `KeepSize`, `KeepCentered`), anchored to viewport center `(-16, -16)`..`(+16, +16)` with `MouseFilterEnum.Ignore`. Event-driven via `IPauseService.PauseStateChanged`; hides automatically when `IFeatureService.IsCrosshairEnabled` is `false`, when modal pause is open, or when mouse capture is released.

### 2.2 Showcase Onboarding & Technical Telemetry Overlay (`UiShowcaseOverlay`)

* **Scene & Controller:** `src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.tscn` & `src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.cs` (`Control`)
* **State & Formatting Model:** `src/Runtime/Scripts/Core/ShowcaseOverlayState.cs` (`ShowcaseOverlayState`, `ShowcaseTelemetrySnapshot`)
* **Theme:** Styled strictly via `src/Runtime/UI/Themes/Default.tres` (`StyleBoxFlat` panels and label variations; `0` textures, `0` shaders, `MouseFilterEnum.Ignore`).
* **Behavior:**
  * **`F1` Controls & Showcase Guide (Top-Left):** Starts expanded on first interactive launch (`ISettingsService.ShowControlsHintOnStartup == true`), presenting the showcase thesis (*pitch down to `-85°` to inspect the 51-bone body and `ShadowsOnly` ground shadow*) and control bindings. Pressing `F1` (`ui_showcase_help_toggle`) collapses it into a single-line hint pill (`"BodyFPS v1.0.0+1000 — Press F1 for Controls • F3 for Telemetry"`) and persists `show_controls_hint = false`.
  * **`F3` Live Technical Proof Telemetry Card (Top-Right, default hidden):** Toggled via `F3` (`ui_showcase_telemetry_toggle`), displaying live `Rig` stature/quads, `HeadMesh: ShadowsOnly`, `Eye/FOV` coordinates, `Near/Cap` clearance and floor/ceiling flags, `Velocity` (`XZ` and `Y`), `Look` (`Yaw` / `Pitch`), `Anim` clip & phase, and `Runtime` (`FPS` + `v1.0.0+1000`).
  * Automatically suppressed whenever a pause modal is open (`PauseModalView != Hidden`), when `IFeatureService.IsShowcaseOverlayEnabled == false`, or on `--e2e` probe startup.

---

## 3. Modal Menus (`SysMainGameWindow/UILayer`)

### 3.1 Root Pause & Settings Modal (`ScrPauseMenu`)

* **Scene & Controller:** `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` & `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs` (`Control`)
* **Theme:** `src/Runtime/UI/Themes/Default.tres` (`PauseModalPanel`, `PauseMenuVBox`, `PauseTitleLabel`, `PauseFooterLabel`; zero inline `theme_override_*`).
* **Behavior:** Opened/closed on `Escape` (`ui_pause_menu_toggle`) or automatically on OS window focus loss (`Alt-Tab`). Freezes `Lvl01Showcase` (`SceneTree.Paused = true`), reveals the OS cursor (`Input.MouseModeEnum.Visible`), focuses `ResumeButton`, and exposes:
  1. **`Resume`** (`ResumeButton`) — closes modal stack and restores captured first-person gameplay.
  2. **`Character: <DisplayName>...`** (`CharacterButton`, gated by `IFeatureService.IsCharacterSelectionEnabled`) — transitions to `PauseModalView.CharacterSelect` (`ScrCharacterSelect`).
  3. **`Sensitivity`** (`SensitivitySlider` `0.20x..3.00x`, step `0.05`, + `SensitivityValueLabel`) — updates and persists `ISettingsService.MouseSensitivityMultiplier`.
  4. **`Invert Y-Axis`** (`InvertYCheckButton`) — toggles and persists vertical pitch inversion.
  5. **`Display: Windowed (1280x720)` / `Display: Fullscreen`** (`WindowModeButton`, synced with `F11` / `Alt+Enter`) — toggles and persists desktop window mode.
  6. **`Reset Position`** (`ResetPositionButton`) — teleports `EntPlayer` back to `(0.0, 0.0, 3.5)` facing `-Z` (standing, zero velocity) and resumes gameplay.
  7. **`Quit`** (`QuitButton`) — resets pause state and exits cleanly (`SceneTree.Quit(0)`).
  8. **Version Footer** (`VersionFooterLabel`) — displays `"BodyFPS v1.0.0+1000 • Godot 4.7.2 (.NET 10)"`.

### 3.2 Multi-Model Character Selection & Live 3D Turntable (`ScrCharacterSelect`)

* **Scene & Controller:** `src/Runtime/UI/Menus/CharacterSelect/ScrCharacterSelect.tscn` & `src/Runtime/UI/Menus/CharacterSelect/ScrCharacterSelectController.cs` (`Control`)
* **State Model:** `src/Runtime/Scripts/Core/CharacterSelectionState.cs`
* **Layout & Isolated 3D Stage (`760x480` minimum footprint):**
  * **Left Column (N-Model Roster):** `PrevButton` (`"<"`), `PageLabel` (`"1 / N"`), and `NextButton` (`">"`) above a `ScrollContainer` (`follow_focus = true`) dynamically populated from `ICharacterSelectionService.AvailableProfiles` with `"[ACTIVE]"` marking the currently committed player rig.
  * **Right Column (Live `OwnWorld3D` 3D Preview Stage):** `300x340` `SubViewportContainer` + `SubViewport` (`own_world_3d = true`, `transparent_bg = true`, `msaa_3d = Msaa4X`, `render_target_update_mode = WhenVisible`) hosting 3-point directional studio lighting (`KeyLight`, `FillLight`, `RimLight`), an untextured slate `PedestalMesh` (`CylinderMesh`), `TurntablePivot` (`+22°` initial yaw, `12.0°/s` idle auto-orbit, horizontal mouse-drag and `◄ Rotate` / `Reset View` / `Rotate ►` manual `360°` orbit), and `PreviewCamera3D` (`(0.00, 0.98, 4.10)`, `fov = 32.0°`) framing a fixed `[-0.05 m, 2.05 m]` vertical reference window so `1.70 m` Female and `1.85 m` Male rigs appear at **true relative metric scale** with both `HeadMesh` and `BodyMesh` visible in `"Idle"` animation.
  * **Non-Destructive Commit & Clearance Validation:** Browsing updates only the preview turntable and `ClearanceStatusLabel` (`ICharacterSelectionService.CanSelectProfile`). `Apply Character` is disabled when overhead geometry blocks a taller rig; `Back` or `Escape` pops one modal level back to `ScrPauseMenu` without mutating `EntPlayer` or `user://settings.cfg` and frees the preview `.glb` instance (`0.00 ms` active gameplay cost).

---

## 4. Architectural & Obstacle Objects (`Lvl01Showcase.tscn`)

Every static world object in `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn` is a `StaticBody3D` pairing an exact `BoxShape3D` collider with an untextured `BoxMesh`:

### 4.1 Room Enclosure

| Node Name | World Position `(X, Y, Z)` | Dimensions `(W, H, D)` | Material | Purpose |
|---|---|---|---|---|
| `Floor` | `(0.0, -0.1, 0.0)` | `20.0 x 0.2 x 20.0 m` | `StandardMaterial3D_Floor` | `20 m x 20 m` ground plane with top surface flush at `Y = 0.00 m` |
| `WallNorth` | `(0.0, 2.0, -10.25)` | `21.0 x 4.0 x 0.5 m` | `StandardMaterial3D_Wall` | North (`-Z`) `4.0 m` perimeter boundary wall |
| `WallSouth` | `(0.0, 2.0, 10.25)` | `21.0 x 4.0 x 0.5 m` | `StandardMaterial3D_Wall` | South (`+Z`) `4.0 m` perimeter boundary wall |
| `WallWest` | `(-10.25, 2.0, 0.0)` | `0.5 x 4.0 x 20.0 m` | `StandardMaterial3D_Wall` | West (`-X`) `4.0 m` perimeter boundary wall |
| `WallEast` | `(10.25, 2.0, 0.0)` | `0.5 x 4.0 x 20.0 m` | `StandardMaterial3D_Wall` | East (`+X`) `4.0 m` perimeter boundary wall |

### 4.2 Scale-Reference Interior Obstacle Blocks

The nine interior `StaticBody3D` blocks (six free-standing scale-reference blocks plus the three-piece South-East crouch portal) span knee, waist, chest, eye-level, and overhead heights relative to the `1.70 m` Female (`1.57 m` eye) and `1.85 m` Male (`1.72 m` eye) rigs:

| Node Name | World Position `(X, Y, Z)` | Dimensions `(W, H, D)` | Top Surface `Y` | Material | Scale & Physics Verification Role |
|---|---|---|---|---|---|
| `BlockLowStep` | `(-2.6, 0.25, -0.2)` | `1.8 x 0.50 x 1.4 m` | `0.50 m` | `BlockSlate` | Knee-height step block (blocks horizontal walk; mountable via `4.2 m/s` jump) |
| `BlockChestPlatform` | `(0.0, 0.70, -2.5)` | `2.2 x 1.40 x 1.6 m` | `1.40 m` | `BlockCharcoal` | Sternum/shoulder-height central landmark (`6.0 m` ahead of spawn) |
| `BlockWaistCube` | `(2.2, 0.725, 0.2)` | `1.4 x 1.45 x 1.4 m` | `1.45 m` | `BlockSandstone` | Upper-chest cube just below the `1.57 m` Female eye line |
| `BlockRearAnchor` | `(-3.0, 0.80, 5.5)` | `2.0 x 1.60 x 1.2 m` | `1.60 m` | `BlockCharcoal` | Eye-height comparison landmark (`1.57 m` Female looks slightly up; `1.72 m` Male looks over top) |
| `BlockTallPillarRight` | `(4.5, 1.10, -4.0)` | `1.5 x 2.20 x 1.5 m` | `2.20 m` | `BlockSlate` | Overhead right pillar casting angled diagonal shadows across the floor |
| `BlockTallPillarLeft` | `(-4.5, 1.40, -3.5)` | `1.2 x 2.80 x 1.2 m` | `2.80 m` | `BlockSandstone` | Tallest (`2.80 m`) architectural column for vertical pitch & shadow framing |
| `BlockCrouchPostLeft` | `(3.8, 0.80, 5.5)` | `0.4 x 1.60 x 1.2 m` | `1.60 m` | `BlockSandstone` | Left supporting column for the South-East crouch-clearance portal |
| `BlockCrouchPostRight` | `(5.8, 0.80, 5.5)` | `0.4 x 1.60 x 1.2 m` | `1.60 m` | `BlockSandstone` | Right supporting column for the South-East crouch-clearance portal |
| `BlockCrouchLintel` | `(4.8, 1.45, 5.5)` | `1.6 x 0.30 x 1.2 m` | `1.60 m` (underside `1.30 m`) | `BlockSlate` | Overhead lintel blocking standing (`1.70 / 1.85 m`) entry, admitting crouched (`1.15 / 1.22 m`) traversal, and enforcing mid-portal stand-up & rig-expansion locks |
