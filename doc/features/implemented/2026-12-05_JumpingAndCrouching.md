# First-Person Jumping and Crouching

* **Status:** Implemented
* **Created:** 2026-12-05
* **Updated:** 2026-12-11
* **Requirements:** LOC-1 (First-Person Jumping & Crouching Kinematics, Dynamic Capsule/Camera Clearance, Full-Body Rig Animations & Feature Toggles)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Evolution:** Generalized across the shared 51-bone `Female` (`1.70 m -> 1.15 m` capsule, `1.57 m -> 1.02 m` eye) and `Male` (`1.85 m -> 1.22 m` capsule, `1.72 m -> 1.14 m` eye) catalog profiles in [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) and composed with pure-forward sprinting in [`2026-12-08_FirstPersonSprinting.md`](./2026-12-08_FirstPersonSprinting.md).

## 📖 Overview
Extend the `BodyFPS` full-body first-person capability showcase with deterministic **jumping** (`game_jump`) and **crouching** (`game_crouch`) locomotion across pure C# kinematics, `CharacterBody3D` collision geometry, eye-level `CameraPivot` framing, and the 31-bone `MdlFemaleBase.glb` skeletal rig. Unlike disembodied floating-camera controllers, crouching and jumping synchronize `CapsuleShape3D` bounds and `CameraPivot` height with matching full-body skeletal animations (`CrouchIdle`, `CrouchWalk`, `Jump`) in Blender 5.3 so looking downward (`-85°`) always reveals anatomically grounded torso, arms, hands, bent knees/thighs, and feet with zero head, clavicle, or ribcage near-plane clipping.

## 🎯 Goals & Use Cases
- **Goal 1 (Grounded Vertical Jumping & Platform Mounting):** Enable responsive grounded jumps (`DefaultJumpVelocity = 4.2f` m/s at `Gravity = 9.8f` m/s², `~0.90 m` vertical apex) so the player can leap onto low interior obstacles such as `BlockLowStep` (`Y = 0.50 m`) while remaining strictly contained inside the `4.0 m` room perimeter walls.
- **Goal 2 (Dynamic Crouch Collider, Eye-Line & Ceiling Clearance Guard):** Smoothly transition the player collider and eye camera between standing (`CapsuleHeight = 1.70 m`, `EyeHeight = 1.57 m`, `WalkSpeed = 4.0 m/s`) and crouched (`CapsuleHeight = 1.15 m`, `EyeHeight = 1.02 m`, `CrouchWalkSpeed = 2.0 m/s`) while keeping capsule soles anchored at `Y = 0.00 m` and preventing stand-up penetration underneath low overhead geometry (`< 1.70 m`).
- **Goal 3 (Unclipped Full-Body Crouch & Jump Skeletal Synchronization):** Extend `helpers/blender/adapt_eliber_female_base.py` (`res/models/FemaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlFemaleBase.glb`) with `CrouchIdle`, `CrouchWalk`, and `Jump` animations that lower the pelvis/neck collar in lockstep with `CameraPivot`, preserving `Head` `ShadowCastingSetting.ShadowsOnly` and zero chest/torso clipping across `[-85°, +85°]` pitch.
- **Goal 4 (Centralized Input, Feature Gating & Headless Testability):** Route inputs exclusively through `Core.InputActions` (`game_jump`, `game_crouch`), expose independent `EnableJumping` and `EnableCrouching` flags on `IFeatureService` / `FeatureConfig.tres`, and keep all stance/vertical math inside pure zero-Godot `Scripts.Core.FirstPersonKinematics` for fast `MSTest` verification.
- **Use Case A (Vaulting & Jumping onto Low Obstacles):** Approaching `BlockLowStep` (`top Y = 0.50 m`) in `Lvl01Showcase`, the player presses `Space` (`game_jump`), launches cleanly upward while seeing tucked legs/feet when pitching down, lands stably atop the block, and steps off under gravity without floor tunneling.
- **Use Case B (Crouching Under Overhead Obstacles & Stand-Up Lock):** Approaching an untextured overhead lintel block (`BlockCrouchLintel`, underside `Y = 1.30 m`), the standing `1.70 m` capsule is blocked; holding `Ctrl` / `C` (`game_crouch`) lowers the character to `1.15 m` so the player walks cleanly underneath, and releasing `game_crouch` mid-tunnel keeps the player crouched until full `1.70 m` headroom is clear.
- **Use Case C (Full-Body Downward Stance Inspection):** While crouched stationary (`CrouchIdle`) or moving (`CrouchWalk`), pitching the camera down to `-65°`..`-85°` displays flexed hips, bent knees, planted feet, and forward-balanced forearms/hands with crisp real-time floor shadows and zero ribcage/collar clipping.

