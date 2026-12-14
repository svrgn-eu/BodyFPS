# Full-Body First-Person Showcase

* **Status:** Implemented (M1 -> M4)
* **Created:** 2026-12-04
* **Updated:** 2026-12-11
* **Requirements:** R1, R2, R3
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Evolution:** Extended by [`2026-12-05_JumpingAndCrouching.md`](./2026-12-05_JumpingAndCrouching.md), [`2026-12-08_FirstPersonSprinting.md`](./2026-12-08_FirstPersonSprinting.md), [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) (shared 51-bone `Female` `1.70 m` & `Male` `1.85 m` rigs via `helpers/blender/build_character_models.py` with 9 locomotion clips and live `OwnWorld3D` 3D preview), and [`2026-12-10_GitHubShowcaseReadiness.md`](./2026-12-10_GitHubShowcaseReadiness.md) (`ISettingsService` and `F1`/`F3` `UiShowcaseOverlay`).

## 📖 Overview
Deliver an end-to-end Godot 4.7 + C# capability showcase where the player controls a rigged low-poly female character in first-person perspective inside a flat untextured room with obstacle blocks and collision detection, seeing the character's full body (torso, arms, hands, legs, and feet) without head or torso camera clipping.

## 🎯 Goals & Use Cases
- **Goal 1:** Establish true full-body first-person immersion by pairing a `~1.57 m` eye-level `Camera3D` (`Near = 0.04 m`) with a separate `Head` mesh configured to `ShadowCastingSetting.ShadowsOnly`, preventing camera clipping while preserving cast shadows.
- **Goal 2:** Adapt a metric-scale (`~1.70 m`), rigged low-poly female base mesh (`res/models/FemaleBaseMesh.blend`) from `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` (BlendSwap #78150 by **Eliber**, **CC-BY 3.0** per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`) via `helpers/blender/adapt_eliber_female_base.py`, shaped to the `./img/` female reference proportions with a modeled flat featureless face (no eyes, lips, or facial detail geometry), zero textures, normalized 31-bone humanoid weights, and `Idle`/`Walk` animations exported to `src/Runtime/assets/models/MdlFemaleBase.glb`.
- **Goal 3:** Deliver a deterministic, DI-wired Godot 4.7 + C# showcase (`SysMainGameWindow.tscn` -> `Lvl01Showcase.tscn` + `EntPlayer.tscn`) featuring `CharacterBody3D` walking, mouse look, and collision response against flat untextured room boundaries and blocks.
- **Use Case A (Walking & Collision):** The player uses `game_move_forward`/`back`/`left`/`right` (`WASD` / Arrow keys) to walk across the flat room; `CharacterBody3D.MoveAndSlide()` cleanly blocks and slides the player against the 4 perimeter walls and interior blocks without tunneling or camera wall-clipping.
- **Use Case B (Full-Body Look Inspection):** The player uses mouse look (`[-85°, +85°]` pitch) to inspect the room at eye level (zero head occlusion) and pitch downward to observe the character's chest, shoulders, arms, hands, legs, and feet grounded on the floor with cast shadows.
- **Use Case C (Mouse Capture Toggle):** The player presses `ui_pause_menu_toggle` (`Escape`) to release or re-capture the mouse cursor cleanly without exiting the showcase.

## 👥 Target Audience / User Roles
- **Evaluators & Agent-as-Judge Reviewers:** Inspecting the concept documentation, Blender multi-angle model renders, automated movement/collision verification logs, and in-game first-person screenshots.
- **Gameplay & Character Rigging Developers:** Using `FemaleBaseMesh.blend`, `MdlFemaleBase.glb`, `FirstPersonKinematics`, and `EntPlayerController` as a clean baseline contract for full-body FPS locomotion.

## ⚙️ Functional Requirements
- [x] Requirement 1 (R1 Concept & Architecture): Author `doc/10 Concept.md`, `doc/adr/ADR-0001-3d-showcase-viewport-and-camera.md`, and this feature specification covering camera-to-body relationship, movement/collision in the flat untextured block room, and Blender-to-Godot mesh/rig integration.
- [x] Requirement 2 (R2 Blender Asset): Adapt `res/models/FemaleBaseMesh.blend` in Blender 5.3.0 via `helpers/blender/adapt_eliber_female_base.py` from `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` (leaving `./img/` strictly untouched and providing **CC-BY 3.0** attribution to **Eliber** per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`) at `~1.70 m` height, `Z = 0` soles, `+Y` facing, A-pose rest, flat featureless face with zero eyes/lips, zero textures, watertight `HeadMesh`/`BodyMesh` surface split, normalized 31-bone humanoid `Armature` (`Hips`..`Head`, `.L`/`.R` limbs), and `Idle`/`Walk` animations.
- [x] Requirement 3 (R2 GLB Export & Import): Export `src/Runtime/assets/models/MdlFemaleBase.glb` (`export_yup=True`, `export_apply=True`, `export_def_bones=True`, `export_skins=True`, `export_animations=True`) and import cleanly into Godot 4.7 with mesh, materials, animations, and `Skeleton3D` intact.
- [x] Requirement 4 (R3 DI & Input Contracts): Implement `ServiceLocator`, `GameBootstrapper` (`Microsoft.Extensions.DependencyInjection`), `ILogService`/`Log4NetLogService` (`log4net`), `IFeatureService`, `IGameVersionService`, `GodotEngineHelper`, `InputActions` (`game_move_forward`, `game_move_back`, `game_move_left`, `game_move_right`, `ui_pause_menu_toggle`), and pure C# `FirstPersonKinematics`.
- [x] Requirement 5 (R3 Full-Body Player Rig): Implement `EntPlayer.tscn` + `EntPlayerController.cs` (`CharacterBody3D` + `CapsuleShape3D` height `1.70 m`, radius `0.28–0.30 m`, `Camera3D` at `Y ~1.57 m` with `Near = 0.04 m` and forward clearance, `[-85°, +85°]` pitch clamp, `Head` set to `ShadowCastingSetting.ShadowsOnly`, `Idle`/`Walk` animation switching, focus-loss capture release).
- [x] Requirement 6 (R3 Untextured Room & Collision): Implement `SysMainGameWindow.tscn/.cs` hosting `Lvl01Showcase.tscn` containing a flat `20 m x 20 m` `StaticBody3D` floor, 4 `StaticBody3D` boundary walls (`4 m` tall), and multiple untextured `StaticBody3D` obstacle blocks (`BoxMesh` + `BoxShape3D`) lit by a flat untextured `WorldEnvironment` and shadow-casting `DirectionalLight3D`.
- [x] Requirement 7 (Strict Out-of-Scope Boundaries): Zero textures anywhere in Blender or Godot; zero multi-level progression; zero weapons, enemies, inventories, or HUD clutter; zero modifications to `./img/` or `doc/**/_*_Template.md`.

## 🎨 UI/UX Design & Interactions
- **Minimal First-Person Viewport (`1280x720`):** Hosted in `SysMainGameWindow.tscn` using `canvas_items` / `expand` stretch settings (`ADR-0001`). Launches directly into the showcase with mouse captured (`Input.MouseModeEnum.Captured`) and zero HUD overlays.
- **Camera-to-Body Spatial Framing:** Eye-height `Camera3D` (`Y = 1.57 m`, `Near = 0.04 m`, slight `-Z` clearance) with `Head` rendered as `ShadowsOnly` ensures clear sightlines straight ahead and uninterrupted visibility of chest, shoulders, arms, hands, legs, and feet when pitching down (`-85°`).
- **Untextured Matte Aesthetic:** All room surfaces, obstacle blocks, and the character mesh use flat untextured `StandardMaterial3D` (`Roughness ~0.85`) with muted albedo contrast and crisp `DirectionalLight3D` shadows for spatial depth clarity.

## 💻 Technical Details
- **Repository & Build Configuration (`src/`):**
  - `src/.fgvm-version`: `4.7.2-stable-mono`
  - `src/Runtime.sln`: Explicit configurations `Debug`, `ExportDebug`, `ExportRelease`, `Release`
  - `src/Runtime/Runtime.csproj`: `Godot.NET.Sdk/4.7.2`, `net10.0`, `log4net` `3.4.0`, `Microsoft.Extensions.DependencyInjection` `10.0.10`
  - `src/Runtime.Tests/Runtime.Tests.csproj`: `Microsoft.NET.Sdk`, `net10.0`, `MSTest` `4.0.2`, `Moq` `4.20.72`, `coverlet.collector` `6.0.4`, `JunitXml.TestLogger` `6.1.0`
- **DI Services & Core Contracts (`src/Runtime/Core/`):**
  - `Core/Services/ServiceLocator.cs`, `GameBootstrapper.cs`, `ILogService.cs`, `Log4NetLogService.cs`, `IFeatureService.cs`, `FeatureService.cs`, `IGameVersionService.cs`, `GameVersionService.cs`, `GodotEngineHelper.cs`
  - `Core/InputActions.cs`: `StringName` constants matching `src/Runtime/project.godot` `[input]` + `EnsureRegistered()` fallback
- **Pure C# Simulation (`src/Runtime/Scripts/Core/`):**
  - `FirstPersonKinematics.cs`: Stateless yaw integration, `[-85°, +85°]` pitch clamping, non-finite input recovery, and overflow-safe normalized `-Z`-basis horizontal velocity calculation
- **Scenes & Controllers (`src/Runtime/`):**
  - `Core/MainWindow/SysMainGameWindow.tscn` & `SysMainGameWindow.cs`
  - `Entities/Player/EntPlayer.tscn` & `EntPlayerController.cs` (`CharacterBody3D`, `CapsuleShape3D`, `CameraPivot`/`Camera3D`, `MdlFemaleBase.glb`, `AnimationPlayer`, `Head` `ShadowsOnly`)
  - `Levels/Lvl01Showcase/Lvl01Showcase.tscn` (`StaticBody3D` floor/walls/blocks with `BoxShape3D` + untextured `StandardMaterial3D` + `WorldEnvironment` + `DirectionalLight3D`)
- **Blender-to-Godot Asset Contract:**
  - Adaptation Script: `helpers/blender/adapt_eliber_female_base.py` (reads `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` read-only under **CC-BY 3.0** attribution to **Eliber**)
  - Tier-1 Master: `res/models/FemaleBaseMesh.blend` (Blender 5.3.0, metric `1.0`, `~1.70 m`, `+Y` forward)
  - Tier-2 Export: `src/Runtime/assets/models/MdlFemaleBase.glb` (`Hips` -> `Spine` -> `Chest` -> `Neck` -> `Head`; `Chest` -> `Shoulder.L/.R` -> `UpperArm.L/.R` -> `LowerArm.L/.R` -> `Hand.L/.R` -> `{Thumb,Index,Middle,Ring,Pinky}.L/.R`; `Hips` -> `UpperLeg.L/.R` -> `LowerLeg.L/.R` -> `Foot.L/.R` -> `Toe.L/.R`; `Idle` & `Walk` clips)

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Debug`):**
  - `SmokeTests` verifying MSTest harness integrity.
  - `FirstPersonKinematicsTests` covering pitch clamping at `±85°` boundary values, yaw wraparound, zero-input idle velocity, normalized diagonal WASD velocity, yaw-aligned forward (`-Z`) movement, non-finite (`NaN`/`±Infinity`) safety, and `(float.MaxValue, float.MaxValue)` overflow-safe normalization.
  - `CoreServicesTests` verifying `GodotEngineHelper`, `GameVersionService`, `Log4NetLogService`, `GodotAppender` ring-buffer eviction, and real `FeatureService` resolution.
- **Blender Rig & Mesh Verification (Milestone M2):**
  - Programmatic Blender 5.3 inspection confirming `~1.70 m` height, zero unweighted vertices, zero textures, and limb/torso bone rotation deformation without mesh detachment.
  - Multi-angle renders inspected independently for realistic low-poly female proportions and flat featureless face (no eyes/lips).
- **Headless Engine Import & Runtime Verification (Milestone M3/M4):**
  - `fgvm godot --headless --path src/Runtime --import` exits `0` with zero script or resource errors.
  - Automated E2E suite (`helpers/e2e/run_e2e.py` with `--tier all`) verifying WASD displacement, mouse-look pitch/yaw rotation, pause toggle, and `StaticBody3D` collision stopping at room perimeter walls and interior blocks.
  - Multi-angle in-game screenshots (horizon view, `-65°` downward full-body view, walking downward view, block collision view, wall collision view) inspected independently to confirm untextured flat room/blocks, visible torso/arms/legs/feet, and zero head/torso clipping.

## 🔗 Related Resources
- [Full-Body FPS Showcase Concept Document](../../10%20Concept.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- Read-only reference images & `.blend` source: `../../../img/` (**CC-BY 3.0** attribution to **Eliber** for `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend`, BlendSwap #78150, per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`)
