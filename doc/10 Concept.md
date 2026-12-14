# BodyFPS — Full-Body First-Person Capability Showcase Concept

* **Target Engine:** Godot `4.7.2-stable-mono` (`.NET 10` / `net10.0`, `Godot.NET.Sdk/4.7.2`)
* **Authoring Tool:** Blender `5.3.0` (`helpers/blender/build_character_models.py`, `helpers/blender/adapt_eliber_female_base.py`)
* **Status:** Implemented — `v1.0.0` Public Showcase Complete (`R1`, `R2`, `R3` + Multi-Model 3D Preview & Onboarding)
* **Core Specifications:** [`2026-12-04_FullBodyFpsShowcase.md`](./features/implemented/2026-12-04_FullBodyFpsShowcase.md), [`2026-12-09_CharacterSelectionWithPreview.md`](./features/implemented/2026-12-09_CharacterSelectionWithPreview.md), [`2026-12-10_GitHubShowcaseReadiness.md`](./features/implemented/2026-12-10_GitHubShowcaseReadiness.md)
* **Architecture Decisions:** [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)

---

## 1. Showcase Goals & Architectural Scope

`BodyFPS` is a focused technical capability showcase demonstrating an **unclipped, true full-body first-person perspective** in **Godot 4.7 (`4.7.2-stable-mono`) + .NET 10 C#**. Rather than rendering disembodied floating viewmodel arms or hiding the player character altogether, the player inhabits a continuous, metric-scale, rigged low-poly humanoid body (`1.70 m` Female default and `1.85 m` Male selectable rig) inside a flat untextured room (`Lvl01Showcase.tscn`) populated with untextured scale-reference obstacle blocks and physical collision detection.

### 1.1 Core Capability Goals

1. **True Full-Body First-Person Embodiment:** Looking straight ahead (`pitch = 0°`) provides a clean, unobstructed horizon view at anatomical eye height (`1.57 m` Female / `1.72 m` Male); pitching the camera downward (`-85°`) reveals the character's chest, shoulders, upper and lower arms, 5-finger hands, hips, thighs, shins, and planted feet grounded on the room floor.
2. **Structural Head & Torso Clipping Elimination:** Watertight Blender 5.3 neck-collar mesh separation (`HeadMesh` configured at runtime to `ShadowCastingSetting.ShadowsOnly` + `BodyMesh` set to `ShadowCastingSetting.On`), calibrated `CameraPivot` forward offsets (`-0.10 m` to `-0.14 m`), `Camera3D.Near = 0.04 m`, `[-85°, +85°]` pitch clamping, and a `0.30 m`-radius `CapsuleShape3D` guarantee zero skull, jaw, collar, or wall near-plane clipping while casting a complete real-time head-and-body shadow onto the floor.
3. **Shared 51-Bone Dual-Rig Pipeline & CC-BY 3.0 Provenance:** Metric-scale low-poly Female (`1.70 m`, `4864` base quads, `res/models/FemaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlFemaleBase.glb`) and Male (`1.85 m`, `4552` base quads, `res/models/MaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlMaleBase.glb`) rigs are built deterministically in Blender 5.3 (`helpers/blender/build_character_models.py`, extending the initial adaptation in `helpers/blender/adapt_eliber_female_base.py` from `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` by **Eliber**, **CC-BY 3.0** per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`, aligned to `./img/` references). Both rigs feature a smooth flat featureless face (no eyes, no facial detail, zero modeled eyes, zero eye sockets, and zero lips geometry), zero textures, an identical **51-bone** humanoid `Armature` (`Skeleton3D`), and 9 grounded locomotion animations (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`).
4. **Full-Body Stance Kinematics & Deterministic Collision:** The player navigates the `20 m x 20 m` enclosed room using `CharacterBody3D` physics and centralized `InputMap` bindings (`WASD` / Arrow directional walking at `4.0 m/s`, pure-forward `Shift` sprinting at `6.5 m/s` with `80° -> 84°` FOV widening, `Ctrl`/`C` crouching at `2.0 m/s` beneath a `1.30 m` overhead lintel with `ShapeCast3D` stand-up locking, and `Space` jumping at `4.2 m/s`).
5. **Live 3D Character Selection Turntable & In-Game Technical Proof HUD:** Pressing `Escape` opens `ScrPauseMenu` (exposing Mouse Sensitivity, Invert-Y, Windowed/Fullscreen, Reset Position, and character entry) and `ScrCharacterSelect` (an isolated `OwnWorld3D` 360° 3D turntable comparing candidate rigs at true relative metric scale with pre-validated overhead clearance). During gameplay, `UiShowcaseOverlay` provides an `F1` onboarding controls guide and an `F3` live engineering telemetry readout.