## 👥 Target Audience / User Roles
- **Showcase Players & Technical Evaluators:** Experiencing true full-body first-person verticality, crouch traversal, ceiling-clearance physics, and downward limb visibility inside `Lvl01Showcase`.
- **Gameplay, Physics & Rigging Engineers:** Extending `FirstPersonKinematics`, `EntPlayerController`, and `adapt_eliber_female_base.py` with decoupled C# stance state machines and synchronized Blender-to-Godot skeletal clips.

## ⚙️ Functional Requirements
- [x] Requirement 1 (Centralized `InputMap` Actions): Register `game_jump` (default `Key.Space`) and `game_crouch` (default `Key.Ctrl`, `Key.C`) with `0.2` deadzone in `src/Runtime/project.godot` (`[input]`) and `src/Runtime/Core/InputActions.cs` (`InputActions.GameJump`, `InputActions.GameCrouch`, `InputActions.EnsureRegistered()`), polling zero raw `Godot.Key` constants in controller scripts.
- [x] Requirement 2 (`IFeatureService` & `FeatureConfig` Toggles): Add `[Export] public bool EnableJumping { get; set; } = true;` and `[Export] public bool EnableCrouching { get; set; } = true;` under `[ExportGroup("Gameplay Mechanics")]` in `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` and `src/Runtime/FeatureConfig.tres`, and expose `IsJumpingEnabled` and `IsCrouchingEnabled` on `src/Runtime/Core/Services/Contracts/IFeatureService.cs` and `src/Runtime/Core/Services/Implementations/FeatureService.cs`.
- [x] Requirement 3 (Pure C# Vertical & Stance Kinematics): Extend `src/Runtime/Scripts/Core/FirstPersonKinematics.cs` (zero `Godot` namespace dependency) with:
  - Deterministic stance transition math (`UpdateStance`) interpolating `CrouchBlend` in `[0.0f, 1.0f]` (`DefaultCrouchTransitionSpeed = 10.0f` 1/s), computing bottom-anchored capsule height (`1.70 m` <-> `1.15 m`), capsule center `Y` (`0.85 m` <-> `0.575 m`), `CameraPivot` eye height (`1.57 m` <-> `1.02 m`), `CameraPivot` forward `-Z` clearance (`-0.10 m` <-> `-0.14 m`), and active horizontal move speed (`4.0 m/s` <-> `2.0 m/s`), while enforcing `IsCrouched = true` whenever `hasCeilingObstruction` is `true` while crouched.
  - Deterministic vertical velocity integration (`ComputeVerticalVelocity`) applying `+JumpVelocity` (`4.2 m/s`) on non-echo `game_jump` press only when `isJumpingEnabled`, `isOnFloor`, and `!hasCeilingObstruction`, clamping upward velocity to `0.0f` when `isOnCeiling` is `true`, integrating downward `Gravity` (`9.8 m/s²`), clamping fall speed to `-DefaultMaxFallSpeed` (`-25.0 m/s`), and sanitizing all `NaN`/`±Infinity` inputs.
  - Pure locomotion clip selector (`SelectLocomotionAnimation`) resolving `"Jump"`, `"CrouchWalk"`, `"CrouchIdle"`, `"Walk"`, or `"Idle"`.
- [x] Requirement 4 (`EntPlayer` Dynamic Collider & Overhead Clearance Check): Update `src/Runtime/Entities/Player/EntPlayer.tscn` and `src/Runtime/Entities/Player/EntPlayerController.cs` to resize `CapsuleShape3D.Height` and `CollisionShape3D.Position.Y` (`Height * 0.5f`) in `_PhysicsProcess`, support Hold-to-Crouch by default with an optional `[Export] public bool ToggleCrouch { get; set; } = false;`, suppress jump/crouch input changes when mouse capture is released (`Escape` / focus loss), and evaluate standing headroom via `ShapeCast3D` / `CharacterBody3D.TestMove` (`Radius = 0.28 m` up to `Y = 1.70 m + 0.02 m` margin) before allowing uncrouch or crouched jump.
- [x] Requirement 5 (Full-Body Blender 5.3 Crouch & Jump Animations): Extend `helpers/blender/build_character_models.py` across both 51-bone rigs (`res/models/FemaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlFemaleBase.glb` and `res/models/MaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlMaleBase.glb`, keeping `./img/` strictly read-only and preserving **CC-BY 3.0** attribution to **Eliber** for `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`) to author and export `CrouchIdle`, `CrouchWalk`, and `Jump` NLA actions:
  - `CrouchIdle` (`0..48`, linear loop): Lowers `Hips` by `~0.52 m` with bilateral hip/knee/ankle flexion, soles grounded (`min_z >= -0.005 m`), relaxed forward-visible hands, and lowered `Neck`/`Chest` collar (`~0.92 m`) clear of the crouched `CameraPivot` (`Y = 1.02 m`, `Z = -0.14 m`, `Near = 0.04 m`).
  - `CrouchWalk` (`0..24`, linear loop): Low-hips flexed-knee bipedal crouch stride with grounded foot contacts (`min_z >= -0.005 m`) and opposing forearm balance.
  - `Jump` (`0..24`, pose/loop): Mid-air athletic knee/hip tuck (`~20°–30°`) with plantarflexed feet and balanced arms visible in downward view without torso clipping.
- [x] Requirement 6 (Untextured Crouch-Clearance Obstacle in `Lvl01Showcase`): Add an untextured `StaticBody3D` crouch-pass portal (`BlockCrouchLintel` with underside at `Y = 1.30 m`, top at `Y = 1.60 m`, supported by untextured side posts in an open room quadrant) in `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn` using existing flat `StandardMaterial3D` swatches so standing entry (`1.70 m`) is blocked, crouched entry (`1.15 m`) passes cleanly, and mid-portal stand-up is physically locked.
- [x] Requirement 7 (Strict Scope & Coding Standards Preservation): Maintain zero 3D textures (`ADR-0001`), single showcase room (`Lvl01Showcase.tscn`), untouched `./img/` SHA-256 integrity, untouched `doc/features/_Feature_Template.md`, and 100% compliance with repository C# coding standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` blocks, XML docs, and `//Do nothing` empty branches).

## 🎨 UI/UX Design & Interactions
- **Controls & Stance Feel:**
  - **`Space` (`game_jump`):** Instant upward impulse (`4.2 m/s`, `~0.90 m` apex, `~0.86 s` airtime on flat floor) when grounded with clear overhead space; horizontal yaw-aligned WASD control remains responsive while airborne.
  - **`Ctrl` / `C` (`game_crouch`):** Smooth `~0.10 s` (`10.0 1/s`) eye-line lower from `1.57 m` to `1.02 m` paired with `0.5x` cautious movement speed (`2.0 m/s`); releasing `game_crouch` smoothly restores `1.57 m` eye height as soon as overhead clearance (`>= 1.72 m`) permits.
  - **Pause / Cursor Release (`Escape`):** While `Input.MouseMode == Input.MouseModeEnum.Visible`, active jump/move inputs are ignored (gravity and ceiling-clearance invariants continue resolving safely so an airborne character still lands cleanly on the floor).
- **Camera-to-Body Spatial Clearance Matrix:**

| Stance State | `CapsuleShape3D` `(R, H)` | Collider Center `Y` | `CameraPivot` `(X, Y, Z)` | Near Plane Front `Z` | Wall Safety Margin (`R - \|Z_near\|`) | Active Speed | Skeletal Clip |
|---|---|---|---|---|---|---|---|
| **Standing Idle / Walk** | `(0.30 m, 1.70 m)` | `0.850 m` | `(0.00, 1.57, -0.10)` | `-0.14 m` | `0.16 m` | `4.0 m/s` | `Idle` / `Walk` |
| **Crouched Idle / Walk** | `(0.30 m, 1.15 m)` | `0.575 m` | `(0.00, 1.02, -0.14)` | `-0.18 m` | `0.12 m` | `2.0 m/s` | `CrouchIdle` / `CrouchWalk` |
| **Airborne / Jumping** | Active stance `(0.30 m, 1.70/1.15 m)` | `0.850 / 0.575 m` | Interpolated stance `(0, Y, Z)` | `-0.14 / -0.18 m` | `>= 0.12 m` | `4.0 / 2.0 m/s` | `Jump` |

- **HUD Compatibility:** `UiCrosshair` (`32x32` bottom/right reticle on `SysMainGameWindow/UILayer`) remains locked to the optical center across standing, crouching, and airborne states with zero additional HUD bars or stamina meters.

## 💻 Technical Details
- **Input & Feature Toggle Layer (`src/Runtime/Core/`):**
  - `src/Runtime/project.godot` & `src/Runtime/Core/InputActions.cs`: Add `GameJump` (`"game_jump"`, `Key.Space`) and `GameCrouch` (`"game_crouch"`, `Key.Ctrl`, `Key.C`).
  - `src/Runtime/Core/Services/Contracts/IFeatureService.cs`, `src/Runtime/Core/Services/Implementations/FeatureConfig.cs`, `src/Runtime/Core/Services/Implementations/FeatureService.cs`, and `src/Runtime/FeatureConfig.tres`: Add `EnableJumping` (`IsJumpingEnabled`) and `EnableCrouching` (`IsCrouchingEnabled`), both defaulting to `true`.
- **Pure C# Kinematics (`src/Runtime/Scripts/Core/FirstPersonKinematics.cs`):**
  - Constants: `StandingCapsuleHeight = 1.70f`, `CrouchCapsuleHeight = 1.15f`, `StandingEyeHeight = 1.57f`, `CrouchEyeHeight = 1.02f`, `StandingCameraForwardOffset = -0.10f`, `CrouchCameraForwardOffset = -0.14f`, `DefaultCrouchWalkSpeed = 2.0f`, `DefaultCrouchTransitionSpeed = 10.0f`, `DefaultJumpVelocity = 4.2f`, `DefaultGravity = 9.8f`, `DefaultMaxFallSpeed = 25.0f`.
  - Readonly struct `StanceState`: Encapsulates `IsCrouched`, `CrouchBlend`, `CapsuleHeight`, `CapsuleCenterY`, `EyeHeight`, `CameraForwardOffset`, and `ActiveMoveSpeed`.
  - `UpdateStance(...)`, `ComputeVerticalVelocity(...)`, and `SelectLocomotionAnimation(...)` implemented with single `result` return variables and `float.IsFinite` guards.
- **Player Entity & Scene Updates (`src/Runtime/`):**
  - `src/Runtime/Entities/Player/EntPlayer.tscn` & `src/Runtime/Entities/Player/EntPlayerController.cs`:
    - Export tunable properties: `CrouchWalkSpeed = 2.0f`, `JumpVelocity = 4.2f`, `CrouchTransitionSpeed = 10.0f`, `ToggleCrouch = false`.
    - Cache `CollisionShape3D` and `CapsuleShape3D` references in `_Ready()`, plus an overhead clearance check (`ShapeCast3D` child or `TestMove` upward sweep of `0.57 m` when crouched) excluding `this` (`EntPlayer`).
    - Configure linear looping on `Idle`, `Walk`, `CrouchIdle`, `CrouchWalk`, and `Jump` (or clamp/hold on `Jump` apex) in `ConfigureAnimations()`.
  - `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`:
    - Add untextured `StaticBody3D` crouch gate (`BlockCrouchLintel` at underside `Y = 1.30 m` + supporting side posts) outside the `(0, 0, 3.5)` spawn sightline, preserving `BlockLowStep` (`top Y = 0.50 m`) as the jump-up test platform.
- **Blender 5.3 Asset Pipeline (`helpers/blender/adapt_eliber_female_base.py`):**
  - Extend `_build_animations(...)` with `CrouchIdle` (`0..48`), `CrouchWalk` (`0..24`), and `Jump` (`0..24`) NLA tracks, asserting programmatic ground non-penetration (`min_z >= -0.005 m` on `CrouchIdle` and `CrouchWalk`) and neck-collar clearance below the crouched camera near plane before writing `res/models/FemaleBaseMesh.blend` and `src/Runtime/assets/models/MdlFemaleBase.glb`.

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release`):**
  - Extend `src/Runtime.Tests/FirstPersonKinematicsTests.cs` to verify:
    - Grounded jump impulse (`ComputeVerticalVelocity` returns `+4.2f` when `isOnFloor && jumpJustPressed && isJumpingEnabled && !hasCeilingObstruction`), airborne double-jump rejection (`!isOnFloor`), disabled feature flag rejection (`!isJumpingEnabled`), ceiling-hit upward velocity zeroing (`isOnCeiling` clamps `Velocity.Y > 0` to `0.0f`), terminal fall speed clamping (`-25.0f`), and `NaN`/`±Infinity` recovery across all parameters.
    - Stance transitions (`UpdateStance`) for Hold and Toggle modes, exact endpoint interpolation at `CrouchBlend == 0.0f` (`Height = 1.70f`, `CenterY = 0.85f`, `EyeY = 1.57f`, `Speed = 4.0f`) and `CrouchBlend == 1.0f` (`Height = 1.15f`, `CenterY = 0.575f`, `EyeY = 1.02f`, `Speed = 2.0f`), overhead obstruction stand-up lock (`hasCeilingObstruction == true` keeps `IsCrouched == true` after button release), and `NaN`/`±Infinity`/negative `delta` safety.
    - Truth-table coverage for `SelectLocomotionAnimation(isOnFloor, isCrouched, isMoving)` across all 8 boolean combinations.
  - Extend `src/Runtime.Tests/CoreServicesTests.cs` to verify `IFeatureService.IsJumpingEnabled` and `IFeatureService.IsCrouchingEnabled` defaults (`true`) and `FeatureFlags` dictionary keys.
- **Blender 5.3 Asset & Animation Verification:**
  - Regenerate `res/models/FemaleBaseMesh.blend` and `src/Runtime/assets/models/MdlFemaleBase.glb` via `helpers/blender/adapt_eliber_female_base.py` and verify in `helpers/e2e/checks/check_r2_blender.py` that all 5 animation clips (`Idle`, `Walk`, `CrouchIdle`, `CrouchWalk`, `Jump`) export cleanly with zero unweighted vertices, zero textures, and zero ground penetration.
- **Godot Build, Export & 4-Tier E2E Runtime Verification (`helpers/build.bat` & `helpers/e2e/run_e2e.py`):**
  - Verify `dotnet build src\Runtime.sln -c Debug` and `ExportRelease` succeed with `0` warnings and `0` errors, and `helpers/build.bat` exports `bin/CI_Build/BodyFPS.exe` cleanly.
  - Extend `helpers/e2e/godot/e2e_probe.gd` and Tiers 1–4 (`helpers/e2e/tiers/tier1_features.py`, `helpers/e2e/tiers/tier2_boundaries.py`, `helpers/e2e/tiers/tier3_combinations.py`, `helpers/e2e/tiers/tier4_scenarios.py`) to verify:
    - Vertical jump apex (`> 0.65 m`), landing recovery to `Y = 0.00 m`, and successful jump-up onto `BlockLowStep` (`Y = 0.50 m`).
    - Standing collision block against `BlockCrouchLintel` (`Y = 1.30 m`), successful crouched pass-through (`EyeHeight ~1.02 m`), forced crouch retention while underneath `BlockCrouchLintel` after releasing `game_crouch`, and automatic stand-up once clear.
    - Perimeter `4.0 m` wall containment even when jumping from `BlockLowStep` or into corners, plus downward `-75°` crouched and mid-jump screenshots confirming visible bent limbs/feet and zero head/chest clipping.

## 🔗 Related Resources
- [Full-Body FPS Showcase Concept Document](../../10%20Concept.md)
- [Technical Concept](../../20%20Technical%20Concept.md)
- [Asset Pipeline (`adapt_eliber_female_base.py` & `.glb` Export)](../../30%20Asset%20Pipeline.md)
- [Game Objects & Showcase Obstacles](../../43%20Game%20Objects.md)
- [Key Bindings & Input Architecture](../../57%20Key%20Bindings.md)
- [Game Scene Setup & Camera Clearance Geometry](../../71%20Game%20Scene%20Setup.md)
- [Feature Toggles (`IFeatureService` & `FeatureConfig.tres`)](../../91%20Feature%20Toggles.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [Implemented Baseline: Full-Body First-Person Showcase](./2026-12-04_FullBodyFpsShowcase.md)
- [Implemented Baseline: Center-Screen First-Person Crosshair](./2026-12-04_CenterScreenCrosshair.md)
