# First-Person Held Weapons & Staged Readiness Hold

* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)
* **Created:** 2026-12-05
* **Updated:** 2026-12-11
* **Requirements:** WPN-1 through WPN-10 (Untextured 3D Weapons, True Full-Body Hand Attachment, Multi-Stage Readiness Postures, Sequenced Transitions, Wall-Clearance Tuck & Pure C# Kinematics)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Baseline Alignment:** `v1.0.0` upgrades the player asset layer from the initial 31-bone single rig to the shared **51-bone** dual-rig pipeline (`helpers/blender/build_character_models.py` -> `MdlFemaleBase.glb` `1.70 m` & `MdlMaleBase.glb` `1.85 m` with full 3-phalanx `{Thumb..Pinky}{1..3}` finger chains), pure-forward sprinting (`FirstPersonKinematics.UpdateSprint`), and N-model `CharacterCatalog` (`ICharacterSelectionService.ProfileChanged`). Weapon socket solving should bind dynamically across any active 51-bone catalog rig.

## 📖 Overview
Extend `BodyFPS` so the rigged `~1.70 m` full-body character (`src/Runtime/assets/models/MdlFemaleBase.glb`) can physically equip and hold untextured 3D weapons in her actual 5-finger hands (`Skeleton3D` arm/hand chains, zero disembodied floating viewmodel arms) with clear, anatomically connected visibility from the eye-level `Camera3D` (`Y = 1.57 m`, `Z = -0.10 m`, `FOV = 80.0°`, `Near = 0.04 m`).

Instead of locking an equipped weapon into a rigid turret pose or dropping the arms out of the camera frustum when relaxed, weapon handling uses a **Staged Hold** architecture combining:
1. **Progressive Readiness Postures (`Unarmed` -> `LowReady` -> `HighReady` -> `AimDownSights`, plus contextual `CloseQuartersTuck`):** Every armed stage keeps the weapon and gripping hand(s) naturally visible inside the `1280x720` first-person viewport while matching real-world ergonomic posture, finger trigger discipline, and sightline openness.
2. **Sequenced ("Staged") Biomechanical Transitions:** Multi-phase draw/stow choreography (dominant-hand reach -> chest presentation -> delayed support-hand forend marriage), asymmetric wrist-lead / elbow-follow spring damping, upper-body pitch coupling across `Spine`/`Chest`/arms, inactivity auto-relaxation (`HighReady -> LowReady`), and physics-driven wall-proximity compression so extended barrels never clip into `Lvl01Showcase` walls or blocks.

## 🎯 Goals & Use Cases
- **Goal 1 (True Full-Body Hand Attachment in FPV):** Hold untextured low-poly 3D weapons (Compact Sidearm and Compact Carbine) directly in the character's rigged hands using Godot 4.7 `SkeletonModifier3D` + `TwoBoneIK3D` upper-body solving and 5-finger grip curling—preserving continuous shoulder-to-finger mesh connectivity and unified real-time `DirectionalLight3D` ground/wall shadows.
- **Goal 2 (Guaranteed FPV Frustum Framing Without Sightline Clutter):** Calibrate every armed hold stage against `Camera3D`'s exact `80°` vertical frustum (`Y_bottom(Z) = 1.57 - 0.8391 * (-0.10 - Z)`) and the rig's `~0.474 m` shoulder-to-wrist reach so the weapon receiver, barrel silhouette, and gripping hands remain visible at `0°` horizon pitch without over-stretching elbows or occluding the center-screen `UiCrosshair`.
- **Goal 3 (Natural "Staged" Hold Ergonomics & Sequenced Motion):** Replace binary robotic tweening with discrete tactical readiness stages (`LowReady`, `HighReady`, `AimDownSights`), a 3-phase staged equip/holster sequence, timed idle relaxation from `HighReady` back to `LowReady`, trigger-finger indexing per stage, and contextual `CloseQuartersTuck` barrel retraction near `StaticBody3D` obstacles.
- **Goal 4 (Zero-Texture Aesthetic & Pure C# Testability Preservation):** Author all weapon meshes in Blender 5.3 with strictly untextured matte `StandardMaterial3D` swatches (`ADR-0001` / `ADR-0002`), and isolate all stage state machines, spring-dampers, pitch-split curves, and obstruction math inside `src/Runtime/Scripts/Core/` with zero `Godot` namespace dependency for deterministic `MSTest` execution.
- **Use Case A (Relaxed Patrol Exploration in `LowReady`):** The player equips the Carbine (`1`) or Sidearm (`2`) and walks around `Lvl01Showcase`. After a staged 3-phase draw, the character settles into `LowReady`—holding the weapon canted naturally across the lower-right frame (`~14°` downward muzzle pitch, `~14°` inward cant, index finger straight along the receiver), keeping the forward horizon and `UiCrosshair` completely unobstructed while showing the weapon's upper receiver and gripping hands in peripheral FPV.
- **Use Case B (Stepping Up to `HighReady` & Precision `AimDownSights`):** Rolling `MouseWheelUp`, pressing `game_weapon_ready_toggle`, or tapping `game_weapon_fire` smoothly promotes the posture to `HighReady` (level shoulder-pocket point aim aligned with `UiCrosshair`, trigger finger indexed). Holding `game_weapon_aim` (Right Mouse Button) transitions into `AimDownSights` (`ADS`), aligning the weapon's `SightAnchor` directly onto `Camera3D`'s `-Z` optical axis with `0.18 m–0.22 m` eye relief; releasing input eventually relaxes `HighReady` back into `LowReady` after an inactivity window.
- **Use Case C (Full-Body Downward Inspection & Wall Approach):** Pitching downward (`-65°` to `-85°`) reveals the character's clavicles, upper arms, forearms, and hands gripping the weapon cleanly clear of the chest while legs and feet walk beneath. Walking flush up to `WallNorth` or `BlockChestPlatform` (`Y = 1.40 m`) automatically compresses the hold into `CloseQuartersTuck` inside the `0.30 m` player capsule radius so the weapon never penetrates solid world geometry.

## 👥 Target Audience / User Roles
- **Showcase Evaluators & Technical Reviewers:** Assessing believable full-body first-person weapon ergonomics, natural multi-stage posture transitions, shadow continuity, and wall-clipping prevention inside `Lvl01Showcase`.
- **Gameplay & Animation Engineers:** Extending `BodyFPS` with reusable `EntWeapon*` prefabs, `SkeletonModifier3D` / `TwoBoneIK3D` upper-body rigging, and headless-tested pure C# weapon kinematics.

## ⚙️ Functional Requirements
- [ ] **Requirement 1 (WPN-1 — Untextured 3D Showcase Weapon Assets):** Author two deterministic, metric-scale, watertight low-poly weapon masters in Blender 5.3 (`res/models/` -> `WeaponPistol.blend` and `WeaponCarbine.blend`) via a headless Python generator under `helpers/blender/`, and export `MdlWeaponPistol.glb` (`~0.20 m` length) and `MdlWeaponCarbine.glb` (`~0.62 m` length) into `src/Runtime/assets/models/` using strictly untextured matte materials (`Roughness = 0.82–0.86`, zero image or procedural textures).
- [ ] **Requirement 2 (WPN-2 — Canonical Weapon Prefab & Grip/Sight Sockets):** Create colocated weapon entity scenes under `src/Runtime/Entities/Weapons/` (`res://Entities/Weapons/EntWeaponPistol.tscn`, `res://Entities/Weapons/EntWeaponCarbine.tscn`, and shared `EntWeaponController.cs`) exposing authored `Marker3D` sockets: `DominantGripAnchor`, `SupportGripAnchor`, `SightAnchor` (front/rear iron-sight optical line), and `MuzzleAnchor` (forward clearance tip), configured with `ShadowCastingSetting.On`.
- [ ] **Requirement 3 (WPN-3 — Multi-Stage Hold State Machine):** Implement five explicit weapon readiness stages in pure C#:
  1. `Unarmed` (Stage 0 — hands free, baseline `Idle`/`Walk` arm swing).
  2. `LowReady` (Stage 1 — natural lowered/canted patrol carry; upper weapon profile and hands visible in lower-right FPV periphery; unobstructed center sightline).
  3. `HighReady` (Stage 2 — combat-ready shoulder-pocket point aim parallel to `CameraPivot` look vector; both gripping hands and forearms prominently framed).
  4. `AimDownSights` (Stage 3 — `SightAnchor` aligned to `Camera3D` `(0, 1.57, -0.10)` optical `-Z` axis with `0.18 m–0.22 m` eye relief, subtle `FOV` narrowing `80° -> 70°`, and optional `UiCrosshair` suppression when `ADS` blend `>= 0.85`).
  5. `CloseQuartersTuck` (Contextual Reactive Overlay — dynamic retraction/upward cant inside the `0.30 m` capsule boundary when approaching walls or obstacle blocks).
- [ ] **Requirement 4 (WPN-4 — Sequenced 3-Phase Equip/Holster & Asymmetric Stage Transitions):** Execute weapon draw/switch/stow through a staged 3-phase biomechanical curve rather than single-lerp teleportation:
  - *Phase 1 (`Reach`, `u in [0.00..0.30]`):* Dominant hand drops toward hip/chest holster origin; previous item clears if switching.
  - *Phase 2 (`Present`, `u in [0.30..0.65]`):* Dominant hand raises and rolls weapon (`~15°` presentation cant) into lower-chest workspace.
  - *Phase 3 (`SupportMarriage`, `u in [0.65..1.00]`):* Support-hand IK weight ramps `0.0 -> 1.0` onto `SupportGripAnchor` with slight phase lag (`~70 ms`) and critically damped settle into `LowReady`.
  - Readiness transitions (`LowReady <-> HighReady <-> ADS`) apply rotational lead ahead of positional translation and auto-decay `HighReady -> LowReady` after a configurable inactivity duration (default `3.5 s` without fire/aim/stage-up input).
- [ ] **Requirement 5 (WPN-5 — Full-Body Upper-Torso Pitch Split, `TwoBoneIK3D` & Finger Discipline):** Drive `MdlFemaleBase`'s `Skeleton3D` after `AnimationPlayer` (`Idle`/`Walk`) using a custom C# `SkeletonModifier3D` plus Godot 4.7 `TwoBoneIK3D` arm solvers:
  - Distribute `CameraPivot` pitch (`[-85°, +85°]`) anatomically across `Spine` (`15%`), `Chest` (`30%`), and upper-sternum weapon pivot (`55%`) with a smooth downward chest-clearance curve below `-55°` so pitching to `-85°` reveals torso, legs, and feet without shoulder tearing or near-plane (`0.04 m`) clipping.
  - Lock dominant wrist to `DominantGripAnchor` and support wrist to `SupportGripAnchor` within anatomical arm reach (`<= 0.46 m` from shoulder sockets), curling `{Thumb, Middle, Ring, Pinky}` around the grip while indexing `Index` straight along the frame in `LowReady`/`CloseQuartersTuck` and curled onto the trigger in `HighReady`/`ADS`.
- [ ] **Requirement 6 (WPN-6 — Wall & Block Obstruction Compression):** Cast a physics clearance query (`ShapeCast3D` or raycast along `-Z` from the shoulder/eye plane to `MuzzleAnchor` depth, excluding `EntPlayer`'s collider RID) each `_PhysicsProcess`; smoothly blend into `CloseQuartersTuck` whenever `hitDistance < MuzzleClearanceDistance` so barrels never clip into `Lvl01Showcase` `StaticBody3D` walls or blocks.
- [ ] **Requirement 7 (WPN-7 — Secondary Micro-Kinematics & Mechanical Dry-Fire Impulse):** Layer pure C# critically damped angular/positional sway from mouse-look velocity, locomotion bob coupled to `FirstPersonKinematics` horizontal speed (attenuated across `LowReady > HighReady > ADS`), subtle breathing motion, and a non-combat mechanical dry-fire/bolt-slide impulse on `game_weapon_fire` (promoting `LowReady -> HighReady` automatically if pressed from patrol carry).
- [ ] **Requirement 8 (WPN-8 — Centralized `InputMap` & `IFeatureService` Integration):** Register all weapon controls strictly in `src/Runtime/project.godot` and `src/Runtime/Core/InputActions.cs` (`game_weapon_slot_primary`, `game_weapon_slot_secondary`, `game_weapon_slot_unarmed`, `game_weapon_ready_toggle`, `game_weapon_ready_step_up`, `game_weapon_ready_step_down`, `game_weapon_aim`, `game_weapon_fire` — zero hardcoded keycodes), suppress weapon input while mouse capture is released (`Escape` / focus loss), and gate the entire system behind `IFeatureService.IsWeaponsEnabled` (`EnableWeapons = true` in `src/Runtime/FeatureConfig.tres`).
- [ ] **Requirement 9 (WPN-9 — Pure C# `Scripts.Core` Boundary & Unit Tests):** Implement `StagedWeaponKinematics` (state machine, 3-phase equip/holster evaluator, frustum/reach bounds, pitch split, obstruction blend, and critically damped spring solver with `float.IsFinite` sanitization) inside `src/Runtime/Scripts/Core/` with zero `using Godot;` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj` with comprehensive `MSTest` coverage.
- [ ] **Requirement 10 (WPN-10 — Architecture Decision Record & Scope Boundaries):** Record `ADR-0003` in `doc/adr/` formally scoping untextured full-body FPV weapon ergonomics into `BodyFPS` while preserving strict out-of-scope exclusions: **zero 3D surface/environment textures, zero projectiles/hitscan damage, zero enemies/combat AI, zero ammo/inventory/reload UI clutter, zero multi-level progression, and zero modifications to `./img/` or `doc/**/_*_Template.md`**.

## 🎨 UI/UX Design & Interactions

### 1. Staged Readiness Posture Hierarchy & FPV Camera Framing
All coordinates below are expressed in `EntPlayer` metric local space (`+X` screen-right, `+Y` up, `-Z` forward) relative to `Camera3D` at `(0.00, 1.57, -0.10)` (`FOV_v = 80.0°`, `Near = 0.04 m` -> near clip plane at `Z = -0.14 m`) and shoulder sockets at `(±0.154, 1.365, +0.020)` (`~0.474 m` rest wrist reach):

| Stage | Posture Name | Dominant Wrist `(X, Y, Z)` | Muzzle Angles `(Pitch, Yaw, Roll)` | FPV SightPicture at `Pitch = 0°` | Trigger Finger (`Index`) |
|---|---|---|---|---|---|
| **0** | `Unarmed` | Relaxed hip swing (`Idle`/`Walk`) | — | Unobstructed room horizon; hands/arms visible when pitching down | Relaxed (`-14°`) |
| **1** | `LowReady` | `(+0.14, 1.36, -0.28)` | `(-14°, +14° inward, -16° cant)` | Top receiver, slide/barrel & gripping knuckles visible in lower-right `15%–22%` of frame (`4–9 cm` above `Y_bottom`); center `UiCrosshair` 100% clear | Straight along frame (`-8°`, trigger discipline) |
| **2** | `HighReady` | `(+0.13, 1.43, -0.30)` | `(0°, +1.5° convergence, -4°)` | Full weapon profile, both gripping hands, and forearms framed in lower-right quadrant pointing toward `UiCrosshair` | Indexed on trigger (`-42°`) |
| **3** | `AimDownSights` | `(+0.015, 1.48, -0.29)` | `(0°, 0°, 0°)` (`SightAnchor` on `(0, 1.57, -Z)`) | True iron-sight picture centered on optical axis (`0.18–0.22 m` eye relief); `FOV` eases `80° -> 70°`; `UiCrosshair` auto-hidden at `>= 0.85` ADS blend | Indexed on trigger (`-42°`) |
| **Overlay** | `CloseQuartersTuck` | Retracted `ΔZ +0.12 m` inside `r = 0.30 m` capsule | `(+32° high-port / chest tuck, +18°, -22°)` | Weapon visibly pulls back and cants upward/inward against chest as player presses into a wall or block, preventing geometry penetration | Straight along frame (`-8°`) |

### 2. Staged Hold State Machine & Sequenced Transitions

```mermaid
stateDiagram-v2
    [*] --> Unarmed
    Unarmed --> Equipping : Slot 1 (Carbine) / Slot 2 (Pistol)
    Equipping --> LowReady : 3-Phase Draw Complete (Reach -> Present -> SupportMarriage)
    LowReady --> HighReady : WheelUp / ReadyToggle / Fire (Auto-Promote)
    HighReady --> LowReady : WheelDown / ReadyToggle / Inactivity Timer (3.5s)
    LowReady --> AimDownSights : Hold RMB (game_weapon_aim)
    HighReady --> AimDownSights : Hold RMB (game_weapon_aim)
    AimDownSights --> HighReady : Release RMB
    LowReady --> Holstering : Slot Unarmed (0/H) or Active Slot Re-Press
    HighReady --> Holstering : Slot Unarmed (0/H) or Switch Slot
    AimDownSights --> Holstering : Slot Unarmed (0/H) or Switch Slot
    Holstering --> Unarmed : Stow Complete
    Holstering --> Equipping : Pending Weapon Switch
```

- **Why Staged Transitions Feel Natural:**
  1. **3-Phase Draw (`~0.42 s` Pistol, `~0.58 s` Carbine):** The weapon never pops onto the screen fully assembled. The player sees the dominant hand bring the weapon up from below the frame with a natural wrist cant (*Present*), followed `~70 ms` later by the support hand rising from the left side to wrap around the forend/grip (*SupportMarriage*) with a subtle damped settle.
  2. **Asymmetric Lead-Lag Blending:** Stepping from `LowReady` to `HighReady` (`~0.18 s`) rotates the muzzle onto target slightly faster (`ω_rot = 22 rad/s`) than the shoulder/elbow translation settles (`ω_pos = 15 rad/s`), mimicking real human motor control where wrists orient before mass settles.
  3. **Inactivity Relaxation (`3.5 s` default):** After raising to `HighReady` or releasing `AimDownSights`, if the player simply walks or looks around without aiming or firing for `3.5 s`, the character naturally exhales and lowers the weapon back into `LowReady`—keeping FPV exploration relaxed rather than perpetually stiff.
  4. **Instinctive Staged Fire Promotion:** Pressing `game_weapon_fire` (Left Mouse Button) while in `LowReady` immediately promotes the hold to `HighReady` (`~0.14 s` brisk snap) before cycling the slide/bolt impulse, preventing awkward hip-angled misfires while keeping single-click responsiveness.

### 3. Input Controls & HUD Interaction

| `InputActions` Constant | `InputMap` Action | Default Binding | Staged Weapon Behavior |
|---|---|---|---|
| `GameWeaponSlotPrimary` | `game_weapon_slot_primary` | `1` | Equip Compact Carbine (or holster to `Unarmed` if already equipped) |
| `GameWeaponSlotSecondary` | `game_weapon_slot_secondary` | `2` | Equip Compact Sidearm (or holster to `Unarmed` if already equipped) |
| `GameWeaponSlotUnarmed` | `game_weapon_slot_unarmed` | `0`, `H` | Sequenced holster transition to `Stage 0: Unarmed` |
| `GameWeaponReadyToggle` | `game_weapon_ready_toggle` | `V` | Toggle between `LowReady` and `HighReady` |
| `GameWeaponReadyStepUp` | `game_weapon_ready_step_up` | `MouseWheelUp` | Step readiness up (`LowReady -> HighReady`) |
| `GameWeaponReadyStepDown` | `game_weapon_ready_step_down` | `MouseWheelDown` | Step readiness down (`HighReady -> LowReady`) |
| `GameWeaponAim` | `game_weapon_aim` | `MouseButton.Right` | Hold to blend into `Stage 3: AimDownSights`; release returns to `HighReady` |
| `GameWeaponFire` | `game_weapon_fire` | `MouseButton.Left` | Trigger mechanical slide/bolt dry-fire impulse & recoil spring (auto-promotes `LowReady -> HighReady`) |

- **HUD Crosshair Coordination (`UiCrosshair`):** `CrosshairLayout.ShouldBeVisible(...)` gains an optional `isAimingDownSights` suppression input (or `adsBlend < 0.85f`) so the `32x32` bottom/right `IcnCrosshair.png` reticle stays crisp in `Unarmed`, `LowReady`, and `HighReady`, then yields cleanly to physical 3D iron sights during full `AimDownSights`.

## 💻 Technical Details

### 1. Coordinate & Arm-Side Mapping on `MdlFemaleBase.glb` (Empirical Codebase Finding)
Inspection of `src/Runtime/assets/models/MdlFemaleBase.glb` and `doc/20 Technical Concept.md` (Section 3, line 64) confirms that because `helpers/blender/adapt_eliber_female_base.py` rotates the Blender character `180°` around `+Z` to face `+Y` (`-Z` in Godot), the exported deform chains sit at:
- **Screen-Right (`+X` in Godot `-Z` FPV, rest wrist `(+0.625, 1.385, -0.009)`):** Currently named `Shoulder.L` -> `UpperArm.L` -> `LowerArm.L` -> `Hand.L` -> `{Thumb,Index,Middle,Ring,Pinky}.L`.
- **Screen-Left (`-X` in Godot `-Z` FPV, rest wrist `(-0.625, 1.385, -0.009)`):** Currently named `Shoulder.R` -> `UpperArm.R` -> `LowerArm.R` -> `Hand.R` -> `{Thumb,Index,Middle,Ring,Pinky}.R`.

To prevent inverted cross-body arm twisting, the weapon rig binding layer must either:
1. Resolve logical `DominantArmChain` (screen-right `+X` shoulder) and `SupportArmChain` (screen-left `-X` shoulder) dynamically by inspecting rest-pose bone `X` sign on `Skeleton3D.GetBoneGlobalRest(boneIdx).Origin.X` (zero hardcoding to `.L`/`.R` suffixes, supporting future handedness swap too!), **or**
2. Normalize `.L`/`.R` bone naming in `helpers/blender/adapt_eliber_female_base.py` alongside `check_r2_blender.py` if approved during review. Dynamic `X`-sign chain resolution is recommended as the non-breaking default.

### 2. Two-Tier Blender 5.3 Untextured Weapon Pipeline (`res/models/` -> `src/Runtime/assets/models/`)
- **Generator Script (`helpers/blender/` -> `generate_weapons.py`):**
  - Procedurally constructs clean, 2-manifold, X-symmetric untextured low-poly meshes in Blender 5.3 (`METRIC`, `+Y` barrel forward -> `-Z` in Godot via `export_yup=True`):
    - **`WeaponPistol.blend` -> `res://assets/models/MdlWeaponPistol.glb`:** `~0.20 m` overall length, angled ergonomic grip, trigger guard, articulated `SlideMesh` child node (for mechanical dry-fire reciprocation), and notched rear + blade front iron sights.
    - **`WeaponCarbine.blend` -> `res://assets/models/MdlWeaponCarbine.glb`:** `~0.62 m` compact carbine/PDW profile, pistol grip, forend handguard (`~0.18 m` forward support zone), shoulder stock (sized so stock butt clears clavicle/shoulder mesh in `HighReady`/`ADS`), articulated `BoltCarrierMesh`, and raised front/rear peep/post iron sights.
  - **Calibrated Matte Swatches (`doc/50 Art Style.md` extension, zero textures):**
    - `MatWeaponFrame`: Base Color `(0.22, 0.24, 0.27, 1.0)`, `Roughness = 0.85`, `Metallic = 0.0` (high contrast against `MatFemaleClay` `(0.72, 0.70, 0.69)` fingers).
    - `MatWeaponAccent`: Base Color `(0.38, 0.41, 0.45, 1.0)`, `Roughness = 0.82`, `Metallic = 0.0` (slide/upper receiver/sights readability).

### 3. Pure C# Kinematics & State Machine (`src/Runtime/Scripts/Core/`)
All math, timing, and state transitions reside in `namespace Scripts.Core` with **zero `using Godot;` dependency** and strict C# coding standards (`#nullable enable`, Allman braces, single `result` variable, explicit `this.`, `#region` blocks, XML docs, `//Do nothing` branches):
- **`WeaponHoldStage` (`enum`):** `Unarmed = 0`, `Equipping = 1`, `LowReady = 2`, `HighReady = 3`, `AimDownSights = 4`, `Holstering = 5`.
- **`StagedWeaponKinematics` (`static class` / pure state structs):**
  - `StepStateMachine(...)`: Advances `WeaponHoldStage`, `StageProgress` (`[0, 1]`), pending slot switches, instinctive fire promotion (`LowReady -> HighReady`), and inactivity decay (`HighReady -> LowReady` after `AutoLowerDelaySeconds = 3.5f`).
  - `EvaluateEquipCurve(float normalizedTime)`: Computes 3-phase `Reach` / `Present` / `SupportMarriage` pose offsets and `SupportHandIkInfluence` (`0.0f` during `Reach`/`Present`, smoothstep `0.0f -> 1.0f` across `u in [0.65f, 1.00f]`).
  - `ComputeUpperBodyPitchSplit(float cameraPitchRadians, WeaponHoldStage stage, float adsBlend)`: Splits `cameraPitchRadians` across `SpinePitch`, `ChestPitch`, and `WeaponPivotPitch`, attenuating downward arm plunge below `-55°` so `-85°` downward look preserves chest clearance and full leg/foot visibility.
  - `ComputeObstructionBlend(float hitDistanceMeters, float muzzleDistanceMeters, float capsuleRadiusMeters)`: Computes smooth `[0, 1]` `CloseQuartersTuck` weight when approaching walls/blocks.
  - `StepCriticallyDampedSpring(...)`: Analytical/semi-implicit critically damped 2nd-order spring solver (`float.IsFinite` guarded) for mouse-look rotational sway, walk-cycle bob, idle breathing, and dry-fire recoil recovery.

### 4. Godot 4.7 Scene & `SkeletonModifier3D` Integration (`src/Runtime/Entities/`)
```text
EntPlayer (CharacterBody3D — EntPlayerController.cs)
├── CollisionShape3D (CapsuleShape3D: r=0.30 m, h=1.70 m)
├── MdlFemaleBase (Instanced MdlFemaleBase.glb)
│   ├── Armature/Skeleton3D
│   │   ├── Body (MeshInstance3D — ShadowCastingSetting.On)
│   │   ├── Head (MeshInstance3D — ShadowCastingSetting.ShadowsOnly)
│   │   ├── UpperBodyWeaponModifier (EntPlayerWeaponRigModifier : SkeletonModifier3D)
│   │   ├── DominantArmIK (TwoBoneIK3D — UpperArm -> LowerArm -> Hand -> DominantGripTarget)
│   │   └── SupportArmIK (TwoBoneIK3D — UpperArm -> LowerArm -> Hand -> SupportGripTarget)
│   └── AnimationPlayer (Idle & Walk base locomotion)
├── WeaponRigPivot (Node3D — dynamically tracks CameraPivot / Chest stance offset across Standing, Crouch & Jump)
│   ├── WeaponMount (Node3D — hosts active EntWeaponPistol or EntWeaponCarbine instance)
│   ├── DominantGripTarget (Marker3D — synced from active weapon's DominantGripAnchor)
│   ├── SupportGripTarget (Marker3D — synced from active weapon's SupportGripAnchor)
│   ├── DominantElbowPole (Marker3D — down/right ribcage pole target)
│   └── SupportElbowPole (Marker3D — down/left ribcage pole target)
└── CameraPivot (Node3D — local pos=(0, 1.57, -0.10))
    ├── Camera3D (fov=80.0 -> 70.0 in ADS, near=0.04)
    └── WeaponClearanceCast (ShapeCast3D — SphereShape3D r=0.04 m along -Z for CloseQuartersTuck)
```
- **Zero Frame-Lag Grip Lock:** Inside `_ProcessModificationWithDelta(double delta)`, `EntPlayerWeaponRigModifier` applies additive `Spine`/`Chest`/`Shoulder` rotations first, updates `DominantGripTarget` and `SupportGripTarget`, lets `DominantArmIK` and `SupportArmIK` (`TwoBoneIK3D`) solve both arms, and aligns `WeaponMount` to the solved dominant `Hand` bone pose (`DominantGripAnchor` inverse offset) + curls the 10 finger bones—guaranteeing the weapon never detaches or lags 1 frame behind the palm even under rapid mouse flicks or clamped arm reach.
- **Cross-Feature Stance Compatibility (`Jumping & Crouching`):** Defining staged grip/sight offsets relative to the active `CameraPivot` (`(0, 1.57, -0.10)` standing <-> `(0, 1.02, -0.14)` crouched) and `Chest` bone height ensures all weapon hold stages (`LowReady`, `HighReady`, `AimDownSights`, `CloseQuartersTuck`) remain identically framed in FPV while crouched (`Ctrl`/`C`) or airborne (`Space`), with zero keybinding overlap (`1`, `2`, `0`/`H`, `V`, `MouseWheel`, `LMB`, `RMB`).

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - `StagedWeaponKinematicsTests`:
    - Verifies full state machine transitions (`Unarmed -> Equipping -> LowReady <-> HighReady <-> AimDownSights -> Holstering -> Unarmed`), rapid slot-switch queuing during active `Equipping`/`Holstering`, and `3.5 s` inactivity auto-relaxation (`HighReady -> LowReady`).
    - Verifies 3-phase `EvaluateEquipCurve` boundaries (`SupportHandIkInfluence == 0.0f` for `u <= 0.65f`, monotonic smoothstep to `1.0f` at `u == 1.0f`).
    - Verifies geometric invariants across all stages: every stage's `WeaponMount` / `SightAnchor` / `MuzzleAnchor` stays strictly ahead of `Camera3D` near clip plane (`Z < -0.16 m`), inside the `80°` vertical frustum (`Y_top > Y_bottom(Z) + 0.03 m`) at `pitch = 0°`, and within `<= 0.465 m` distance of both shoulder sockets (zero IK hyperextension).
    - Verifies `ComputeObstructionBlend` wall-retraction bounds (`hitDistance <= 0.30 m` -> full `CloseQuartersTuck` inside capsule radius; `hitDistance >= MuzzleClearance` -> `0.0f`) and `NaN`/`±Infinity` safety across all functions.
  - `CrosshairLayoutTests` & `CoreServicesTests`:
    - Verifies `UiCrosshair` visibility suppression during full `AimDownSights` and `IFeatureService.IsWeaponsEnabled` (`EnableWeapons`) registration.
- **Blender 5.3 Asset & Topology Audit:**
  - Programmatic Blender check confirming `MdlWeaponPistol.glb` and `MdlWeaponCarbine.glb` have metric scale, watertight 2-manifold geometry, outward normals, finite `[0, 1]` UVs, and **zero** image or procedural textures.
- **Headless Godot Import, Build & Export (`helpers/build.bat`):**
  - `dotnet build src\Runtime.sln -c Debug` and `ExportRelease` succeed with `0` warnings and `0` errors.
  - Headless Godot import (`--headless --editor --quit`) imports both `.glb` weapon models and `.tscn` prefabs cleanly and exports `bin/CI_Build/BodyFPS.exe` with exit code `0`.
- **Automated 4-Tier E2E & FPV Visual Verification (`helpers/e2e/run_e2e.py`):**
  - Extend `check_r3_godot.py` and runtime probes to verify:
    1. Zero 3D textures across all new weapon `.glb` and `.tscn` files.
    2. Live equipping of Sidearm and Carbine, stage stepping (`LowReady -> HighReady -> ADS`), inactivity decay back to `LowReady`, and `CloseQuartersTuck` activation when walking flush against `WallNorth` and `BlockChestPlatform`.
    3. Multi-angle FPV screenshots (`fpv_carbine_low_ready.png`, `fpv_carbine_high_ready.png`, `fpv_carbine_ads.png`, `fpv_pistol_low_ready.png`, `fpv_look_down_armed.png`, `fpv_wall_tuck.png`) confirming visible hands/fingers gripping the weapon, unobstructed sightlines, unified floor shadows, and zero near-plane or wall clipping.

## ❓ Open Design Questions for Review
1. **Default Startup Loadout:** Should `EntPlayer` spawn in `Lvl01Showcase` in `Stage 0: Unarmed` (requiring `1` or `2` to draw a weapon, preserving identical startup framing to the current showcase) or pre-equipped in `Stage 1: LowReady` with the Compact Carbine so weapons are immediately visible on launch? *(Proposed default: spawn `Unarmed` or configurable via `[Export] DefaultWeaponSlot` on `EntPlayerController`.)*
2. **Aim-Down-Sights (`RMB`) Input Mode:** Should `game_weapon_aim` default to **Hold-to-ADS** (releasing `RMB` returns immediately to `HighReady`, then relaxes to `LowReady` after `3.5 s`) or **Click-Toggle ADS**? *(Proposed default: Hold-to-ADS, with an `[Export] bool ToggleAim` option.)*
3. **`UiCrosshair` Behavior in `AimDownSights`:** Should the `32x32` `UiCrosshair` reticle hide smoothly once `ADS` blend exceeds `0.85` so the 3D iron sights provide a pure sight picture, or remain visible at all times when `ShowCrosshair = true`? *(Proposed default: hide while `ADS >= 0.85`.)*
4. **Bone `.L`/`.R` Naming in `MdlFemaleBase.glb`:** Should implementation resolve `DominantArmChain` (`+X` screen-right) and `SupportArmChain` (`-X` screen-left) dynamically by bone rest-pose `X` sign (zero breaking changes to `MdlFemaleBase.glb` / `check_r2_blender.py`), or also swap `.L`/`.R` labels inside `helpers/blender/adapt_eliber_female_base.py` so `.R` sits on `+X`? *(Proposed default: dynamic `X`-sign chain resolution with dominant-hand side configurable.)*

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