### 1.2 Strict Scope Boundaries

* **Single Showcase Arena:** Exactly one flat showcase room (`src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`) with zero multi-level progression, no level 2, no level progression, and no next level transitions.
* **Strictly Untextured 3D World & Rigs:** Every 3D mesh, character surface, room wall, floor, and obstacle block uses flat untextured matte `StandardMaterial3D` swatches with zero albedo texture, zero diffuse texture, zero normal map, zero uv texture, and zero skybox/HDRI maps (`ADR-0001`). The sole image file in `src/Runtime/` is the scoped `32x32` 2D HUD reticle `src/Runtime/assets/ui/IcnCrosshair.png` (`ADR-0002`).
* **Focused Capability Scope:** Zero combat AI, enemies, projectiles, inventories, dialogue systems, or 3D post-processing shaders.
* **Two-Tier Repository Isolation:** Tier-1 authoring masters, scripts, and documentation reside at the repository root (`doc/`, `res/`, `helpers/`, read-only `./img/`); Tier-2 Godot runtime and headless `MSTest` suites reside under `src/` (`src/.fgvm-version`, `src/Runtime.sln`, `src/Runtime/`, `src/Runtime.Tests/`).
* **Decoupled Pure-C# & DI Service Architecture:** `ServiceLocator` (`*res://Core/Services/ServiceLocator.cs`) and `GameBootstrapper` (`Microsoft.Extensions.DependencyInjection` `10.0.10`) register `ILogService` (`log4net` `3.4.0`), `IGameVersionService`, `ISettingsService`, `IFeatureService`, `IPauseService`, and `ICharacterSelectionService`. All kinematics, stance/sprint blending, catalog lookups, settings clamping, and HUD formatting reside in pure C# under `src/Runtime/Scripts/Core/` (zero `Godot` namespace dependency) and execute headlessly in `src/Runtime.Tests/`.

---

## 2. Camera-to-Body Relationship & Clipping Prevention

Achieving believable full-body first-person presence requires co-designing real-world character stature, eye-pivot offsets, camera near-plane distance, capsule collision radius, and head-mesh shadow-only culling.

### 2.1 Character Proportions & Eye-Pivot Geometry

| Parameter | Female Rig (`MdlFemaleBase.glb`) | Male Rig (`MdlMaleBase.glb`) | Architectural Rationale |
|---|---|---|---|
| Standing crown height | `1.70 m` (`Y = 0.00 m` soles to `1.70 m` crown) | `1.85 m` (`Y = 0.00 m` soles to `1.85 m` crown) | True metric human stature matched 1:1 to `CapsuleShape3D` height |
| Standing eye / `CameraPivot.Y` | `1.57 m` (`1.555 m` during sprint lean) | `1.72 m` (`1.705 m` during sprint lean) | Anatomical eye level (`0.13 m` below crown; `-0.015 m` athletic dip during `Run`) |
| Crouched capsule / eye height | `1.15 m` capsule / `1.02 m` eye | `1.22 m` capsule / `1.14 m` eye | Clears the `1.30 m` `BlockCrouchLintel` underside while keeping soles at `Y = 0.00 m` |
| `CameraPivot.Z` forward offset | `-0.10 m` stand / `-0.12 m` sprint / `-0.14 m` crouch | `-0.10 m` stand / `-0.12 m` sprint / `-0.14 m` crouch | Advances eye lens ahead of cervical spine/clavicles in Godot `-Z` forward space |
| `Camera3D.Near` clip plane | `0.04 m` (`Near` front at `-0.14 m .. -0.18 m`) | `0.04 m` (`Near` front at `-0.14 m .. -0.18 m`) | Eliminates chest/collar clipping at `-85°` pitch without depth-buffer z-fighting |
| `CapsuleShape3D.Radius` | `0.30 m` (`0.12 m–0.16 m` wall safety margin) | `0.30 m` (`0.12 m–0.16 m` wall safety margin) | Keeps solid walls `>= 0.30 m` from origin so `Near = 0.04 m` never clips into walls |
| Vertical pitch & FOV envelope | `[-85°, +85°]` pitch, `80.0° -> 84.0°` sprint FOV | `[-85°, +85°]` pitch, `80.0° -> 84.0°` sprint FOV | Full downward torso/hand/leg/foot inspection without gimbal inversion |
| Viewport configuration | `1280x720`, `canvas_items`, `expand` (`ADR-0001`) | `1280x720`, `canvas_items`, `expand` (`ADR-0001`) | Crisp `16:9` 3D silhouette and vertical limb/shadow framing |

