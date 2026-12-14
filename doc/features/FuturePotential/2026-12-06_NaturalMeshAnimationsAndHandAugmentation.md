# Mesh Animation Overhaul for Natural Full-Body Movement & Procedural Hand Augmentation

* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)
* **Created:** 2026-12-06
* **Updated:** 2026-12-11
* **Requirements:** ANM-1 through ANM-9 (Zero-Geometry-Change 31-Bone Animation Overhaul, Multi-Harmonic Omnidirectional NLA Clips, Stationary Turn-in-Place Stepping, Coupled Spine Pitch & Momentum Inertia, Procedural FPV Hand Presence & Tactile Wall/Obstacle Touch Augmentation, Per-Hand Blending Bus & Pure C# Kinematics)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Baseline Alignment:** `v1.0.0` (`helpers/blender/build_character_models.py`) already ships the shared **51-bone** `MdlFemaleBase.glb` (`1.70 m`) and `MdlMaleBase.glb` (`1.85 m`) rigs with 9 multi-harmonic grounded NLA clips (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`) and directional runtime clip switching. Remaining `v1.1+` scope in this specification targets stationary `TurnLeft`/`TurnRight` root-yaw stepping, runtime `SkeletonModifier3D` spine-pitch/inertia coupling, `HandInspect` (`F`), and `TwoBoneIK3D` tactile wall/block palm bracing across the 51-bone dual rigs.

## 📖 Overview
Overhaul the embedded Blender 5.3 NLA skeletal animations (`MdlFemaleBase.glb`) and the Godot 4.7 runtime animation pipeline (`EntPlayerController` + `SkeletonModifier3D` + `TwoBoneIK3D`) to deliver **biomechanically natural full-body movement** and **procedural first-person hand motion augmentation**—while keeping the character's 3D mesh geometry, `HeadMesh`/`BodyMesh` topology, `MatFemaleClay` material, and 31-bone `Armature` **100% unchanged** (zero model modifications).

Empirical inspection of the current baseline identifies two animation-layer limitations:
1. **Stiff Sagittal-Only Keyframes & Binary Runtime Playback:**
   - `helpers/blender/adapt_eliber_female_base.py` (`lines 1434–1566`) authors `Idle` (`0..48`) with only **3 linear keyframes** and rigid `(0°, 0°, 0°)` leg joints, and authors `Walk` (`0..24`) with **5 coarse keyframes**, zero coronal pelvic drop (`Hips` Z-roll = `0°`), zero lateral center-of-mass transfer, and frozen clavicles (`Shoulder.L/.R` constant `∓2.0°`).
   - `src/Runtime/Entities/Player/EntPlayerController.cs` (`lines 275–288, 398–419`) switches `AnimationPlayer` binarily (`isMoving ? "Walk" : "Idle"`) at fixed `1.0x` speed and pitches `CameraPivot` (`[-85°, +85°]`) without coupling `Spine`, `Chest`, or `Neck`. Walking backward (`S`), strafing (`A`/`D`), moving diagonally, or rotating yaw in place causes visible foot skating, inverted leg trajectories, and a disconnected upper torso when looking down.
2. **Static Unaugmented Hands & Zero Environmental Tactility:**
   - Across every frame of `Idle` and `Walk` (`adapt_eliber_female_base.py`, `lines 1459–1472, 1520–1529`), `Hand.L/.R` (`(0°, ∓8°, 0°)`) and all 10 finger bones (`Thumb.L/.R` through `Pinky.L/.R`) hold completely constant static Euler angles while hanging below the `80°` horizon camera frustum.
   - Purely baked locomotion loops cannot adapt hand trajectories to brisk mouse-look inertia, sudden acceleration/braking balance, tactile proximity to `Lvl01Showcase` walls and blocks, or selective per-hand pose overrides for equipment and gestures.

This specification overhauls **only the animation and runtime skeletal-modifier layers** across two coordinated pillars:
- **Natural Full-Body Mesh Animation Suite:** Replaces the sparse linear keyframes in `_build_animations(...)` (`helpers/blender/adapt_eliber_female_base.py`) on the existing 31-bone `MdlFemaleBase.glb` rig with dense `24 FPS` multi-harmonic animations (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `TurnLeft`, `TurnRight`) featuring contrapposto weight shift, heel-to-toe roll, pelvic list, spinal counter-torsion, clavicular swing, and phase-delayed arm/wrist/finger follow-through, paired with velocity-matched runtime playback and stationary turn-in-place stepping.
- **Procedural Hand Motion & Tactile IK Augmentation (`SkeletonModifier3D` + `TwoBoneIK3D`):** Augments the base `AnimationPlayer` pose at runtime with additive wrist/finger rotational lag, subtle peripheral balance hand elevation during energetic motion/turns, physics-driven tactile palm touch/bracing (`ShapeCast3D` + `TwoBoneIK3D`) when approaching `Lvl01Showcase` walls and waist/chest obstacle blocks, and a clean per-hand override mask (`LeftHandOverrideWeight` / `RightHandOverrideWeight`) ready for held items or expressive first-person gestures.

## 🎯 Goals & Use Cases
- **Goal 1 (Organic Omnidirectional Full-Body Locomotion Without Model Changes):** Eliminate robotic linear interpolation, strafe/backpedal foot inversion, and stationary turntable foot sliding while preserving the exact existing `BodyMesh`, `HeadMesh`, `MatFemaleClay`, and 31-bone `Armature` contract of `MdlFemaleBase.glb`.
- **Goal 2 (Dynamic First-Person Hand Motion Augmentation):** Augment base locomotion clips with natural wrist/finger pendulum follow-through, mouse-look rotational sway, energetic peripheral balance framing, and expressive finger relaxation waves across the existing `Hand.L/.R` and `{Thumb,Index,Middle,Ring,Pinky}.L/.R` bones.
- **Goal 3 (Contextual Tactile Wall & Obstacle Hand Bracing):** Use lightweight forward-lateral `ShapeCast3D` queries and Godot 4.7 `TwoBoneIK3D` arm solvers so the character's free hand naturally reaches out to lightly touch/brace nearby `Lvl01Showcase` walls and waist/chest blocks without geometry penetration.
- **Goal 4 (E2E Backward Compatibility & Pure C# Testability):** Preserve `AnimationPlayer` clip names (`Idle`, `Walk`) and `CurrentAnimation` semantics expected by `helpers/e2e/godot/e2e_probe.gd`, maintain zero 3D textures (`ADR-0001`/`ADR-0002`), keep `./img/` untouched, and isolate all motion/hand-augmentation math inside pure C# (`src/Runtime/Scripts/Core/`) for deterministic `MSTest` verification.
- **Use Case A (Stationary Breathing, Weight Transfer & Turn-in-Place Pivoting):** Standing in `Lvl01Showcase` and pitching down (`-65°` to `-85°`), the player observes asynchronous chest/spine breathing, subtle hip/knee/ankle contrapposto balance with grounded soles (`Y = 0.00 m`), and softly breathing fingers. Rotating mouse yaw past `±32°` while stationary triggers a grounded `TurnLeft` / `TurnRight` foot-lift pivot step rather than sliding planted feet across the floor.
- **Use Case B (Omnidirectional WASD Gait, Speed Scaling & Momentum Lean):** Walking forward (`W`), backpedaling (`S`), strafing (`A`/`D`), or moving diagonally (`W+D`) drives direction-accurate leg/foot arcs, `±3.5°` pelvic hip-drop, counter-rotated shoulders, smooth start/stop acceleration lean, and `SpeedScale` matched to actual planar speed.
- **Use Case C (Peripheral Balance & Expressive Unarmed Hand Check):** During brisk directional reversals or fast yaw sweeps, the character's forearms and hands rise subtly into the lower periphery for natural human balance before settling back down when calm; pressing `game_hand_inspect` (`F`) smoothly raises the hands into first-person view with natural wrist pronation/supination and finger flex.
- **Use Case D (Tactile Wall & Block Surface Touch):** Approaching within arm's reach (`<= 0.52 m`) of `WallNorth`, `BlockWaistCube` (`Y = 1.45 m`), or `BlockChestPlatform` (`Y = 1.40 m`) smoothly guides the closer free hand via `TwoBoneIK3D` to place its palm lightly against the untextured surface aligned to the hit normal, automatically releasing as the player walks or turns away.

## 👥 Target Audience / User Roles
- **Showcase Evaluators & Technical Reviewers:** Assessing natural full-body first-person locomotion fidelity, foot grounding, downward torso/limb continuity, and responsive procedural hand augmentation inside `Lvl01Showcase`.
- **Gameplay & Animation Engineers:** Extending `BodyFPS` with composable locomotion states (`Jumping & Crouching`) and upper-body equipment overrides (`First-Person Held Weapons`) atop a clean `AnimationPlayer` + `SkeletonModifier3D` architecture.

## ⚙️ Functional Requirements
- [ ] **Requirement 1 (ANM-1 — Zero-Model-Change Preservation Contract):** Preserve `BodyMesh`, `HeadMesh`, vertex/triangle counts, UV maps, `MatFemaleClay` material, and the exact 31-bone `Armature` hierarchy (`Hips` -> `Spine` -> `Chest` -> `Neck` -> `Head`; `Chest` -> `Shoulder.L/.R` -> `UpperArm.L/.R` -> `LowerArm.L/.R` -> `Hand.L/.R` -> `{Thumb,Index,Middle,Ring,Pinky}.L/.R`; `Hips` -> `UpperLeg.L/.R` -> `LowerLeg.L/.R` -> `Foot.L/.R` -> `Toe.L/.R`) in `helpers/blender/adapt_eliber_female_base.py`, restricting asset-pipeline changes strictly to `_build_animations(...)` NLA action generation.
- [ ] **Requirement 2 (ANM-2 — Multi-Harmonic Natural Full-Body NLA Locomotion Clips):** Overhaul `_build_animations(...)` in `helpers/blender/adapt_eliber_female_base.py` (`24 FPS`, dense per-2-frame harmonic evaluation on muted NLA tracks) to export seven grounded full-body clips in `MdlFemaleBase.glb`:
  1. `Idle` (`0..96`, `4.0 s` seamless loop): Multi-harmonic thoracic/abdominal breathing (`Spine`, `Chest`, `Neck`, `Shoulder`), subtle `±4 mm` lateral contrapposto hip shift compensated across `UpperLeg`/`LowerLeg`/`Foot` so both soles remain planted (`min_z >= -0.005 m`), forward-visible relaxed forearms, and gentle phase-staggered finger curl breathing (`Thumb..Pinky`).
  2. `Walk` (`0..24`, `1.0 s` forward cycle at `4.0 m/s` reference): Complete bipedal gait with heel-strike (`Foot` dorsiflexion `+18°`), mid-stance knee flexion yield (`14°`), toe-off push (`Toe` `+24°`), `±3.5°` coronal `Hips` list, `±0.014 m` lateral `Hips` sway, `±5.5°` `Chest`/`Shoulder` counter-torsion, `12%` phase-lagged `LowerArm`/`Hand` pendulum follow-through, and swing-coupled finger flex/extension (`±6°`).
  3. `WalkBack` (`0..24`, `1.0 s` backward gait): Toe-first retro-reach, slight forward `Spine`/`Chest` stability pitch (`+3.5°`), shortened step stride, and forward-poised counterbalance forearms/hands.
  4. `StrafeLeft` & `StrafeRight` (`0..24`, `1.0 s` lateral sidestep): Clean hip abduction/adduction lead-trail footwork (zero shin self-intersection), pelvis roll toward the lead foot, and counter-leveled `Spine`/`Chest` keeping the eye horizon steady.
  5. `TurnLeft` & `TurnRight` (`0..16`, `0.67 s` stationary pivot step): Alternating lead-foot lift (`~0.035 m` vertical arc) and trailing-foot weight shift for stationary yaw turns, verified programmatically for `min_z >= -0.005 m`.
- [ ] **Requirement 3 (ANM-3 — Authored Hand-Augmentation Pose & Gesture Clips):** Include two lightweight upper-body/hand NLA actions in `MdlFemaleBase.glb` (keying `Shoulder`, `UpperArm`, `LowerArm`, `Hand`, and `Thumb..Pinky` on the existing 31-bone rig):
  1. `HandInspect` (`0..60`, `2.5 s` sequence): Raises both natural clay hands smoothly into lower-center FPV (`Z = -0.28 m`, `Y = 1.41 m`), rolls wrists from dorsal to palmar view, and executes a sequential pinky-to-index finger curl + thumb opposition check before lowering cleanly back to standby.
  2. `HandTouchBrace` (`0..12`, reference contact pose): Relaxed open-palm surface contact posture (`Hand` dorsiflexed, `Thumb` abducted `+24°`, `Index..Pinky` softly spread `-6°`) sampled by the runtime wall-touch IK solver.
- [ ] **Requirement 4 (ANM-4 — Omnidirectional Gait Selection, Speed Scaling & Diagonal Steering):** Upgrade `EntPlayerController` + pure C# `NaturalMotionKinematics` to drive locomotion continuously from planar velocity while maintaining 100% compatibility with `e2e_probe.gd`:
  - Project world `(Velocity.X, Velocity.Z)` onto character local `(Right, Forward)` axes.
  - Select `"Idle"` below `0.15 m/s` (when not mid-turn), `"Walk"` when forward-dominant (`Forward > 0` and `|Forward| >= |Right|`), `"WalkBack"` when backward-dominant (`Forward < 0` and `|Forward| >= |Right|`), and `"StrafeLeft"` / `"StrafeRight"` when lateral-dominant, scaling `AnimationPlayer.SpeedScale` to `clamp(planarSpeed / WalkSpeed, 0.35f, 1.35f)` (`1.0f` in `Idle`).
  - Apply smooth `±25°` diagonal hip/lower-body yaw steering during oblique movement (`W+D`, `W+A`, `S+D`, `S+A`) while counter-rotating `Spine`/`Chest` so upper torso and hands remain aligned with look direction.
- [ ] **Requirement 5 (ANM-5 — Stationary Turn-in-Place Stepping & Root-Yaw Deadband):** Track the angular offset between lower-body root yaw (`ModelRootYaw`) and camera look yaw (`ViewYaw`):
  - When stationary (`planarSpeed < 0.15 m/s`), allow up to `±32°` of upper-body look twist across `Spine`/`Chest`/`Neck` while feet stay planted in `Idle`; once `|yawDelta| >= 32°` (or mouse yaw angular speed exceeds `1.8 rad/s`), trigger `TurnLeft` or `TurnRight` and smoothly slew `ModelRootYaw` back into alignment with `ViewYaw`.
  - Immediately lock `ModelRootYaw` smoothly onto `ViewYaw` as soon as horizontal locomotion begins.
- [ ] **Requirement 6 (ANM-6 — Coupled Spine Pitch, Momentum Lean & Procedural Hand Presence Augmentation):** Implement `EntPlayerMotionModifier : SkeletonModifier3D` executing after `AnimationPlayer` each tick:
  - Distribute `CameraPivot` pitch (`[-85°, +85°]`) anatomically across `Spine` (`12%`), `Chest` (`22%`), and `Neck` (`16%`) with a smooth clavicle-clearance attenuation curve below `-55°` so `-85°` downward inspection shows chest, arms, hands, legs, and feet with zero `0.04 m` near-plane clipping.
  - Apply critically damped acceleration/braking torso lean (`±3.5°` max) and secondary wrist/finger rotational inertia (`Hand` lag + subtle finger spread on sharp mouse flicks or sudden stops).
  - Dynamically blend a subtle **peripheral balance hand raise** (`PeripheralHandWeight in [0, 1]`) during brisk movement starts, sharp strafes, and fast yaw turns so the character's natural hands/wrists briefly crest the lower `10%–14%` corners of the viewport with lifelike kinetic follow-through, settling smoothly below horizon sightlines during steady or idle states.
- [ ] **Requirement 7 (ANM-7 — Contextual Tactile Wall & Block Hand Augmentation via `ShapeCast3D` + `TwoBoneIK3D`):** Add dual chest-height proximity probes (`LeftTouchProbe`, `RightTouchProbe` casting `SphereShape3D r = 0.035 m` from `(±0.18, 1.28, -0.10)` out to `0.52 m` along `-Z` / `±18°` outward, excluding `EntPlayer` RID):
  - When approaching a `StaticBody3D` perimeter wall or waist/chest obstacle block (`BlockWaistCube`, `BlockChestPlatform`, `BlockRearAnchor`, `BlockTallPillar*`) at `<= 2.8 m/s`, smoothly blend `TwoBoneIK3D` (`TactileTouchWeight in [0, 1]`, enter `<= 0.50 m`, exit `>= 0.56 m`) on the closer free arm to place `Hand` `0.025 m` off the surface normal and blend fingers into `HandTouchBrace` without over-extending shoulder-to-wrist reach (`<= 0.46 m`) or clipping geometry.
- [ ] **Requirement 8 (ANM-8 — Per-Hand Override Bus, Centralized `InputMap` & `IFeatureService` Toggles):**
  - Expose clean per-hand override weights (`LeftHandExternalOverride`, `RightHandExternalOverride` in `[0, 1]`) so external upper-body controllers (such as `First-Person Held Weapons`) seamlessly suppress passive balance/wall-touch augmentation on any occupied hand.
  - Register `game_hand_inspect` (default `Key.F`, `0.2` deadzone) in `src/Runtime/project.godot` and `src/Runtime/Core/InputActions.cs` (zero raw `Godot.Key` constants; ignored when cursor is `Visible`).
  - Add `EnableNaturalMotionLayer` (`IsNaturalMotionEnabled = true`) and `EnableProceduralHandAugmentation` (`IsProceduralHandAugmentationEnabled = true`) to `FeatureConfig.cs`, `FeatureConfig.tres`, `IFeatureService.cs`, and `FeatureService.cs`.
- [ ] **Requirement 9 (ANM-9 — Pure C# `Scripts.Core` Solvers & Strict Scope Preservation):** Implement `NaturalMotionKinematics` and `HandMotionAugmentation` inside `src/Runtime/Scripts/Core/` with **zero `using Godot;` dependency** (strictly following `#nullable enable`, Allman braces, single `result` return variable, explicit `this.`, `#region` blocks, XML docs, and `//Do nothing` branches), while preserving zero 3D textures, single room (`Lvl01Showcase.tscn`), untouched `./img/`, and untouched `doc/**/_*_Template.md`.

## 🎨 UI/UX Design & Interactions

### 1. Full-Body Movement & Hand Augmentation Comparison

| Motion Aspect | Current Baseline (`MdlFemaleBase.glb` + `EntPlayerController`) | Overhauled Natural Movement & Procedural Hand Augmentation |
|---|---|---|
| **3D Character Model & Rig** | `BodyMesh` + `HeadMesh`, `MatFemaleClay`, 31 deform bones | **Identical** (`100%` unchanged mesh, material, and 31-bone hierarchy) |
| **Stationary `Idle`** | 3-keyframe sagittal spine rock; rigid `(0, 0, 0)` legs; frozen fingers | 96-frame (`4.0 s`) multi-harmonic breathing, `±4 mm` contrapposto leg/hip balance, staggered finger relaxation |
| **Forward `Walk`** | 5-keyframe sagittal swing; flat `0°` hip list; frozen shoulders & wrists | 24-frame harmonic gait: heel-strike -> knee-yield -> toe-off, `±3.5°` pelvic drop, `±5.5°` spinal counter-torsion, `12%` forearm/wrist/finger lag |
| **Strafe / Backpedal / Diagonal** | Plays forward `Walk` clip regardless of WASD direction | Direction-accurate `WalkBack`, `StrafeLeft`, `StrafeRight` + `±25°` diagonal hip steering & velocity-proportional `SpeedScale` |
| **Stationary Yaw Turn** | Turntable body spin around `+Y`; planted soles slide on floor | `±32°` upper-body twist deadband followed by grounded `TurnLeft` / `TurnRight` foot-lift (`35 mm`) pivot step |
| **Vertical Look (`[-85°, +85°]`)** | `CameraPivot` pitches alone; ribcage/clavicles stay frozen | Coupled `Spine`/`Chest`/`Neck` pitch split + below-`-55°` clavicle clearance preserving unclipped downward body view |
| **Hand Motion Augmentation** | Static `(0°, ∓8°, 0°)` wrists & constant finger angles; zero world response | Dynamic wrist/finger rotational inertia, brisk-motion peripheral balance raise, `F`-key `HandInspect`, and passive `TwoBoneIK3D` wall/block palm touch |

### 2. First-Person Hand Augmentation Spatial Framing Matrix
All coordinates are expressed in `EntPlayer` metric local space (`+X` screen-right, `+Y` up, `-Z` forward) relative to `Camera3D` at `(0.00, 1.57, -0.10)` (`FOV_v = 80.0°`, `Near = 0.04 m` -> near clip plane at `Z = -0.14 m`) and shoulder sockets at `(±0.152, 1.350, +0.004)`:

| Hand Augmentation State | Trigger / Condition | Wrist Target `(X, Y, Z)` | Wrist & Finger Motion (`Hand`, `Thumb..Pinky`) | FPV Viewport Framing at `Pitch = 0°` |
|---|---|---|---|---|
| **`NaturalPendulum`** | Calm `Idle` / steady slow walk | Driven by harmonic `Idle`/`Walk` (`Y ~ 0.96..1.08 m`) | `12%` phase-delayed wrist flexion (`±9°`) + breathing/swing finger wave (`±6°`) | Unobstructed `100%` clear horizon; lively swinging forearms/hands/fingers visible when pitching down (`<= -35°`) |
| **`PeripheralBalance`** | Brisk start/stop, sharp strafe, or fast yaw flick | Dynamic additive lift toward `(±0.20, 1.29, -0.26)` | Critically damped elbow bend + inertial wrist roll (`±8°`) & slight finger poise | Hands/wrists softly crest lower `10%–14%` screen corners during energetic motion, then settle out of sight; `UiCrosshair` 100% clear |
| **`TactileSurfaceTouch`** | Wall or waist/chest block within `<= 0.50 m` (`speed <= 2.8 m/s`) | `hitPoint + hitNormal * 0.025 m` (clamped `<= 0.46 m` from shoulder) | Wrist aligned parallel to surface normal; fingers blended to `HandTouchBrace` spread | Closer free hand naturally reaches forward and rests palm/fingers lightly against `Wall*`, `BlockWaistCube`, or `BlockChestPlatform` |
| **`HandInspect`** | Press `F` (`game_hand_inspect`) | `(±0.14, 1.41, -0.28)` | Smooth dorsal-to-palmar wrist roll + sequential `Pinky -> Index` curl & `Thumb` check | Clean `2.5 s` first-person inspection of both natural clay hands `0.14 m` safely ahead of the `-0.14 m` near clip plane |

### 3. Dual-Layer Locomotion & Hand Augmentation State Machine

```mermaid
stateDiagram-v2
    state "Base Full-Body Locomotion Layer (AnimationPlayer + ModelRootYaw)" as BaseLayer {
        [*] --> Idle
        Idle --> TurnInPlace : Stationary |YawDelta| >= 32 deg
        TurnInPlace --> Idle : Pivot Step Complete
        Idle --> DirectionalWalk : Planar Speed >= 0.15 m/s
        TurnInPlace --> DirectionalWalk : Planar Speed >= 0.15 m/s
        DirectionalWalk --> Idle : Planar Speed < 0.15 m/s
        state DirectionalWalk {
            [*] --> WalkForward
            WalkForward --> WalkBack : LocalForward < 0
            WalkForward --> StrafeLeft : Left Dominant
            WalkForward --> StrafeRight : Right Dominant
            WalkBack --> WalkForward : Forward Dominant
            StrafeLeft --> WalkForward : Forward Dominant
            StrafeRight --> WalkForward : Forward Dominant
        }
    }

    state "Procedural Spine & Hand Augmentation Layer (SkeletonModifier3D + TwoBoneIK3D)" as HandAugLayer {
        [*] --> NaturalPendulum
        NaturalPendulum --> PeripheralBalance : Acceleration / High Yaw Rate
        PeripheralBalance --> NaturalPendulum : Damped Settle
        NaturalPendulum --> TactileSurfaceTouch : Obstacle Hit <= 0.50 m (Free Hand)
        PeripheralBalance --> TactileSurfaceTouch : Obstacle Hit <= 0.50 m (Free Hand)
        TactileSurfaceTouch --> NaturalPendulum : Obstacle > 0.56 m or Speed > 2.8 m/s
        NaturalPendulum --> HandInspect : Press F (game_hand_inspect)
        PeripheralBalance --> HandInspect : Press F (game_hand_inspect)
        HandInspect --> NaturalPendulum : 2.5s Complete / Re-Press F / Move Fast
        NaturalPendulum --> ExternalOverride : HandOccupiedWeight > 0 (e.g. Held Weapon)
    }
```

## 💻 Technical Details

### 1. Blender 5.3 Harmonic Animation Synthesis (`helpers/blender/adapt_eliber_female_base.py`)
- **Zero Mesh/Rig Diff Guarantee:** `_reshape_eliber_body(...)`, `_build_head_mesh_from_collar(...)`, `_build_armature_from_body(...)`, and `_assign_body_weights(...)` remain untouched so `BodyMesh`, `HeadMesh`, `MatFemaleClay`, and all 31 deform bones stay bit-for-bit structurally consistent with `R2` audits.
- **Harmonic Gait & Balance Generator (`_build_animations`):**
  - Replaces sparse linear keyframing with analytical C1-continuous Fourier/sinusoidal pose synthesis sampled every `2` frames (`0, 2, ..., N`) with exact periodic boundary closure (`pose(0) == pose(N)`):
    - **Vertical & Lateral Pelvis Trajectory:** `Hips.z(φ) = -a_1 * cos(2φ) + a_2 * sin(2φ)` (double-support trough at heel strike, mid-stance crest), `Hips.x(φ) = A_x * sin(φ)` (`±0.014 m` lateral shift over stance foot), `Hips.roll(φ) = A_r * sin(φ)` (`±3.5°` Trendelenburg pelvic list).
    - **Axial Counter-Rotation & Phase Lag:** `Spine`, `Chest`, and `Shoulder.L/.R` counter-rotate in yaw/roll with progressive `6%–10%` phase delay; `LowerArm.L/.R`, `Hand.L/.R`, and `Thumb..Pinky` apply `12%–16%` pendulum lag so wrists and fingers trail forearm reversals organically.
    - **Programmatic Ground Non-Penetration Gate:** Evaluates deformed world vertices of `BodyMesh` across every frame of `Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `TurnLeft`, and `TurnRight`, lifting `Hips` per-frame if needed and asserting `min_z >= -0.005 m` before exporting `src/Runtime/assets/models/MdlFemaleBase.glb`.

### 2. Screen-Side Arm Resolution on `MdlFemaleBase.glb`
Per `doc/20 Technical Concept.md` (Section 3, line 64), `MdlFemaleBase.glb`'s `+Y` Blender turnaround places `.L` deform bones on `+X` (screen-right in Godot `-Z` FPV) and `.R` deform bones on `-X` (screen-left). `EntPlayerMotionModifier` resolves `ScreenRightArmChain` (`restOrigin.X > 0.0f`) and `ScreenLeftArmChain` (`restOrigin.X < 0.0f`) dynamically from `Skeleton3D.GetBoneGlobalRest(boneIdx).Origin.X` so left/right strafe lean, mouse-yaw wrist sway, and `LeftTouchProbe` / `RightTouchProbe` IK always drive the anatomically matching side.

### 3. Pure C# Motion & Hand Augmentation Solvers (`src/Runtime/Scripts/Core/`)
All mathematical state machines and spring solvers reside in `namespace Scripts.Core` with **zero `using Godot;` dependency** and 100% adherence to repository C# coding standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` blocks, XML docs, `//Do nothing` branches):
- **`NaturalMotionKinematics`:**
  - `ComputeLocalPlanarVelocity(float worldVelX, float worldVelZ, float viewYawRadians)`: Computes finite local `(RightSpeed, ForwardSpeed)` components.
  - `ResolveDirectionalLocomotion(float rightSpeed, float forwardSpeed, float walkSpeed)`: Returns active clip name (`"Idle"`, `"Walk"`, `"WalkBack"`, `"StrafeLeft"`, `"StrafeRight"`), clamped `SpeedScale` (`[0.35f, 1.35f]`), and smooth diagonal hip-steering angle (`[-0.436f, +0.436f]` rad).
  - `StepTurnInPlace(TurnInPlaceState state, float viewYawRadians, float planarSpeed, float delta)`: Manages root-to-view yaw deadband (`±32°`), triggers `"TurnLeft"` / `"TurnRight"` step progress (`0.55 s`), and slews `ModelRootYaw` without wraparound discontinuities across `±π`.
  - `StepTorsoPitchAndInertia(TorsoInertiaState state, float cameraPitchRadians, float localAccelRight, float localAccelForward, float yawVelocity, float delta)`: Computes `Spine`/`Chest`/`Neck` pitch split (attenuating forward collar plunge below `-55°`) and critically damped acceleration lean.
- **`HandMotionAugmentation`:**
  - `StepHandAugmentation(HandAugmentState state, HandAugmentInputs inputs, float delta)`: Evaluates critically damped wrist/finger inertial lag, `PeripheralBalanceWeight` (`[0.0f, 1.0f]` from linear acceleration + yaw speed), `HandInspect` timeline (`2.5 s`, interruptible), and per-hand `TactileTouchWeight` (`[0.0f, 1.0f]` with `0.50 m` enter / `0.56 m` exit hysteresis, speed fade-out above `2.8 m/s`, and `1.0 - ExternalOverrideWeight` masking).
  - `ClampReachTarget( float shoulderX, float shoulderY, float shoulderZ, float targetX, float targetY, float targetZ, float maxReachMeters)`: Clamps tactile wall-touch IK targets cleanly inside `0.46 m` anatomical arm length to prevent elbow hyperextension.

### 4. Godot 4.7 Scene Hierarchy & Execution Order (`src/Runtime/Entities/Player/`)
```text
EntPlayer (CharacterBody3D — EntPlayerController.cs)
├── CollisionShape3D (CapsuleShape3D: r=0.30 m, h=1.70 m)
├── MdlFemaleBase (Instanced MdlFemaleBase.glb — rotates by ModelRootYaw offset relative to EntPlayer)
│   ├── Armature/Skeleton3D (31 unchanged deform bones)
│   │   ├── Body (MeshInstance3D — ShadowCastingSetting.On)
│   │   ├── Head (MeshInstance3D — ShadowCastingSetting.ShadowsOnly)
│   │   ├── MotionAndHandModifier (EntPlayerMotionModifier : SkeletonModifier3D)
│   │   ├── LeftTouchArmIK (TwoBoneIK3D — active when LeftTactileTouchWeight > 0)
│   │   └── RightTouchArmIK (TwoBoneIK3D — active when RightTactileTouchWeight > 0)
│   └── AnimationPlayer (Idle, Walk, WalkBack, StrafeLeft, StrafeRight, TurnLeft, TurnRight, HandInspect, HandTouchBrace)
├── TactileProbePivot (Node3D — local pos=(0, 1.28, -0.10))
│   ├── LeftTouchProbe (ShapeCast3D — SphereShape3D r=0.035 m -> (-0.18, 0, -0.44))
│   ├── RightTouchProbe (ShapeCast3D — SphereShape3D r=0.035 m -> (+0.18, 0, -0.44))
│   ├── LeftTouchTarget (Marker3D)
│   └── RightTouchTarget (Marker3D)
└── CameraPivot (Node3D — local pos=(0, 1.57, -0.10))
    └── Camera3D (current=true, fov=80.0, near=0.04, far=200.0)
```
- **Deterministic Pipeline & E2E Compatibility:**
  1. `AnimationPlayer` drives the primary locomotion clip (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `TurnLeft`, `TurnRight`), keeping `AnimationPlayer.CurrentAnimation == "Idle"` at rest and `"Walk"` during forward locomotion as asserted by `e2e_probe.gd` (`T1-F2-06`, `T3-02`, `T3-03`).
  2. `EntPlayerMotionModifier` layers additive spine pitch/inertia, diagonal hip steering, wrist/finger inertial follow-through, peripheral balance lift, and `HandInspect` / `HandTouchBrace` finger poses.
  3. `LeftTouchArmIK` and `RightTouchArmIK` (`TwoBoneIK3D`) blend smooth palm contact onto nearby walls/blocks whenever `TactileTouchWeight > 0.0f` and the arm is unoccupied (`ExternalOverrideWeight == 0.0f`).

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - `NaturalMotionKinematicsTests`:
    - Verifies 8-way `ResolveDirectionalLocomotion` across cardinal (`W` -> `"Walk"`, `S` -> `"WalkBack"`, `A` -> `"StrafeLeft"`, `D` -> `"StrafeRight"`), diagonal (`±25°` hip steering), idle threshold (`< 0.15 m/s` -> `"Idle"`), and `SpeedScale` bounds (`[0.35f, 1.35f]`).
    - Verifies `StepTurnInPlace` `±32°` deadband, wraparound stability across `-π`/`+π`, `"TurnLeft"`/`"TurnRight"` completion convergence, and immediate locomotion lock-in when moving.
    - Verifies `StepTorsoPitchAndInertia` pitch-split bounds across `[-85°, +85°]`, clavicle clearance below `-55°`, critically damped spring stability, and `NaN`/`±Infinity` sanitization.
  - `HandMotionAugmentationTests`:
    - Verifies `StepHandAugmentation` peripheral balance ramp/decay, `HandInspect` `2.5 s` lifecycle and cancel behavior, tactile wall-touch hysteresis (`0.50 m` enter / `0.56 m` exit), high-speed suppression (`> 2.8 m/s`), `ClampReachTarget` (`<= 0.46 m`), and full suppression when `ExternalOverrideWeight == 1.0f`.
  - `CoreServicesTests`:
    - Verifies `IFeatureService.IsNaturalMotionEnabled` and `IFeatureService.IsProceduralHandAugmentationEnabled` defaults (`true`), `FeatureFlags` keys, and `InputActions.GameHandInspect` registration.
- **Blender 5.3 Asset & Animation Verification (`helpers/e2e/checks/check_r2_blender.py`):**
  - Regenerate `res/models/FemaleBaseMesh.blend` and `src/Runtime/assets/models/MdlFemaleBase.glb` via `helpers/blender/adapt_eliber_female_base.py`.
  - Confirm identical 31-bone hierarchy, identical `BodyMesh`/`HeadMesh` topology and `MatFemaleClay` material, `0` unweighted vertices, `0` textures, and programmatic ground clearance (`min_z >= -0.005 m`) across every frame of all exported locomotion actions.
- **Godot Build, Export & 4-Tier E2E Runtime Verification (`helpers/build.bat` & `helpers/e2e/run_e2e.py`):**
  - Confirm `dotnet build src\Runtime.sln -c Debug` and `ExportRelease` succeed with `0` warnings and `0` errors, and `helpers/build.bat` exports `bin/CI_Build/BodyFPS.exe` cleanly.
  - Run `helpers/e2e/run_e2e.py` (`--mode full --tier all`) verifying all existing Tier 1–4 checks pass plus extended runtime assertions for directional clip switching (`WalkBack`, `StrafeLeft`, `StrafeRight`), stationary `TurnLeft`/`TurnRight` pivots, `HandInspect` framing, tactile palm bracing against `WallNorth` and `BlockWaistCube`, and zero near-plane or wall clipping.

## ❓ Open Design Questions for Review
1. **Peripheral Hand Presence Intensity During Unarmed Locomotion:** During brisk unarmed movement starts and sharp yaw turns at `Pitch = 0°`, should the character's hands crest subtly (`10%–14%` lower viewport corners) before settling back down, or stay strictly below the horizon frustum unless pitching down, touching a wall/block, or pressing `F` (`HandInspect`)? *(Proposed default: Subtle kinetic crest during high acceleration/turn rate only, tunable via `[Export] float PeripheralHandPresenceWeight = 0.65f`.)*
2. **Passive vs. Input-Gated Tactile Wall Touch:** Should `TwoBoneIK3D` tactile palm bracing against nearby walls and waist/chest blocks engage passively whenever the player approaches slowly (`<= 2.8 m/s`) within `0.50 m`, or require holding an interact/brace key? *(Proposed default: Passive automatic touch with smooth hysteresis, disableable via `EnableProceduralHandAugmentation`.)*
3. **Stationary Turn-in-Place Threshold:** Should stationary root-yaw foot pivoting trigger at `±32°` look offset (keeping upper-body twist responsive for small glance adjustments) or a tighter `±20°` deadband? *(Proposed default: `±32°` deadband with `[Export] float TurnInPlaceThresholdDegrees = 32.0f`.)*

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Coordinate Spaces & Pure C# Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Two-Tier Blender 5.3 to Godot `.glb` Workflow](../../30%20Asset%20Pipeline.md)
- [43 Game Objects — `EntPlayer` Camera, Capsule & `Lvl01Showcase` Blocks](../../43%20Game%20Objects.md)
- [50 Art Style — Zero-Texture Matte Material Swatches](../../50%20Art%20Style.md)
- [57 Key Bindings — Centralized `InputActions` Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — Scene Hierarchy & Near-Plane Clearance Math](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig` & `IFeatureService`](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Mandatory `Ent` / `Mdl` / `Ui` Role Prefixes](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Baseline Specification: Full-Body First-Person Showcase](../implemented/2026-12-04_FullBodyFpsShowcase.md)
- [Implemented HUD Specification: Center-Screen Crosshair](../implemented/2026-12-04_CenterScreenCrosshair.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](../implemented/2026-12-05_JumpingAndCrouching.md)
- [Proposed Equipment Specification: First-Person Held Weapons & Staged Readiness Hold](./2026-12-05_FirstPersonStagedWeapons.md)
