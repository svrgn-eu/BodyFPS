# First-Person Sprinting Locomotion

* **Status:** Implemented
* **Created:** 2026-12-08
* **Updated:** 2026-12-11
* **Requirements:** SPR-1 through SPR-8 (Centralized `game_sprint` Input, `IFeatureService` Toggle, Pure C# Sprint/Stance/FOV Kinematics, Dual-Rig `Run` Animation Activation & Near-Plane Clearance Gate, Sprint-Jump Momentum & 4-Tier E2E Verification)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Verification:** Live sprint speed (`6.50 m/s`), `84.0°` FOV, and `Run` clip phase are exposed in the `F3` technical proof telemetry HUD (`UiShowcaseOverlay`) added in [`2026-12-10_GitHubShowcaseReadiness.md`](./2026-12-10_GitHubShowcaseReadiness.md).

## 📖 Overview
Extend the `BodyFPS` full-body first-person capability showcase with responsive, biomechanically grounded **sprinting** (`game_sprint`) across pure C# kinematics (`src/Runtime/Scripts/Core/FirstPersonKinematics.cs`), `CharacterBody3D` locomotion (`src/Runtime/Entities/Player/EntPlayerController.cs`), eye-level `CameraPivot` forward-lean clearance, and the shared 51-bone `MdlFemaleBase.glb` (`1.70 m`) and `MdlMaleBase.glb` (`1.85 m`) character rigs.

Empirical inspection of the baseline (`v0.1.1+1000`) confirmed that the asset layer already embedded half of the sprinting foundation, while the runtime input and kinematics layers did not yet activate it:
1. **Embedded `Run` Animation on Both Rigs:** `helpers/blender/build_character_models.py` synthesizes and exports a grounded 16-frame (`0.67 s` at `24 FPS`) `"Run"` NLA cycle—complete with `-8.5°` combined `Spine`/`Chest` athletic forward lean, `±32°` upper-arm pump, `-56°..-72°` flexed forearms, `1.35x` finger curl, and high-knee stride—into both `src/Runtime/assets/models/MdlFemaleBase.glb` and `src/Runtime/assets/models/MdlMaleBase.glb`.
2. **Wired Runtime Kinematics & Verified Forward-Lean Near-Plane Clearance:** `FirstPersonKinematics` (`SprintState`, `CanSprintInDirection`, `ShouldSprintCancelToggleCrouch`, `UpdateSprint`, `ComputeAnimationSpeedScale`, and `ResolveStanceLocomotionAnimation`), `InputActions.GameSprint` (`game_sprint`), `IFeatureService.IsSprintingEnabled` (`EnableSprinting`), `EntPlayerController` zero-allocation `StringName` caching, and `_eval_body_clearance(...)` (`cam_dist >= 0.065 m`) across all frames of `"Run"` (`0..16`) are now wired end-to-end.

This specification wires full-body sprinting end-to-end while enforcing strict pure-forward gait gating (`W` / `Up` only), crouch and low-ceiling mutual exclusion, smooth `+4.0°` first-person FOV speed feedback (`80.0° -> 84.0°`), airborne sprint-jump momentum conservation, zero per-tick `StringName` interop allocations, and zero head/collar near-plane clipping across `[-85°, +85°]` pitch on both playable character variants.

## 🎯 Goals & Use Cases
- **Goal 1 (Pure-Forward Sprinting & Smooth Speed/FOV Envelope):** Increase pure-forward (`W` / `Up`) standing speed from `4.0 m/s` (`DefaultWalkSpeed`) to `6.5 m/s` (`DefaultSprintSpeed`, `1.625x`) via a smooth `SprintBlend` (`[0.0f, 1.0f]` at `10.0 1/s`) paired with subtle first-person `Camera3D.Fov` widening (`80.0° -> 84.0°`) for tactile velocity feedback without HUD meters or post-processing shaders, while keeping diagonal (`W+A`, `W+D`), lateral (`A`, `D`), and backward (`S`) movement at controlled `4.0 m/s` walking speed.
- **Goal 2 (Dual-Rig `Run` Animation Activation & Unclipped Forward-Lean Framing):** Drive the embedded `"Run"` animation across both `MdlFemaleBase.glb` (`1.70 m`) and `MdlMaleBase.glb` (`1.85 m`), shifting `CameraPivot` slightly forward (`Z = -0.10 m -> -0.12 m`) and subtly downward (`-0.015 m` athletic dip) in lockstep with `"Run"`'s `-8.5°` thoracic lean while enforcing programmatic `cam_dist >= 0.065 m` Blender clearance assertions so downward pitch (`-85°`) never clips the neck collar or clavicles.
- **Goal 3 (Deterministic Stance Priority, Ceiling Safety & Sprint-Jump Momentum):** Enforce clean mutual exclusion between crouching (`2.0 m/s`) and sprinting (`6.5 m/s`), guarantee sprinting stays strictly locked out whenever overhead clearance (`< 1.72 m` Female / `< 1.87 m` Male) traps the player under `BlockCrouchLintel` (`Y = 1.30 m`), and preserve horizontal sprint speed across grounded `game_jump` launches.
- **Goal 4 (Centralized Input, Feature Toggle & Zero-Godot Pure C# Testability):** Route sprint input exclusively through `Core.InputActions.GameSprint` (`game_sprint`), gate behavior behind `IFeatureService.IsSprintingEnabled` (`EnableSprinting = true` in `src/Runtime/FeatureConfig.tres`), cache `StringName` animation identifiers to eliminate per-tick interop allocations, and house all sprint state/blending math in pure C# `Scripts.Core.FirstPersonKinematics` for fast headless `MSTest` verification.
- **Use Case A (Brisk Forward Room Traversal & Peripheral Arm-Pump Presence):** Holding `Shift` (`game_sprint`) while pressing `W` accelerates `EntPlayer` smoothly to `6.5 m/s` across `Lvl01Showcase` (`20 m x 20 m`), widening `Camera3D.Fov` smoothly from `80.0°` to `84.0°`, transitioning `AnimationPlayer` (`0.15 s` crossfade) into `"Run"`, and revealing rhythmic pumping forearms/fists at the lower peripheral edge of the viewport plus driving thighs, knees, and grounded footfalls when pitching downward (`-45°` to `-85°`). Blending in `A` or `D` transitions smoothly back to `4.0 m/s` walking so sagittal `"Run"` footwork never skates diagonally.
- **Use Case B (Crouch & Overhead Lintel Safety Interlock):** Entering `BlockCrouchLintel` (`underside Y = 1.30 m`) while holding `Ctrl` (`game_crouch`) and pressing `Shift` (`game_sprint`) keeps the character safely crouched at `2.0 m/s`. If `ToggleCrouch` is enabled in open space (`>= 1.72 m` / `1.87 m` clear headroom), initiating forward sprint automatically stands the character up and transitions into `"Run"`; underneath `BlockCrouchLintel`, `hasCeilingObstruction == true` blocks uncrouching and suppresses sprinting until clear.
- **Use Case C (Athletic Sprint-Jump Across Showcase Obstacles):** Sprinting at `6.5 m/s` toward `BlockLowStep` (`top Y = 0.50 m`) and pressing `Space` (`game_jump`) launches the player upward (`4.2 m/s`) while conserving `6.5 m/s` horizontal momentum (`~5.6 m` flat-ground horizontal arc vs. `~3.4 m` walking jump), transitioning cleanly into `"Jump"` mid-air and resuming `"Run"` upon landing if `Shift + W` remain held.
- **Use Case D (Seamless Mid-Sprint Pause & Female/Male Character Swap):** Pressing `Escape` while sprinting opens `ScrPauseMenu`, freezes `Lvl01Showcase`, and suspends input; toggling `"Character: Female"` <-> `"Character: Male"` snaps eye height (`1.57 m` <-> `1.72 m` baseline) and transfers normalized `"Run"` animation phase across the shared 51-bone rig with zero frame hitch or head clipping on resume.

## 👥 Target Audience / User Roles
- **Showcase Players & Technical Evaluators:** Evaluating high-tempo full-body first-person locomotion, downward limb and shadow continuity at run speed, obstacle traversal, and dual-rig (`Female` / `Male`) parity inside `Lvl01Showcase`.
- **Gameplay, Physics & Animation Engineers:** Composing sprinting cleanly with existing stance (`Jumping & Crouching`), character-variant (`Character Model Selection`), and proposed upper-body (`First-Person Held Weapons`, `Natural Mesh Animations`) layers.

## ⚙️ Functional Requirements
- [x] **Requirement 1 (SPR-1 — Centralized `InputMap` Action):** Register `game_sprint` (default physical `Key.Shift`, deadzone `0.2`) in `src/Runtime/project.godot` (`[input]`) and `src/Runtime/Core/InputActions.cs` (`public static readonly StringName GameSprint = new StringName("game_sprint");` inside `InputActions.EnsureRegistered()`), polling zero raw `Godot.Key` constants in gameplay scripts.
- [x] **Requirement 2 (SPR-2 — `IFeatureService` & `FeatureConfig` Gate):** Add `[Export] public bool EnableSprinting { get; set; } = true;` under `[ExportGroup("Gameplay Mechanics")]` in `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` and `src/Runtime/FeatureConfig.tres`, and expose a cached `bool IsSprintingEnabled { get; }` property (plus `"EnableSprinting"` dictionary flag) on `src/Runtime/Core/Services/Contracts/IFeatureService.cs` and `src/Runtime/Core/Services/Implementations/FeatureService.cs`.
- [x] **Requirement 3 (SPR-3 — Pure C# Sprint State, Pure-Forward Gating & Stance Priority in `Scripts.Core`):** Extend `src/Runtime/Scripts/Core/FirstPersonKinematics.cs` (zero `using Godot;` dependency) with a readonly `SprintState` struct and `UpdateSprint(...)` evaluator enforcing:
  - **Pure-Forward Direction Requirement:** Sprinting activates only when `isSprintingEnabled == true`, normalized movement direction satisfies `normForward >= DefaultSprintMinForwardInput` (`0.95f`, admitting pure forward `W` / `Up` at `normForward = 1.00f` while rejecting diagonal `W+A` / `W+D` at `0.7071f`, pure lateral strafe `A`/`D` at `0.00f`, backward `S` at `< 0.00f`, and stationary standing), and horizontal movement is unobstructed.
  - **Hold-to-Sprint Default & Optional Toggle Mode:** Default to Hold-to-Sprint (`toggleSprint == false`) with optional Toggle-Sprint (`toggleSprint == true`), automatically resetting `IsSprintLatched = false` whenever normalized forward direction drops below `DefaultSprintMinForwardInput` (`0.95f`), crouch engages, `isSprintingEnabled` is `false`, or cursor capture is lost.
  - **Crouch & Ceiling Mutual Exclusion:** Active hold-crouch (`crouchHeld && !toggleCrouch`), unresolved crouch blend under ceiling obstruction (`hasCeilingObstruction && (isCrouched || crouchBlend > 0.0f)`), or explicit crouch toggle press immediately suppresses sprinting (`IsSprinting = false`, `2.0 m/s`). Conversely, when `toggleCrouch == true`, pressing/holding `game_sprint` with pure-forward input and `!hasCeilingObstruction` requests automatic stand-up (`ShouldCancelToggleCrouch = true`) and transitions into sprinting once standing.
  - **Smooth Kinematic & FOV Interpolation:** Interpolate `SprintBlend` in `[0.0f, 1.0f]` at `DefaultSprintTransitionSpeed = 10.0f` (`1/s`), computing active horizontal target speed (`4.0 m/s <-> 6.5 m/s`, composed cleanly with `CrouchBlend`), `CameraPivot` eye height (`StandingEyeHeight` <-> `StandingEyeHeight - 0.015 m` athletic dip), `CameraPivot` forward `-Z` clearance (`-0.10 m <-> -0.12 m`), and `Camera3D.Fov` (`80.0° <-> 84.0°`), sanitizing all `NaN` / `±Infinity` inputs.
- [x] **Requirement 4 (SPR-4 — Sprint-Jump Airborne Momentum Conservation):** Preserve active sprint state and horizontal speed envelope (`6.5 m/s`) across grounded `game_jump` takeoff while `sprintHeld` (or latched toggle) and forward input continue in mid-air; smoothly decay `SprintBlend` toward `WalkSpeed` (`4.0 m/s`) if forward input or sprint input is released while airborne or upon landing into crouch.
- [x] **Requirement 5 (SPR-5 — Dual-Rig `Run` Clip Selection, `SpeedScale` Coupling & Zero-Allocation `StringName` Caching):**
  - Extend `FirstPersonKinematics.ResolveStanceLocomotionAnimation(...)` (preserving backward-compatible 6-argument overload alongside `bool isSprinting`) to return `FirstPersonKinematics.RunAnimationName` (`"Run"`) whenever `isOnFloor && !isCrouched && isSprinting && FirstPersonKinematics.IsMoving(velocityX, velocityZ)` and pure-forward input is active, scaling `AnimationPlayer.SpeedScale` to `Math.Clamp(planarSpeed / sprintSpeed, 0.85f, 1.15f)` during `"Run"` (`1.0f` for all other clips).
  - Pre-allocate `static readonly StringName` constants for all 9 locomotion clips (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`) and cache `_lastRequestedAnimation` in `src/Runtime/Entities/Player/EntPlayerController.cs` so `_PhysicsProcess` allocates **zero** transient `StringName` wrappers per tick (resolving `[MAJ-02]` on the locomotion path).
- [x] **Requirement 6 (SPR-6 — `EntPlayerController` Exports, Focus/Pause Reset & Character Swap Continuity):**
  - Expose `[Export] public float SprintSpeed { get; set; } = FirstPersonKinematics.DefaultSprintSpeed;` (`6.5f`), `[Export] public float SprintTransitionSpeed { get; set; } = FirstPersonKinematics.DefaultSprintTransitionSpeed;` (`10.0f`), `[Export] public float BaseFovDegrees { get; set; } = FirstPersonKinematics.DefaultBaseFovDegrees;` (`80.0f`), `[Export] public float SprintFovOffsetDegrees { get; set; } = FirstPersonKinematics.DefaultSprintFovOffsetDegrees;` (`4.0f`), and `[Export] public bool ToggleSprint { get; set; } = false;` on `EntPlayerController` (`src/Runtime/Entities/Player/EntPlayer.tscn` & `src/Runtime/Entities/Player/EntPlayerController.cs`).
  - Clear buffered sprint presses and toggle-sprint latches whenever mouse capture is released (`Escape` modal pause or `NotificationApplicationFocusOut`).
  - Preserve normalized `"Run"` playback phase via `FirstPersonKinematics.ComputeTransferredAnimationTime(...)` when switching between `Female` and `Male` in `ScrPauseMenu`.
- [x] **Requirement 7 (SPR-7 — Programmatic Blender 5.3 `Run` Near-Plane & Ground Clearance Gate):** Update `helpers/blender/build_character_models.py` to evaluate `_eval_body_clearance(body_obj, sprint_cam_pt)` across every frame of `"Run"` (`0..16`) for both `Female` (`sprint_cam_pt = (0.0, 0.12, 1.555)`, verified `min_z = +0.0195 m`, `min_cam_dist = 0.1222 m`) and `Male` (`sprint_cam_pt = (0.0, 0.12, 1.705)`, verified `min_z = +0.0192 m`, `min_cam_dist = 0.0841 m`), asserting `min_z >= -0.005 m` and `cam_dist >= 0.065 m` (`> 0.04 m` camera near plane + `0.025 m` safety cushion).
- [x] **Requirement 8 (SPR-8 — Explicit Out-of-Scope Boundaries & Repository Standards Compliance):**
  - **Explicitly Out of Scope:** Stamina depletion/regeneration timers, HUD stamina bars or speedometers (`UiCrosshair` remains the sole HUD widget per `ADR-0002`), breathing/footstep audio assets, screen-space speed-lines or radial motion-blur shaders, crouch-sliding / tactical diving / wall-running, diagonal (`W+A`/`W+D`), lateral (`A`/`D`), or backward (`S`) sprinting, and additional levels beyond `Lvl01Showcase.tscn`.
  - **Standards Preservation:** Maintain zero 3D textures (`ADR-0001`), untouched `./img/` SHA-256 baseline, untouched `doc/features/_Feature_Template.md`, and 100% adherence to C# coding standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, inner `#region` wrappers, XML docs, and `//Do nothing` empty branches).

## 🎨 UI/UX Design & Interactions

### 1. Locomotion Envelope & First-Person Camera Clearance Matrix
All local coordinates are expressed in `EntPlayer` metric space (`+X` right, `+Y` up, `-Z` forward) with `CapsuleShape3D.Radius = 0.30 m` and `Camera3D.Near = 0.04 m`:

| Locomotion State | Rig Variant | `CapsuleShape3D` `(R, H)` | `CameraPivot` `(X, Y, Z)` | Near Plane Front `Z` | Wall Margin (`R - \|Z_near\|`) | `Camera3D.Fov` | Active Speed | Skeletal Clip |
|---|---|---|---|---|---|---|---|---|
| **Standing Idle / Walk** | `Female` / `Male` | `(0.30, 1.70 / 1.85 m)` | `(0, 1.570 / 1.720, -0.10)` | `-0.14 m` | `0.16 m` | `80.0°` | `4.0 m/s` | `Idle` / `Walk` / `WalkBack` / `Strafe*` |
| **Standing Sprint (`Shift + W`)** | `Female` / `Male` | `(0.30, 1.70 / 1.85 m)` | `(0, 1.555 / 1.705, -0.12)` | `-0.16 m` | `0.14 m` | `84.0°` | `6.5 m/s` | `Run` (`0.67 s` cycle) |
| **Crouched Idle / Walk** | `Female` / `Male` | `(0.30, 1.15 / 1.22 m)` | `(0, 1.020 / 1.140, -0.14)` | `-0.18 m` | `0.12 m` | `80.0°` | `2.0 m/s` | `CrouchIdle` / `CrouchWalk` |
| **Airborne Sprint-Jump** | `Female` / `Male` | `(0.30, 1.70 / 1.85 m)` | `(0, 1.555 / 1.705, -0.12)` | `-0.16 m` | `0.14 m` | `84.0°` | `6.5 m/s` | `Jump` |

### 2. Stance & Sprinting Locomotion State Machine

```mermaid
stateDiagram-v2
    [*] --> StandingIdle
    StandingIdle --> DirectionalWalk : Move Input > 0
    DirectionalWalk --> StandingIdle : Planar Speed < 0.15 m/s
    DirectionalWalk --> Sprinting : Hold Shift (game_sprint) + Pure Forward (normForward >= 0.95) & !Crouched
    StandingIdle --> Sprinting : Hold Shift + Pure Forward W (normForward >= 0.95)
    Sprinting --> DirectionalWalk : Release Shift / Strafe or Diagonal Input (normForward < 0.95)
    Sprinting --> StandingIdle : Stop Input
    StandingIdle --> Crouched : Ctrl / C (game_crouch)
    DirectionalWalk --> Crouched : Ctrl / C (game_crouch)
    Sprinting --> Crouched : Hold/Press Ctrl or C (Cancels Sprint -> 2.0 m/s)
    Crouched --> Sprinting : ToggleCrouch Only -> Shift + W & Clear Headroom
    Crouched --> StandingIdle : Release Crouch & Clear Headroom
    StandingIdle --> AirborneJump : Space (game_jump)
    DirectionalWalk --> AirborneJump : Space (4.0 m/s arc)
    Sprinting --> AirborneSprintJump : Space (6.5 m/s momentum conserved)
    AirborneJump --> StandingIdle : Land on Floor
    AirborneSprintJump --> Sprinting : Land w/ Shift + Forward Held
    AirborneSprintJump --> DirectionalWalk : Land w/ Sprint Released
```

### 3. Input Controls, Ergonomics & HUD Interaction

| `InputActions` Constant | `InputMap` Action | Default Binding | Deadzone | Sprinting Behavior |
|---|---|---|---|---|
| `InputActions.GameSprint` | `game_sprint` | `Shift` (`4194325`) | `0.2` | Hold-to-sprint (default; optional `ToggleSprint`) for pure-forward sprinting at `6.5 m/s` (`FOV 80.0° -> 84.0°`) |
| `InputActions.GameMoveForward` | `game_move_forward` | `W`, `Up` | `0.2` | Pure-forward drive required (`normForward >= 0.95`, no `A`/`D` strafe) to engage or sustain sprinting |
| `InputActions.GameCrouch` | `game_crouch` | `Ctrl`, `C` | `0.2` | Immediate priority cancel on active sprint; enforces `2.0 m/s` crouched speed |
| `InputActions.GameJump` | `game_jump` | `Space` | `0.2` | Launches `4.2 m/s` vertical jump while preserving active `6.5 m/s` horizontal sprint velocity |
| `InputActions.UiPauseMenuToggle` | `ui_pause_menu_toggle` | `Escape` | `0.2` | Opens `ScrPauseMenu`, freezes physics, and clears buffered/latched sprint input |

- **Pure-Forward Gait Discipline:** Pressing `Shift + W` (`rightInput = 0`, `forwardInput = +1`, `normForward = 1.00 >= 0.95`) engages `6.5 m/s` sprinting and the sagittal `"Run"` animation. Adding lateral strafe (`Shift + W + D` or `Shift + W + A`, `normForward = 0.7071 < 0.95`) smoothly transitions `SprintBlend` back toward `4.0 m/s` normalized diagonal walking so the sagittal `"Run"` cycle never exhibits sideways foot-skating.
- **Wall-Stop Deceleration Feedback:** If the player sprints head-on into `WallNorth` or `BlockChestPlatform` so actual post-`MoveAndSlide()` horizontal speed collapses near `0.0 m/s` (`!FirstPersonKinematics.IsMoving(Velocity.X, Velocity.Z)`), `Camera3D.Fov` (`84.0° -> 80.0°`) and `AnimationPlayer` (`"Run" -> "Idle"`) settle smoothly back to rest rather than running in place with widened FOV against a solid wall.
- **HUD Compatibility (`UiCrosshair`):** `UiCrosshair` (`32x32` `IcnCrosshair.png` on `SysMainGameWindow/UILayer`) remains locked to exact optical center across `80.0°` and `84.0°` FOV with zero dynamic crosshair bloom, stamina bars, or screen vignettes.

## 💻 Technical Details

### 1. Input & Feature Toggle Layer (`src/Runtime/Core/`)
- `src/Runtime/project.godot` & `src/Runtime/Core/InputActions.cs`:
  - Added `public static readonly StringName GameSprint = new StringName("game_sprint");` and registered `InputActions.RegisterKeyActionIfMissing(InputActions.GameSprint, false, Key.Shift);` inside `EnsureRegistered()`.
- `src/Runtime/Core/Services/Contracts/IFeatureService.cs`, `src/Runtime/Core/Services/Implementations/FeatureConfig.cs`, `src/Runtime/Core/Services/Implementations/FeatureService.cs`, and `src/Runtime/FeatureConfig.tres`:
  - Added `[ExportGroup("Gameplay Mechanics")] [Export] public bool EnableSprinting { get; set; } = true;` on `FeatureConfig` (`EnableSprinting = true` in `FeatureConfig.tres`) and cached `bool IsSprintingEnabled { get; }` on `IFeatureService` / `FeatureService`.

### 2. Pure C# Sprint Kinematics (`src/Runtime/Scripts/Core/FirstPersonKinematics.cs`)
All sprint state transitions, speed blending, camera offsets, and FOV math reside inside `namespace Scripts.Core` with **zero `using Godot;` dependency**:
- **Constants:**
  - `DefaultSprintSpeed = 6.5f` (`m/s`)
  - `DefaultSprintTransitionSpeed = 10.0f` (`1/s`)
  - `DefaultSprintMinForwardInput = 0.95f` (pure-forward normalized direction threshold: admits `W` at `1.00f`, rejects diagonal `W+A`/`W+D` at `0.7071f` and lateral/backward axes)
  - `SprintCameraForwardOffset = -0.12f` (`m`, vs. `-0.10f` standing walk and `-0.14f` crouched)
  - `DefaultSprintEyeHeightDrop = 0.015f` (`m`, subtle athletic posture drop matching `"Run"` spine lean)
  - `DefaultBaseFovDegrees = 80.0f`, `DefaultSprintFovOffsetDegrees = 4.0f`, `MinAllowedFovDegrees = 60.0f`, `MaxAllowedFovDegrees = 110.0f`
- **Readonly Struct `SprintState`:**
  - Properties: `IsSprinting` (`bool`), `IsSprintLatched` (`bool`), `ShouldCancelToggleCrouch` (`bool`), `SprintBlend` (`float` in `[0.0f, 1.0f]`), `ActiveMoveSpeed` (`float`), `EyeHeight` (`float`), `CameraForwardOffset` (`float`), `CameraFovDegrees` (`float`), and `AnimationSpeedScale` (`float`).
  - Wrapped in `#region Construction` / `#region SprintState` per repository C# coding standards (`[MIN-03]`).
- **Pure Evaluators:**
  - `CanSprintInDirection(float rightInput, float forwardInput, float minForwardNormalized = DefaultSprintMinForwardInput)`: Normalizes `(rightInput, forwardInput)` overflow-safely and checks `normForward >= minForwardNormalized`.
  - `ShouldSprintCancelToggleCrouch(...)`: Evaluates whether forward sprint input in `ToggleCrouch` mode with clear standing headroom clears toggled crouch.
  - `UpdateSprint(...)`: Evaluates hold/toggle input, crouch/ceiling suppression, wall-stop FOV decay (`isActuallyMoving` / `isOnFloor`), and exact endpoint interpolation (`InterpolateExact`) for speed, eye height, camera `-Z` offset, and clamped FOV, using a single `result` variable and `float.IsFinite` guards on every parameter.
  - `ComputeAnimationSpeedScale(string? animationName, float velocityX, float velocityZ, float sprintSpeed = DefaultSprintSpeed)`: Clamps `planarSpeed / sprintSpeed` to `[0.85f, 1.15f]` during `"Run"` (`1.0f` for all other clips).
  - `ResolveStanceLocomotionAnimation(...)`: Selects `"Run"` when grounded, uncrouched, actively moving, and `isSprinting == true` with pure-forward input, preserving both 6-argument and 7-argument overloads for 100% source and binary compatibility.

### 3. `EntPlayerController` Integration & Cross-Feature Compatibility (`src/Runtime/Entities/Player/`)
- **Physics Tick Ordering (`_PhysicsProcess` in `src/Runtime/Entities/Player/EntPlayerController.cs`):**
  1. Sample `moveInput` (`Input.GetVector`), `jumpHeldNow`, `crouchHeldNow`, and `sprintHeldNow` (`Input.IsActionPressed(InputActions.GameSprint)`) while mouse capture is active (`SyncMouseCaptureState()`).
  2. Evaluate `HasStandingOverheadObstruction(activeProfile)`.
  3. If `ShouldSprintCancelToggleCrouch(...)` is `true`, clear `this._isCrouched = false` before stepping `FirstPersonKinematics.UpdateStance(...)`.
  4. Step `FirstPersonKinematics.UpdateSprint(...)` using the resolved `StanceState`, previous horizontal velocity / floor state, and exported tuning properties; apply `EyeHeight`, `CameraForwardOffset`, and `this._camera.Fov = sprintState.CameraFovDegrees`.
  5. Compute horizontal XZ velocity (`ComputeHorizontalVelocity` at `sprintState.ActiveMoveSpeed`), vertical Y velocity (`ComputeVerticalVelocity`), and execute `MoveAndSlide()`.
  6. Resolve and play the target locomotion clip using cached `static readonly StringName` constants (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`) and apply `this._animationPlayer.SpeedScale`.
- **Downstream Compatibility with In-Review Features:**
  - *`First-Person Held Weapons & Staged Readiness Hold` (`2026-12-05_FirstPersonStagedWeapons.md`):* Exposing `public bool IsSprinting { get; }` and `public float SprintBlend { get; }` on `EntPlayerController` allows the weapon controller to automatically lower `HighReady` / cancel `AimDownSights` into `LowReady` patrol cant during sprinting, while holding `game_weapon_aim` (`RMB`) suppresses sprinting.
  - *`Natural Mesh Animations & Procedural Hand Augmentation` (`2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md`):* At `6.5 m/s` (`> 2.8 m/s` slow-approach threshold), passive tactile wall-touch IK automatically yields `100%` to `"Run"`'s natural athletic arm pump.

### 4. Blender 5.3 Dual-Rig `Run` Clearance Verification (`helpers/blender/build_character_models.py`)
- In `_build_animations(...)` (`helpers/blender/build_character_models.py`), `sprint_eye_z = standing_eye_z - 0.015` (`1.555 m` Female / `1.705 m` Male) and `sprint_cam_pt = mathutils.Vector((0.0, 0.12, sprint_eye_z))` (`+Y` forward in Blender -> `-Z = -0.12 m` in Godot) are evaluated across every frame `0..16` of `"Run"`, asserting `f_min_z >= -0.005` and `f_cam_d >= 0.065` across both `res/models/FemaleBaseMesh.blend` and `res/models/MaleBaseMesh.blend`.

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release`):**
  - Extended `src/Runtime.Tests/FirstPersonKinematicsTests.cs` to verify:
    - **Pure-Forward Gating (`CanSprintInDirection` & `UpdateSprint`):** Pure forward (`W`, `normForward = 1.00f`) engages sprinting (`6.5 m/s`), while forward-diagonals (`W+A`, `W+D` at `normForward = 0.7071f`), stationary (`0, 0`), backward (`S`), backward-diagonals (`S+A`, `S+D`), and pure lateral strafe (`A`, `D`) reject sprinting and remain at `4.0 m/s`.
    - **Velocity Magnitude Invariant:** `ComputeHorizontalVelocity` at `6.5 m/s` with `(right = 0, forward = 1)` yields exact planar speed `6.500 m/s` (`±1e-4`), and diagonal `(right = 1, forward = 1)` after sprint disengagement yields exact `4.000 m/s`.
    - **Hold vs. Toggle Sprint Lifecycle:** Hold-to-sprint disengages immediately on key release; toggle-sprint latches on rising edge, toggles off on second press, and auto-cancels when forward input ceases, crouch engages, or capture is lost.
    - **Stance & Ceiling Interlocks:** Hold-crouch overrides sprint (`2.0 m/s`); `ToggleCrouch` uncrouches on sprint only when `hasCeilingObstruction == false` and remains locked at `2.0 m/s` when `hasCeilingObstruction == true`; disabled `isSprintingEnabled == false` clamps `SprintBlend` to `0.0f`.
    - **Exact Endpoint & Non-Finite Safety:** Exact endpoints at `SprintBlend == 0.0f` (`Speed = 4.0f`, `Fov = 80.0f`, `ForwardZ = -0.10f`) and `SprintBlend == 1.0f` (`Speed = 6.5f`, `Fov = 84.0f`, `ForwardZ = -0.12f`), airborne sprint-jump speed retention, wall-stop FOV recovery, and `NaN` / `±Infinity` / negative `delta` sanitization across every parameter.
    - **Animation Selection & SpeedScale:** `ResolveStanceLocomotionAnimation` returns `"Run"` when grounded, uncrouched, moving forward, and `isSprinting == true`; returns `"Jump"` when airborne during a sprint-jump; and returns `"CrouchWalk"` when crouched, with `ComputeAnimationSpeedScale` clamping `"Run"` playback speed to `[0.85f, 1.15f]`.
  - Extended `src/Runtime.Tests/CoreServicesTests.cs` to verify `IFeatureService.IsSprintingEnabled` default (`true`) and `IsFeatureEnabled("EnableSprinting")`.
- **Blender 5.3 Asset & Near-Plane Clearance Audit (`helpers/e2e/checks/check_r2_blender.py`):**
  - Headless Blender 5.3 verification confirming both `MdlFemaleBase.glb` and `MdlMaleBase.glb` pass `"Run"` ground non-penetration (`min_z >= -0.005 m`), sprinting camera near-plane clearance (`cam_dist >= 0.065 m`), `51/51` bone parity, `0` unweighted vertices, and `0` textures.
- **Godot Build, Export & 4-Tier E2E Runtime Verification (`helpers/build.bat` & `helpers/e2e/run_e2e.py`):**
  - `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` succeed with `0` warnings and `0` errors, and `helpers/build.bat` exports `bin/CI_Build/BodyFPS.exe` cleanly.
  - Extended `helpers/e2e/godot/e2e_probe.gd` and Tiers 1–4 (`helpers/e2e/tiers/tier1_features.py` through `helpers/e2e/tiers/tier4_scenarios.py`) verifying pure-forward sprint displacement (`> 1.4x` walk), `"Run"` clip activation, `80.0° -> 84.0° -> 80.0°` FOV envelope, diagonal/backward/strafe `4.0 m/s` cap, `BlockCrouchLintel` crouch retention, sprint-jump momentum conservation, wall-stop FOV/Idle recovery, mid-sprint `Female <-> Male` phase transfer, and `-75°` downward sprinting renders on both rigs.

## ✅ Resolved Architectural Decisions (2026-12-08)
1. **Hold-to-Sprint Default Input Mode:** **Approved.** `game_sprint` (`Shift`) defaults to **Hold-to-Sprint** (`[Export] public bool ToggleSprint { get; set; } = false;`), consistent with `ToggleCrouch = false` on `EntPlayerController`.
2. **Pure-Forward-Only Directional Envelope:** **Approved.** Sprinting engages **exclusively during pure-forward movement** (`W` / `Up`, `DefaultSprintMinForwardInput = 0.95f`). Diagonal (`W+A`, `W+D`), pure lateral (`A`, `D`), and backward (`S`) inputs do not trigger or sustain sprinting and remain at `4.0 m/s` directional walking speed.
3. **Dynamic First-Person FOV Widening (`80.0° -> 84.0°`):** **Approved.** Retain the smooth `+4.0°` `Camera3D.Fov` widen (`[Export] public float SprintFovOffsetDegrees { get; set; } = 4.0f;`) interpolated via `SprintBlend` during active forward sprinting, settling back to `80.0°` on release or head-on obstacle stop.
4. **Crouch-over-Sprint Priority & Toggle-Crouch Auto-Stand:** **Approved.** Active `Ctrl` / `C` hold (`ToggleCrouch = false`) takes strict priority over sprint (`2.0 m/s` crouched walk), whereas toggled crouch (`ToggleCrouch = true`) automatically stands into forward sprinting whenever overhead headroom (`>= 1.72 m` Female / `>= 1.87 m` Male) is unobstructed.

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Coordinate Spaces & Pure C# Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Dual Female & Male Blender 5.3 Rig & `Run` Clip](../../30%20Asset%20Pipeline.md)
- [43 Game Objects — `EntPlayer` Camera, Capsule & `Lvl01Showcase` Obstacles](../../43%20Game%20Objects.md)
- [57 Key Bindings — Centralized `InputActions` Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — Scene Hierarchy & Near-Plane Clearance Math](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig` & `IFeatureService`](../../91%20Feature%20Toggles.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Baseline Specification: Full-Body First-Person Showcase](./2026-12-04_FullBodyFpsShowcase.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](./2026-12-05_JumpingAndCrouching.md)
- [Implemented Character Variant Specification: Runtime Character Model Selection](./2026-12-07_CharacterModelSelection.md)
- [Proposed Equipment Specification: First-Person Held Weapons & Staged Readiness Hold](../FuturePotential/2026-12-05_FirstPersonStagedWeapons.md)
- [Proposed Animation Specification: Natural Mesh Animations and Hand Augmentation](../FuturePotential/2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md)
- [Runtime & Core Services Architectural Code Review](./2026-12-08_GeneralArchitecture_CodeReviewResults.md)