### 2.2 Head Clipping Prevention Strategy (`ShadowsOnly` Split)

Because the first-person camera sits directly at anatomical eye level (`1.57 m` / `1.72 m`), rendering the character's own head surface into the main camera would clip the inner cranium, brow, and jaw across the viewport. `BodyFPS` solves this structurally across both Blender and Godot:

1. **Watertight Two-Mesh Asset Split (`MdlFemaleBase.glb` & `MdlMaleBase.glb`):** Each `.glb` exports two watertight 2-manifold mesh primitives bound to the shared 51-bone `Skeleton3D` along a recessed 20-vertex neck collar loop with matched `(Head = 0.75, Neck = 0.25)` bone weights (`0.000 m` seam gap under extreme deformation):
   * **`HeadMesh`:** Cranium, jaw, and flat featureless face.
   * **`BodyMesh`:** Lower neck collar, clavicles, torso, arms, 5-finger hands, pelvis, legs, and feet.
2. **Scoped Runtime Shadow Configuration (`EntPlayerController.cs`):** Whenever a rig is instanced on `EntPlayer`, `ConfigureMeshShadows(activeModel)` sets `HeadMesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly` and `BodyMesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On`. (Conversely, inside `ScrCharacterSelect`'s isolated `OwnWorld3D` 3D turntable stage, both `HeadMesh` and `BodyMesh` render visibly so players can inspect full cranial and body proportions.)
3. **Visual Outcome:**
   * `HeadMesh` is invisible to the first-person `Camera3D`, guaranteeing **zero head clipping** across all yaw and pitch angles (`[-85°, +85°]`).
   * `HeadMesh` casts an uninterrupted, anatomically complete **head-and-shoulders shadow** onto the room floor and adjacent blocks under `DirectionalLight3D`.
   * `BodyMesh` remains continuously visible in first-person view across all 9 locomotion states.

---

## 3. Movement, Camera Controls & Collision in the Flat Untextured Room

### 3.1 Player Physics, Stance Kinematics & Rig Switching (`EntPlayer`)

* **Physics Node & Isolated Collider:** `EntPlayer` (`CharacterBody3D`, facing `-Z`) duplicates its `CapsuleShape3D` (`resource_local_to_scene = true`, `Radius = 0.30 m`) per instance in `_Ready()` so runtime stance and character-height transitions never mutate shared resources.
* **Overhead Clearance Locking (`CeilingCheck` & Pre-Validated Swaps):** A `ShapeCast3D` (`SphereShape3D`, `Radius = 0.28 m`) and multi-contact `TestMove` upward sweep verify unobstructed standing headroom (`1.72 m` Female / `1.87 m` Male) before permitting uncrouching, crouched jumping, or applying a taller character rig in `ScrCharacterSelect`.
* **Pure C# Kinematics (`src/Runtime/Scripts/Core/FirstPersonKinematics.cs`):** Stateless, `float.IsFinite`-guarded functions compute wrapped yaw (`[-π, π)`), clamped pitch (`[-85°, +85°]` with optional Y-inversion and sensitivity multiplier), normalized `-Z` horizontal velocity, smooth `StanceState` (`4.0 <-> 2.0 m/s`), pure-forward `SprintState` (`4.0 <-> 6.5 m/s`, `80° <-> 84°` FOV), grounded vertical jump/gravity integration (`4.2 m/s`, `9.8 m/s²`), and 9-clip directional animation selection.
* **Same-Frame Rig Snap:** Committing a character change via `ICharacterSelectionService` swaps the active `Mdl*.glb` subtree, transfers normalized `AnimationPlayer` gait phase, and snaps `CameraPivot.Position.Y` and `CapsuleShape3D.Height` on the exact same frame.

### 3.2 Centralized InputMap Actions (`src/Runtime/Core/InputActions.cs` & `src/Runtime/project.godot`)

All gameplay and UI controls route exclusively through cached `StringName` constants in `Core.InputActions` (zero raw `Godot.Key` polling in controllers):

| Action Name (`StringName`) | Default Physical Bindings | Runtime Purpose |
|---|---|---|
| `game_move_forward` | `W`, `Up` | Walk forward (`4.0 m/s`) along horizontal `-Z` facing |
| `game_move_back` | `S`, `Down` | Walk backward (`4.0 m/s`, `WalkBack`) along horizontal `+Z` |
| `game_move_left` | `A`, `Left` | Strafe left (`4.0 m/s`, `StrafeLeft`) along horizontal `-X` |
| `game_move_right` | `D`, `Right` | Strafe right (`4.0 m/s`, `StrafeRight`) along horizontal `+X` |
| `game_sprint` | `Shift` | Hold-to-sprint pure forward (`6.5 m/s`, `Run`, `80° -> 84°` FOV) |
| `game_crouch` | `Ctrl`, `C` | Hold-to-crouch (`2.0 m/s`, `1.15 m` / `1.22 m` capsule, clears `1.30 m` lintel) |
| `game_jump` | `Space` | Grounded jump (`4.2 m/s` vertical impulse when overhead headroom is clear) |
| `ui_pause_menu_toggle` | `Escape` | Open/pop two-level modal stack (`Hidden <-> PauseRoot <- CharacterSelect`) |
| `ui_showcase_help_toggle` | `F1` | Expand/collapse `UiShowcaseOverlay` Controls Guide & Hint Pill |
| `ui_showcase_telemetry_toggle` | `F3` | Toggle `UiShowcaseOverlay` Live Technical Proof Telemetry Card |
| `ui_fullscreen_toggle` | `F11`, `Alt+Enter` | Toggle Windowed (`1280x720`) <-> Fullscreen via `ISettingsService` |
| Mouse Motion (`InputEventMouseMotion`) | Relative pointer delta | Rotate character yaw (`CharacterBody3D`) and camera pitch (`CameraPivot`) |

### 3.3 Flat Untextured Room & Scale-Reference Obstacles (`Lvl01Showcase.tscn`)

* **Player Spawn:** `EntPlayer` spawns at `(0.0, 0.0, 3.5)` facing `-Z` toward the room center and obstacle layout (`Reset Position` in `ScrPauseMenu` returns the player deterministically to this exact pose).
* **Perimeter Enclosure:** Flat `20 m x 20 m` `StaticBody3D` floor (`top Y = 0.00 m`) sealed by four `4.0 m`-tall `StaticBody3D` boundary walls (`WallNorth`, `WallSouth`, `WallWest`, `WallEast`).
* **Nine Untextured Interior `StaticBody3D` Blocks:** Six free-standing scale-reference obstacles (`BlockLowStep` `0.50 m`, `BlockChestPlatform` `1.40 m`, `BlockWaistCube` `1.45 m`, `BlockRearAnchor` `1.60 m`, `BlockTallPillarRight` `2.20 m`, `BlockTallPillarLeft` `2.80 m`) plus the three-piece South-East crouch-clearance portal (`BlockCrouchPostLeft`, `BlockCrouchPostRight`, and `BlockCrouchLintel` with `1.30 m` underside clearance).
* **Untextured Matte Lighting:** Flat `StandardMaterial3D` swatches (`Roughness 0.85–0.90`, zero textures), untextured `WorldEnvironment` (`background_mode = 1` solid color + cool ambient bounce), and an angled shadow-casting `DirectionalLight3D` (`energy = 1.15`).

---

## 4. Character Mesh & Rig Integration (`./img/` & `res/models/` -> Blender 5.3 -> Godot 4.7)

### 4.1 Read-Only Provenance (`./img/`) & CC-BY 3.0 Attribution

* `./img/` remains **strictly read-only** (enforced by SHA-256 baseline checks in `helpers/e2e/config.py`), preserving `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` (BlendSwap #78150 by **Eliber**, licensed under **Creative Commons Attribution 3.0 (`CC-BY 3.0`)** per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html` and documented in `THIRD_PARTY_NOTICES.md`).
* Initial single-rig adaptation (`helpers/blender/adapt_eliber_female_base.py`) established the metric `1.70 m` `+Y`-forward coordinate standard, flat featureless mannequin face, and watertight `HeadMesh`/`BodyMesh` collar split outside `./img/`.

### 4.2 Dual-Rig 51-Bone Blender 5.3 Pipeline (`helpers/blender/build_character_models.py`)

`helpers/blender/build_character_models.py` compiles the staged Rigify authoring sources (`res/models/source/BaseMesh_Female_4864_Rigged.blend` and `res/models/source/BaseMesh_Male_4552_Rigged.blend`) into uncompressed Tier-1 masters (`res/models/FemaleBaseMesh.blend` and `res/models/MaleBaseMesh.blend`) and Tier-2 runtime glTF 2.0 binaries (`src/Runtime/assets/models/MdlFemaleBase.glb` and `src/Runtime/assets/models/MdlMaleBase.glb`):

* **Metric Scale & Orientation:** Soles flush at `Z = 0.00 m` (`1.70 m` Female / `1.85 m` Male), centered on `X = 0.00 m`, facing `+Y` in Blender so `export_yup=True` maps forward directly to `-Z` in Godot with applied `(1, 1, 1)` scale.
* **Flat Featureless Face & Untextured Clay:** Clean low-poly quad topology with a smooth featureless facial plane (no eyes, no nostrils, no facial detail), watertight `HeadMesh` + `BodyMesh` neck-collar caps, and untextured matte materials (`MatFemaleClay` warm clay / `MatMaleClay` cool clay, `Roughness = 0.85`).
* **Shared 51-Bone Humanoid Armature:** `5` axial bones (`Hips` -> `Spine` -> `Chest` -> `Neck` -> `Head`), `2 x 19 = 38` arm and 3-phalanx 5-finger hand bones (`Shoulder` -> `UpperArm` -> `LowerArm` -> `Hand` -> `{Thumb..Pinky}{1..3}`), and `2 x 4 = 8` leg/foot bones (`UpperLeg` -> `LowerLeg` -> `Foot` -> `Toe`), with `0` unweighted vertices and `<= 4` normalized influences per vertex.
* **Nine Programmatically Clearance-Verified Animations (`24 FPS`):** `Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, and `Jump`, each verified in Blender for ground non-penetration (`min_z >= -0.005 m`) and first-person camera near-plane clearance (`cam_dist >= 0.065 m`).

---

## 5. Verification & Acceptance Criteria Matrix

| Gate | Scope | Acceptance Criteria | Verification Command / Harness |
|---|---|---|---|
| **R1 & Hygiene** — Documentation & Public Tree Integrity | `README.md`, `doc/`, root OSS files | Concept doc, ADRs, and specs align with Godot `4.7.2` + `.NET 10` C#; `0` broken links or backtick refs; `0` private LAN/path leaks; MIT `LICENSE` + `CC-BY 3.0` Eliber notice present; `./img/` untouched | `python helpers/release/verify_public_hygiene.py --strict-release` and `helpers/e2e/checks/check_r1_concept.py` |
| **R2** — Dual Rigged Blender 5.3 Character Assets | `res/models/*.blend`, `src/Runtime/assets/models/Mdl*.glb` | `Female` (`1.70 m`) & `Male` (`1.85 m`) pass manifold, symmetry, `0`-texture, `0`-unweighted-vertex, 51-bone parity, 9-clip ground/camera clearance, and extreme pose deformation (`stretch <= 2.5`) audits | `helpers/e2e/checks/check_r2_blender.py` (`blender_inspect.py`, `blender_deformation_test.py`, `blender_render.py`) |
| **R3 & Unit Tests** — Pure C#, DI Services & Godot Runtime | `src/Runtime.sln`, `Lvl01Showcase`, `UILayer` | `dotnet build -c Debug -warnaserror` and `-c ExportRelease` exit `0` (`0` warnings); all `69` headless `MSTest` unit tests pass; 4-tier E2E probe confirms walk/sprint/crouch/jump, collision containment, `ShadowsOnly` head shadow, `ScrCharacterSelect` 3D turntable swap, `F1`/`F3` overlay, and `0` unauthorized textures | `dotnet test src/Runtime.sln -c Release`, `helpers/build.bat`, and `python -m helpers.e2e.run_e2e --mode full --tier all` |
