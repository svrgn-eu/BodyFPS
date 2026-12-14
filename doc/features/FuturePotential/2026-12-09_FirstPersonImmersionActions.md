# First-Person Embodied Immersion Actions & Sensory Grounding

* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)
* **Created:** 2026-12-09
* **Updated:** 2026-12-11
* **Requirements:** IMM-1 through IMM-10 (Full-Body Upper-Torso Corner Lean, Decoupled Neck/Head Free-Look Swivel, Collision-Verified Two-Tier Obstacle Step-Up & Chest Mantle, Grounded Acceleration Inertia & Gait-Synchronized Kinesthetic Camera Rig, Motion-Comfort Accessibility Scale, Phase-Locked `rFXGen` Procedural 3D Foley & `IAudioService`, Diegetic HUD Auto-Fade Focus Action, Centralized `InputActions` & `IFeatureService` Governance, Pure C# `Scripts.Core` Solvers & 4-Tier E2E Verification)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Baseline Alignment:** `v1.0.0` adds `F1` (`ui_showcase_help_toggle`), `F3` (`ui_showcase_telemetry_toggle`), and `F11` / `Alt+Enter` (`ui_fullscreen_toggle`) to `Core.InputActions` (keeping `Q`, `E`, `Alt`, and `Tab` completely collision-free) and centralizes `user://settings.cfg` persistence inside `ISettingsService` (`SettingsService`), ready to store `[immersion] motion_scale`.

## 📖 Overview
Define and integrate a cohesive suite of **embodied player actions** and **kinesthetic/acoustic grounding systems** that deepen first-person physical presence inside `BodyFPS`—transforming `EntPlayer` from a silent, rigid rail-mounted camera attached to a walking mesh into a responsive, physically inhabited body that leans around architectural cover, glances independently over its own shoulders, steps and mantles onto room obstacles, absorbs landing momentum through its knees, and generates gait-synchronized 3D footsteps and foley inside `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`.

Empirical inspection of the `v0.1.1+1000` runtime baseline (`src/Runtime/Entities/Player/EntPlayerController.cs`, `src/Runtime/Scripts/Core/FirstPersonKinematics.cs`, `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`, and `src/Runtime/project.godot`) identifies five concrete immersion deficits not yet addressed by implemented features or sibling in-review specifications:
1. **No Embodied Corner-Peeking Action (`Lean`):** `Lvl01Showcase.tscn` (`lines 165–245`) populates the `20 m x 20 m` room with waist, chest, and pillar cover (`BlockChestPlatform` `Y = 1.40 m`, `BlockWaistCube` `Y = 1.45 m`, `BlockRearAnchor` `Y = 1.60 m`, `BlockTallPillarRight` `Y = 2.20 m`, `BlockTallPillarLeft` `Y = 2.80 m`, and `BlockCrouchPostLeft` / `BlockCrouchPostRight` `Y = 1.60 m`), yet `EntPlayerController` provides no `Q`/`E` upper-torso lean—forcing the player to translate the full `0.60 m`-diameter `CapsuleShape3D` (`r = 0.30 m`) into the open to sight past an edge.
2. **Rigid `1:1` Gaze-to-Heading Lock (No `Free-Look` Action):** `EntPlayerController._UnhandledInput` (`lines 386–400`) and `ApplyLookOrientation()` (`lines 568–578`) bind `100%` of horizontal mouse delta directly to `CharacterBody3D.Rotation.Y`, making it impossible to glance laterally across the room or look down over one's own swinging shoulder, clavicle, and hip stride without veering off the current movement vector.
3. **Inaccessible Waist/Chest Verticality (No `Step-Up` / `Chest Mantle` Action):** `EntPlayerController` launches grounded jumps at `JumpVelocity = 4.2 m/s` under `Gravity = 9.8 m/s²` (`FirstPersonKinematics.cs`, `lines 427–432, 866–938`), yielding a maximum vertical apex of $v_0^2 / (2g) = 0.90\text{ m}$. Consequently, walking into knee-height `BlockLowStep` (`top Y = 0.50 m`) dead-stops horizontal travel unless a full jump is executed, while sternum-height `BlockChestPlatform` (`top Y = 1.40 m`) and `BlockWaistCube` (`top Y = 1.45 m`) cannot be climbed onto at all—missing the high-presence experience of vaulting onto elevated geometry and looking `-80°` down past one's own planted feet `1.40 m` above the showcase floor.
4. **Weightless Motorized-Rail Camera & `1`-Tick Velocity Step Functions:** `EntPlayerController._PhysicsProcess` (`lines 494–513`) snaps horizontal XZ velocity instantaneously between `0.0 m/s` and `4.0 m/s` in a single `16.67 ms` tick, while `ApplyStanceGeometry` (`lines 856–865`) and `ApplyLookOrientation` (`lines 568–578`) lock `CameraPivot` to `(0.0f, stance.EyeHeight, stance.CameraForwardOffset)` with `0.0°` roll and zero landing knee compression when `Velocity.Y` slams from downward fall speed to `0.0f` on floor impact.
5. **Total Acoustic Silence & Always-On 2D Reticle Intrusion:** `src/Runtime/` currently instantiates **zero** `AudioStreamPlayer3D` or `AudioStreamPlayer` nodes and ships **zero** `.wav` assets (leaving footsteps, jump takeoffs, heavy landings, stance transitions, and surface grabs completely silent), while `UiCrosshair` (`src/Runtime/UI/Crosshair/UiCrosshair.cs`) remains permanently pinned at `100%` opacity even during calm, unarmed contemplation of the untextured architectural space.

This specification addresses all five gaps across **ten testable requirements (`IMM-1` through `IMM-10`)** while strictly preserving `ADR-0001` and `ADR-0002` (**zero** 3D textures, **zero** 3D shaders, **single** `Lvl01Showcase.tscn` arena), maintaining `Female` (`1.70 m`) / `Male` (`1.85 m`) / $N$-model rig parity, providing a continuous `[0.0f, 1.0f]` **Motion-Comfort Scale** for motion-sensitive users, and housing 100% of kinematic, ledge-clearance, audio-cadence, and HUD-opacity math inside pure C# (`src/Runtime/Scripts/Core/`) with zero `using Godot;` dependencies.

## 🎯 Goals & Use Cases
- **Goal 1 (Embodied Upper-Body Actions — `Lean`, `Free-Look` & `Step-Up / Mantle`):** Empower the player with three tactile physical actions that exploit having a complete 51-bone humanoid body rather than floating viewmodel arms: collision-clamped `Q`/`E` upper-torso corner leaning (`±14.0°` spinal bend, `±0.22 m` eye arc, planted feet, authentic leaning floor shadow), `Alt` decoupled neck/head free-look (`±65.0°` over-the-shoulder swivel while preserving locomotion heading), and contextual `Space` obstacle step-up (`0.25–0.65 m`) and two-hand chest mantling (`0.65–1.50 m`) onto `BlockLowStep`, `BlockChestPlatform`, and `BlockWaistCube`.
- **Goal 2 (Grounded Kinesthetic Camera & Momentum Mass With Comfort Control):** Replace 1-frame velocity step changes and dead-flat camera rails with responsive grounded acceleration/deceleration inertia (`28.0 / 32.0 m/s²`), gait-phase-locked Lissajous stride bob, pre-landing velocity knee-absorption dip, subtle strafe roll (`±1.2°`), and calm idle breathing micro-sway—all uniformly scalable from `1.0f` down to `0.0f` via `ImmersionMotionScale` without disturbing base `CameraPivot` near-plane clearance.
- **Goal 3 (Deterministic Procedural 3D Foley Audio via `rFXGen` & `IAudioService`):** Introduce a pooled, `#if GODOT`-safe `IAudioService` (`AudioService`) and reproducible Tier-1 `104`-byte `.rfx` synthesis patches (`snd/Sound/`) compiled to Mono (`44100 Hz, 16-bit, 1-ch`) spatial `.wav` assets (`res://assets/audio/sfx/Sfx*.wav`) synchronized directly to normalized animation foot-plant phases, impact speeds, stance shifts, and mantle hand-plants.
- **Goal 4 (Diegetic HUD Focus Mode & Zero-Conflict Cross-Feature Composition):** Add a `Tab` (`ui_immersion_hud_toggle`) HUD Focus toggle and contextual unarmed idle auto-fade on `UiCrosshair` (`0` new `.png` textures), and guarantee zero keybinding collisions and clean state interlocks with `First-Person Sprinting` (`Shift`), `First-Person Held Weapons` (`1/2/0/H/V/LMB/RMB/Wheel`), `Natural Mesh Animations` (`F`), and `Multi-Model Character Selection` (`Escape`).
- **Use Case A (Tactile Corner Peeking Past `BlockTallPillarLeft`):** Standing behind `BlockTallPillarLeft` (`2.80 m` tall) or `BlockChestPlatform` (`1.40 m`), the player holds `E` (`game_lean_right`). `Spine` and `Chest` flex `+14.0°` rightward while `Hips` and feet stay planted behind cover; `CameraPivot` arcs `+0.22 m` right and `-0.035 m` down with `+6.5°` roll, casting a visibly tilted head-and-torso shadow across the floor. Pressing flush against the pillar clamps lateral travel smoothly via `LeanClearanceCast` so the `0.04 m` near clip plane never penetrates the sandstone block.
- **Use Case B (Over-the-Shoulder Free-Look Stride Inspection):** While walking (`4.0 m/s`) or sprinting (`6.5 m/s`) straight toward `WallNorth`, the player holds `Alt` (`game_freelook`) and sweeps the mouse `-55°` left and `-45°` downward. `EntPlayer` maintains an unwavering northward trajectory while the camera pivots over the character's left clavicle—revealing the pumping clay deltoid, forearm, hip, and leg stride from an oblique anatomical angle—then smoothly spring-centers (`12.0 1/s`) when `Alt` is released.
- **Use Case C (Chest-Height Mantle Onto `BlockChestPlatform` & Elevated Drop Landing):** Walking or sprinting up to `BlockChestPlatform` (`top Y = 1.40 m`) and pressing `Space` (`game_jump`) within `<= 0.72 m` triggers `ChestMantle` (`0.68 s`): both clay hands plant onto the charcoal block's top edge, the torso heaves upward and forward along a collision-cleared Hermite arc without snagging the `0.30 m` capsule, and the player stands atop the `1.40 m` platform able to peer `-85°` over the drop past their toes. Stepping off the edge accelerates downward to `~5.24 m/s`, triggering a cushioned `-0.072 m` knee-flex camera dip and `SfxLandHeavy.wav` upon floor contact.
- **Use Case D (Calm Diegetic Exploration With Phase-Locked Acoustics):** Pressing `Tab` (`ui_immersion_hud_toggle`) switches `UiCrosshair` to `ContextualAutoFade`. As the player strolls quietly across `Lvl01Showcase`, each downward-visible heel strike coincides to the exact animation phase with a spatialized Mono `SfxFootstepStone01/02.wav` footfall beneath `Foot.L` / `Foot.R` (`-6.0 dB` quieter when crouched under `BlockCrouchLintel`), while the center reticle softly fades to `20%` alpha after `2.5 s` of calm gaze and snaps back to `100%` alpha as soon as the player lines up a mantle ledge or toggles readiness.

## 👥 Target Audience / User Roles
- **Showcase Players & Technical Evaluators:** Experiencing heightened physical embodiment, vertical obstacle interaction, spatial audio grounding, and reduced UI friction inside `Lvl01Showcase`.
- **Motion-Sensitive Players & Accessibility Testers:** Tuning or zeroing additive camera motion (`ImmersionMotionScale = 0.0f`) while retaining full access to `Lean`, `Free-Look`, `Mantle`, and 3D spatial audio.
- **Gameplay, Animation & Audio Engineers:** Extending `BodyFPS` atop modular pure-C# kinematics (`ImmersionKinematics`), `SkeletonModifier3D` upper-body composition, and the repository's canonical `rFXGen` -> `IAudioService` pipeline.

## ⚙️ Functional Requirements
- [ ] **Requirement 1 (IMM-1 — Full-Body Upper-Torso Corner Lean Action `Q` / `E`):** Implement embodied lateral leaning driven by `InputActions.GameLeanLeft` (`game_lean_left`, default `Key.Q`) and `InputActions.GameLeanRight` (`game_lean_right`, default `Key.E`):
  - Default to **Hold-to-Lean** (`[Export] public bool ToggleLean { get; set; } = false;`), canceling cleanly to center (`0.0f`) when both `Q` and `E` are held simultaneously, when forward sprinting engages (`IsSprinting == true`), when mantling begins, or when cursor capture is released.
  - Bend `Spine` (`35%`) and `Chest` (`65%`) laterally up to `DefaultMaxTorsoLeanDegrees = 14.0f` via `SkeletonModifier3D` while keeping `Hips`, `UpperLeg`, `LowerLeg`, and `Foot` grounded inside `EntPlayer`'s stationary/moving capsule.
  - Offset `CameraPivot` laterally along an anatomical spinal arc (`DefaultStandingLeanOffsetMeters = 0.22f`, `DefaultCrouchLeanOffsetMeters = 0.16f`, `DefaultLeanVerticalDropMeters = 0.035f` scaled by `leanFactor * leanFactor`) with comfortable horizon roll (`DefaultMaxCameraLeanRollDegrees = 6.5f`) and `0.80x` horizontal walk-speed modulation at full lean.
  - Sweep a lateral `ShapeCast3D` (`LeanClearanceCast`, `SphereShape3D` `radius = 0.10 m`, excluding `EntPlayer` RID) from the centered eye anchor toward the target leaned eye position each physics tick, clamping effective lean magnitude to `max(0.0f, safeFraction - clearanceMargin)` so `Camera3D` (`Near = 0.04 m`) maintains `>= 0.06 m` wall separation at all angles.
- [ ] **Requirement 2 (IMM-2 — Decoupled Neck / Head Free-Look Action `Alt`):** Implement independent gaze swiveling via `InputActions.GameFreelook` (`game_freelook`, default `Key.Alt`):
  - While `game_freelook` is held during captured gameplay, lock `EntPlayer` locomotion heading (`BodyYawRadians`) and accumulate relative horizontal mouse deltas into `FreelookYawOffsetRadians` clamped within `[-65.0°, +65.0°]` (`±1.134464f` rad) while continuing normal `[-85.0°, +85.0°]` vertical pitch on `CameraPivot`.
  - Apply `FreelookYawOffsetRadians` to `CameraPivot.Rotation.Y` and distribute `35%` cervical/thoracic yaw follow (`Neck` `25%`, `Chest` `10%`) on `Skeleton3D` so downward over-the-shoulder views frame the clavicle/shoulder cleanly without neck-collar clipping (`cam_dist >= 0.065 m`) and cast a gaze-aligned `HeadMesh` shadow.
  - Upon releasing `game_freelook` (or initiating a mantle / losing cursor capture), smoothly decay `FreelookYawOffsetRadians` back to `0.0f` at `DefaultFreelookReturnSpeed = 12.0f` (`1/s`) while preserving `BodyYawRadians`.
- [ ] **Requirement 3 (IMM-3 — Collision-Verified Two-Tier Obstacle Step-Up & Chest Mantle Action):** Enable contextual obstacle climbing when `InputActions.GameJump` (`game_jump`, `Key.Space`) is pressed while facing a `StaticBody3D` obstacle within `DefaultMantleMaxForwardReachMeters = 0.72f`:
  - **Three-Stage Physics Probe Validation (Prior to Takeoff):**
    1. *Forward Face Probe:* Horizontal wall/obstacle hit within `<= 0.72 m` whose surface normal is predominantly horizontal (`|normal.Y| <= 0.25f`) and aligned against player forward facing (`dot(forward, -normal) >= 0.55f`).
    2. *Ledge Top Elevation Probe:* Downward vertical cast `0.28 m` inset beyond the hit face from `Y = currentFootY + 1.65 m` down to `currentFootY + 0.25 m`, resolving `ledgeTopY` with walkable surface slope (`topNormal.Y >= 0.85f`) and relative height $\Delta H = \text{ledgeTopY} - \text{currentFootY} \in [0.25\text{ m}, 1.50\text{ m}]$.
    3. *Destination Capsule Volume Validation:* Test unobstructed capsule occupancy at `(ledgeStandXZ, ledgeTopY)` using the active `CharacterRigProfile` standing height (`1.70 m` Female / `1.85 m` Male + `0.02 m` margin), falling back to crouched landing (`1.15 m` / `1.22 m`, `IsCrouched = true`) if overhead clearance above the ledge lies between crouched and standing thresholds, and **rejecting** the mantle (falling back to normal vertical jump) if even crouched capsule volume is obstructed or if $\Delta H > 1.50\text{ m}$ (e.g., `BlockRearAnchor` `1.60 m`, `BlockTallPillar*` `2.20–2.80 m`, `Wall*` `4.00 m`).
  - **Tier Classification & Trajectory Execution:**
    - `MantleTier.LowStepUp` ($\Delta H \in [0.25\text{ m}, 0.65\text{ m}]$, duration `0.38 s`, e.g., `BlockLowStep` `0.50 m`): Smooth single-stride elevation curve with `+0.04 m` vertical camera crest and `±1.8°` weight-shift roll.
    - `MantleTier.ChestMantle` ($\Delta H \in (0.65\text{ m}, 1.50\text{ m}]$, duration `0.68 s`, e.g., `BlockChestPlatform` `1.40 m`, `BlockWaistCube` `1.45 m`): Two-phase vertical-first Hermite trajectory (`u in [0.00..0.62]` vertical pull-up clearing `ledgeTopY + 0.03 m`, `u in [0.45..1.00]` forward step-onto-ledge translation) paired with bilateral palm placement on the front ledge edge (`±0.18 m` shoulder width) and a grounded camera exertion pitch/roll curve (`-6.0° -> +3.0° -> 0.0°`).
- [ ] **Requirement 4 (IMM-4 — Dual-Rig `Mantle` Animation & Hand-Plant IK Compatibility):**
  - Author and export a grounded `18`-frame (`0.75 s` at `24 FPS`) `"Mantle"` NLA action in `helpers/blender/build_character_models.py` across both `src/Runtime/assets/models/MdlFemaleBase.glb` and `src/Runtime/assets/models/MdlMaleBase.glb` (preserving the exact 51-bone hierarchy, `HeadMesh`/`BodyMesh` split, and `0` textures), verified programmatically for camera near-plane collar clearance (`cam_dist >= 0.065 m`).
  - Expose `IsMantling` and `MantleHandOverrideWeight` (`[0.0f, 1.0f]`) on `EntPlayerController` so any active held weapon (`First-Person Held Weapons`) or passive wall-touch solver (`Natural Mesh Animations`) cleanly tucks/yields during the vault and restores immediately upon completion.
- [ ] **Requirement 5 (IMM-5 — Grounded Horizontal Momentum Inertia):** Extend `FirstPersonKinematics` and `EntPlayerController._PhysicsProcess` with smooth horizontal velocity acceleration/braking rather than single-tick velocity snapping:
  - Accelerate grounded planar velocity toward target `(velX, velZ)` at `DefaultGroundAcceleration = 28.0f` (`m/s²`, reaching `4.0 m/s` in `~0.14 s`) and decelerate on input release at `DefaultGroundDeceleration = 32.0f` (`m/s²`, stopping cleanly within `~0.125 s` / `~0.25 m` without slippery ice-skating).
  - Apply `DefaultAirControlAcceleration = 9.0f` (`m/s²`) while airborne so jump/sprint-jump horizontal momentum is physically conserved while permitting subtle mid-air trajectory trim.
- [ ] **Requirement 6 (IMM-6 — Gait-Synchronized Kinesthetic Camera Rig & Accessibility Comfort Scale):** Mount an additive `CameraKinestheticOffset` (`Node3D`) child beneath `CameraPivot` (`CameraPivot -> CameraKinestheticOffset -> Camera3D`) driven by pure C# `ImmersionKinematics.StepCameraKinesthetics(...)`:
  - **Phase-Locked Stride Bob:** Sample normalized playback phase $\phi \in [0, 1)$ directly from `AnimationPlayer` during grounded movement (`Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchWalk`) to compute lateral weight sway $\Delta X = A_x \sin(2\pi \phi)$ (`±0.009 m` walk, `±0.014 m` sprint, `±0.005 m` crouch) and vertical double-step oscillation $\Delta Y = -A_y |\cos(2\pi \phi)|$ (`0.014 m` walk, `0.024 m` sprint, `0.008 m` crouch) so downward visual foot strikes, camera troughs, and footstep audio stay `100%` phase-locked.
  - **Landing Knee-Compression Impulse:** When transitioning from airborne (`!wasOnFloor`) to grounded (`isOnFloor`) with downward pre-impact speed $v_{\text{impact}} = -\min(0, v_y) \ge 1.5\text{ m/s}$, inject a critically damped vertical compression impulse ($\Delta Y_{\min} = -\text{clamp}(v_{\text{impact}} \times 0.014\text{ s}, 0.015\text{ m}, 0.085\text{ m})$, brief pitch nod up to `-1.8°`, recovery `~0.28 s`), strictly clamped so total eye drop never encroaches on the `0.065 m` chest near-plane clearance floor.
  - **Strafe / Turn Vestibular Roll & Idle Breathing:** Apply critically damped strafe roll (`±1.2°` max on lateral velocity) and calm `0.25 Hz` sinusoidal idle breathing micro-pitch (`±0.18°`, `±0.002 m` Y).
  - **Motion-Comfort Accessibility Scale (`ImmersionMotionScale`):** Multiply all additive kinesthetic camera bob, roll, landing-dip, and breathing amplitudes by `[Export(PropertyHint.Range, "0.0,1.0,0.05")] public float ImmersionMotionScale { get; set; } = 1.0f;` (persisted optionally under `[immersion] motion_scale` in `user://settings.cfg`), guaranteeing `ImmersionMotionScale == 0.0f` produces **exact zero** additive camera translation/rotation offsets.
- [ ] **Requirement 7 (IMM-7 — Procedural `rFXGen` 3D Foley Audio Assets & Pooled `IAudioService`):**
  - Author reproducible `104`-byte Tier-1 `.rfx` v200 patches under `snd/Sound/` and compile runtime `.wav` files via `.agents/skills/rfxgen-sound-effects/scripts/build_rfx_sfx.py` (`-2.0 dBFS` peak normalization, `edit/loop_mode=0`):
    - **Mono Spatial SFX (`44100 Hz, 16-bit, 1-ch`, `src/Runtime/assets/audio/` -> `res://assets/audio/sfx/`):** `SfxFootstepStone01.wav`, `SfxFootstepStone02.wav`, `SfxJumpTakeoff.wav`, `SfxLandSoft.wav`, `SfxLandHeavy.wav`, `SfxStanceShift.wav`, and `SfxMantleGrab.wav`.
    - **Stereo UI Cue (`44100 Hz, 16-bit, 2-ch`, `src/Runtime/assets/audio/` -> `res://assets/audio/ui/`):** `SfxUiHudFocusToggle.wav`.
  - Register singleton `IAudioService` -> `AudioService` in `src/Runtime/Core/Services/GameBootstrapper.cs` (`#if GODOT`-guarded for `dotnet test` execution without Godot runtime), managing `Master`, `SFX`, and `UI` audio buses, an `8`-voice pooled `AudioStreamPlayer3D` ring, a `4`-voice `AudioStreamPlayer` UI pool, `±0.05` pitch randomization, per-frame same-cue deduplication, and `IFeatureService.IsSfxEnabled` gating.
  - Trigger footsteps deterministically from pure C# `ImmersionKinematics.DetectFootstepPhaseCrossing(previousPhase, currentPhase)` at normalized left/right foot-plant phases (`0.05f` and `0.55f`), positioned at `(0, 0.02, 0)` foot level and scaled by locomotion mode (`-6.0 dB` `CrouchWalk`, `0.0 dB` `Walk`, `+2.5 dB` `Run`).
- [ ] **Requirement 8 (IMM-8 — Diegetic HUD Focus Toggle `Tab` & Contextual `UiCrosshair` Auto-Fade):**
  - Register `InputActions.UiImmersionHudToggle` (`ui_immersion_hud_toggle`, default `Key.Tab`) in `src/Runtime/project.godot` and `src/Runtime/Core/InputActions.cs`.
  - Extend pure C# `src/Runtime/Scripts/Core/CrosshairLayout.cs` with `HudImmersionMode` (`AlwaysVisible = 0`, `ContextualAutoFade = 1`, `MinimalHidden = 2`) and `ComputeTargetOpacity(...)`:
    - `AlwaysVisible` *(Default — preserves 100% existing `e2e_probe.gd` crosshair pixel assertions at startup)*: `Opacity = 1.0f` whenever `ShouldBeVisible(...)` is `true`.
    - `ContextualAutoFade`: Fades `UiCrosshair.Modulate.A` smoothly (`2.5 1/s`) to `0.20f` after `2.5 s` of calm unarmed exploration (low angular look rate, not leaning, not facing a valid mantle ledge within `0.72 m`, and no weapon raised above `Unarmed`), snapping smoothly (`10.0 1/s`) back to `1.0f` on brisk gaze motion, lean, mantle proximity, or weapon readiness.
    - `MinimalHidden`: Suppresses 2D HUD overlays (`Opacity = 0.0f`) for pure unmediated first-person immersion until toggled again via `Tab`.
- [ ] **Requirement 9 (IMM-9 — `IFeatureService` Toggles, Zero-Allocation Interop & Pure C# `Scripts.Core` Boundary):**
  - Add `[ExportGroup("Gameplay Mechanics")]` toggles `EnableLeaning = true`, `EnableFreelook = true`, `EnableMantling = true`, `[ExportGroup("Post-Processing")]` / `[ExportGroup("Immersion & Camera")]` `EnableCameraKinesthetics = true`, `[ExportGroup("Audio & Music")]` `EnableSfx = true`, and `[ExportGroup("UI & HUD")]` `EnableDiegeticHudFade = true` across `FeatureConfig.cs`, `src/Runtime/FeatureConfig.tres`, `IFeatureService.cs`, and `FeatureService.cs`.
  - Pre-allocate all `static readonly StringName` input, animation (`"Mantle"`), and audio bus identifiers (`0` per-tick `StringName` allocations per `[MAJ-02]`).
  - Isolate all state machines and math inside `ImmersionKinematics.cs` under `src/Runtime/Scripts/Core/` (`namespace Scripts.Core`, zero `using Godot;` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj`) with exhaustive `float.IsFinite` input sanitization.
- [ ] **Requirement 10 (IMM-10 — Explicit Out-of-Scope Boundaries & Repository Standards Compliance):**
  - **Explicitly Out of Scope:** 3D surface/environment textures or decals (prohibited by `ADR-0001`), 3D post-processing shaders (vignettes, chromatic aberration, motion blur, depth-of-field, or lens distortion — prohibited by `check_r3_godot.py`), new `.png` HUD reticle icons (prohibited without an `ADR-0002` exception; mantle readiness uses opacity modulation on existing `IcnCrosshair.png` only), stamina bars or Parkour wall-running/ledge-hanging, background music tracks (`Bgm*`), multi-level arenas beyond `Lvl01Showcase.tscn`, modifications to `./img/`, or edits to `doc/**/_*_Template.md`.
  - **C# Standards Preservation:** Strictly enforce `#nullable enable`, Allman braces, single `result` return variable per non-`void` method, explicit `this.` qualifiers, `#region` wrappers (including inner constructor regions per `[MIN-03]`), XML doc comments, and `//Do nothing` comments in empty branches.

## 🎨 UI/UX Design & Interactions

### 1. Embodied Immersion Actions & Sensory Matrix

| Immersion Pillar | Player Trigger / Driver | Physical Body & Skeleton Response | First-Person `Camera3D` Response | Acoustic (`IAudioService`) & HUD Response |
|---|---|---|---|---|
| **Corner Peek Lean (`IMM-1`)** | Hold `Q` (`game_lean_left`) / `E` (`game_lean_right`) | `Spine` (`35%`) + `Chest` (`65%`) flex `±14.0°`; `Hips`/feet stay planted; leaning shadow cast on floor | Lateral eye arc `±0.22 m` (`±0.16 m` crouched), `-0.035 m` Y drop, `±6.5°` roll; clamped `>= 0.06 m` from walls | Soft `SfxStanceShift.wav` (`-8 dB`) on full lean entry; wakes auto-faded `UiCrosshair` to `1.0` alpha |
| **Head Free-Look (`IMM-2`)** | Hold `Alt` (`game_freelook`) + Mouse Move | `EntPlayer` maintains `BodyYaw` path; `Neck` (`25%`) + `Chest` (`10%`) twist toward gaze; `ShadowsOnly` head shadow turns | `CameraPivot` swivels up to `±65.0°` yaw + `±85.0°` pitch over own shoulder/arm; spring-returns at `12.0 1/s` on release | Footsteps continue along `BodyYaw` cadence; calm free-look allows `ContextualAutoFade` reticle dimming |
| **Low Step-Up (`IMM-3`)** | Press `Space` (`game_jump`) facing `0.25–0.65 m` ledge (`<= 0.72 m`) | Quick athletic step onto `BlockLowStep` (`0.50 m`) without snagging capsule | `0.38 s` smooth Hermite lift, `+0.04 m` effort crest, `±1.8°` weight-shift roll | `SfxStanceShift.wav` + single firm `SfxFootstepStone01.wav` on top-surface plant |
| **Chest Mantle (`IMM-3/4`)** | Press `Space` (`game_jump`) facing `0.65–1.50 m` ledge (`<= 0.72 m`) | `"Mantle"` clip + bilateral palm contact on `BlockChestPlatform` (`1.40 m`) / `BlockWaistCube` (`1.45 m`) edge | `0.68 s` vertical-first pull-up arc, `-6° -> +3° -> 0°` pitch curve, full downward ledge-drop view at completion | `SfxMantleGrab.wav` on palm plant (`u = 0.12`) + `SfxFootstepStone02.wav` on boot plant (`u = 0.88`) |
| **Kinesthetic Camera & Landing (`IMM-5/6`)** | Continuous velocity, animation phase $\phi$, & floor impact $v_y$ | Grounded `28/32 m/s²` XZ inertia drives smooth `AnimationPlayer` gait phase | Phase-locked stride bob (`±14 mm` walk / `±24 mm` sprint), `±1.2°` strafe roll, up to `-85 mm` knee landing dip (`x ImmersionMotionScale`) | Phase-locked `SfxFootstepStone01/02.wav` at $\phi \in \{0.05, 0.55\}$; `SfxLandSoft` / `SfxLandHeavy` scaled by $v_{\text{impact}}$ |
| **Diegetic HUD Focus (`IMM-8`)** | Press `Tab` (`ui_immersion_hud_toggle`) | Unchanged (`100%` non-blocking HUD state) | Unobstructed pure clay-and-shadow 3D viewport framing | `SfxUiHudFocusToggle.wav` (Stereo `-6 dB`); cycles `AlwaysVisible` -> `ContextualAutoFade` -> `MinimalHidden` |

### 2. `Lvl01Showcase` Obstacle Ledge Classification (`Female` `1.70 m` & `Male` `1.85 m`)

All coordinates reference the committed `StaticBody3D` blocks in `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn` (`lines 120–245`) from floor `Y = 0.00 m`:

| Showcase Object | Top Surface `Y` | Underside / Ceiling | Contextual `Space` (`<= 0.72 m`) Outcome | Physical Rationale |
|---|---|---|---|---|
| **`BlockLowStep`** | `0.50 m` | Open (`4.0 m`) | **`MantleTier.LowStepUp` (`0.38 s`)** | $\Delta H = 0.50\text{ m} \in [0.25, 0.65\text{ m}]$; standing capsule (`1.70 / 1.85 m`) clears top surface cleanly |
| **`BlockChestPlatform`** | `1.40 m` | Open (`4.0 m`) | **`MantleTier.ChestMantle` (`0.68 s`)** | $\Delta H = 1.40\text{ m} \in (0.65, 1.50\text{ m}]$; sternum-height two-hand palm vault onto `2.2 x 1.6 m` platform |
| **`BlockWaistCube`** | `1.45 m` | Open (`4.0 m`) | **`MantleTier.ChestMantle` (`0.68 s`)** | $\Delta H = 1.45\text{ m} \in (0.65, 1.50\text{ m}]$; upper-chest vault onto `1.4 x 1.4 m` sandstone cube |
| **`BlockCrouchLintel`** | `1.60 m` | Underside `1.30 m` | **Rejected -> Standard Jump Check** | $\Delta H = 1.60\text{ m} > 1.50\text{ m}$ max chest-mantle threshold (and underneath portal `hasCeilingObstruction` blocks jump) |
| **`BlockRearAnchor`** | `1.60 m` | Open (`4.0 m`) | **Rejected -> Standard Vertical Jump** | $\Delta H = 1.60\text{ m} > 1.50\text{ m}$ eye-level landmark limit |
| **`BlockTallPillarRight` / `Left`** | `2.20 m` / `2.80 m` | Open (`4.0 m`) | **Rejected -> Standard Vertical Jump** | Architectural columns above reachable chest-mantle envelope; ideal for `Q`/`E` corner-peek leaning |
| **`WallNorth/South/East/West`** | `4.00 m` | Perimeter seal | **Rejected -> Standard Vertical Jump** | `4.00 m` room boundary containment preserved (`100%` escape-proof) |

### 3. Embodied Action & Locomotion Interlock State Machine

```mermaid
stateDiagram-v2
    state "Grounded & Airborne Locomotion" as Loco {
        [*] --> GroundedStand
        GroundedStand --> LeaningPeek : Hold Q / E (Clamped by LeanClearanceCast)
        LeaningPeek --> GroundedStand : Release Q / E or Engage Sprint
        GroundedStand --> GroundedCrouch : Hold/Toggle Ctrl or C
        GroundedCrouch --> CrouchedLeanPeek : Hold Q / E (+/-0.16 m Clamped Arc)
        CrouchedLeanPeek --> GroundedCrouch : Release Q / E
        GroundedStand --> Airborne : Space (Open Floor or Ledge > 1.50 m)
        Airborne --> LandingCompression : Touch Floor (v_impact >= 1.5 m/s -> Knee Dip + SfxLand*)
        LandingCompression --> GroundedStand : Spring Settle (~0.28 s)
    }

    state "Contextual Obstacle Traverse (Priority Action)" as Traverse {
        LowStepUp : LowStepUp (0.25..0.65 m, 0.38 s)
        ChestMantle : ChestMantle (0.65..1.50 m, 0.68 s)
    }

    GroundedStand --> LowStepUp : Space + Facing Ledge <= 0.72 m (0.25..0.65 m) & Capsule Clear
    GroundedStand --> ChestMantle : Space + Facing Ledge <= 0.72 m (0.65..1.50 m) & Capsule Clear
    LeaningPeek --> ChestMantle : Space + Facing Ledge (Auto-Centers Lean)
    LowStepUp --> GroundedStand : Hermite Trajectory Complete
    ChestMantle --> GroundedStand : Standing Headroom Clear on Ledge
    ChestMantle --> GroundedCrouch : Only Crouch Headroom Clear on Ledge

    state "Orthogonal Gaze & HUD Overlay Channels" as GazeHud {
        AlignedGaze --> FreelookSwivel : Hold Alt (+/-65 deg Neck/Camera Yaw, BodyYaw Locked)
        FreelookSwivel --> AlignedGaze : Release Alt (12.0 1/s Smooth Return)
        HudAlwaysVisible --> HudContextualFade : Press Tab
        HudContextualFade --> HudMinimalHidden : Press Tab
        HudMinimalHidden --> HudAlwaysVisible : Press Tab
    }
```

### 4. Centralized Input Controls & Non-Collision Matrix

Every new action is registered in `src/Runtime/project.godot` and `src/Runtime/Core/InputActions.cs` with `0.2` deadzone and **zero overlap** against implemented bindings (`WASD`, `Arrows`, `Space`, `Ctrl`/`C`, `Escape`) or sibling in-review bindings (`Shift` sprint, `F` hand inspect, `1`/`2`/`0`/`H`/`V`/`LMB`/`RMB`/`MouseWheel` staged weapons):

| `InputActions` Constant | `InputMap` Action | Default Physical Key | Deadzone | Immersion Action Behavior |
|---|---|---|---|---|
| `InputActions.GameLeanLeft` | `game_lean_left` | `Q` (`81`) | `0.2` | Hold (or optional toggle) for leftward upper-torso & eye-arc corner peek (`-14°` torso, `-0.22 m` X, `-6.5°` roll) |
| `InputActions.GameLeanRight` | `game_lean_right` | `E` (`69`) | `0.2` | Hold (or optional toggle) for rightward upper-torso & eye-arc corner peek (`+14°` torso, `+0.22 m` X, `+6.5°` roll) |
| `InputActions.GameFreelook` | `game_freelook` | `Alt` (`4194328`) | `0.2` | Decouple head/camera yaw (`±65°`) from `CharacterBody3D` movement heading while held; smooth spring-center on release |
| `InputActions.GameJump` *(Contextual)* | `game_jump` | `Space` (`32`) | `0.2` | Executes `LowStepUp` (`0.25–0.65 m`) or `ChestMantle` (`0.65–1.50 m`) when facing a valid clear ledge `<= 0.72 m`; otherwise standard vertical jump |
| `InputActions.UiImmersionHudToggle` | `ui_immersion_hud_toggle` | `Tab` (`4194306`) | `0.2` | Cycle `HudImmersionMode` (`AlwaysVisible` -> `ContextualAutoFade` -> `MinimalHidden`) with `SfxUiHudFocusToggle.wav` |

## 💻 Technical Details

### 1. Pure C# Immersion Kinematics & Cadence Solvers (`src/Runtime/Scripts/Core/`)
Add `ImmersionKinematics.cs` inside `src/Runtime/Scripts/Core/` (`namespace Scripts.Core`, **zero `using Godot;` dependency**, linked into `src/Runtime.Tests/Runtime.Tests.csproj`), adhering strictly to `#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` wrappers, XML doc comments, and `//Do nothing` empty branches:

- **`LeanState` & `StepLean(...)`:**
  - Tracks `RawLeanTarget` (`-1.0f`, `0.0f`, `+1.0f`), `SmoothedLeanFactor` (`[-1.0f, +1.0f]`, interpolated via critically damped spring $\omega = 14.0\text{ rad/s}$), `ClampedLeanFactor` (bounded by lateral `obstacleSafeFraction` and `CameraNearMargin = 0.06f`), `CameraLateralOffsetMeters`, `CameraVerticalDropMeters` ($-\Delta Y_{\text{lean}} \cdot f^2$), `CameraRollRadians`, `SpineRollRadians`, `ChestRollRadians`, and `MoveSpeedMultiplier` ($1.0 - 0.20 |f|$).
- **`FreelookState` & `StepFreelook(...)`:**
  - Maintains decoupled `BodyYawRadians` (`[-π, π)`) and `HeadYawOffsetRadians` (`[-1.134464f, +1.134464f]` = `±65.0°`). When `isFreelookActive == true`, routes `-mouseDeltaX * sensitivity` into `HeadYawOffsetRadians`; when `isFreelookActive == false`, routes `-mouseDeltaX * sensitivity` into `BodyYawRadians` while exponentially decaying `HeadYawOffsetRadians` toward `0.0f` at `12.0f 1/s`.
- **`MantleCandidate`, `MantleState` & `EvaluateMantleTrajectory(...)`:**
  - `ClassifyMantleLedge(...)` validates forward distance (`<= 0.72 m`), wall normal horizontality (`|ny| <= 0.25f`), ledge height delta ($\Delta H \in [0.25\text{ m}, 1.50\text{ m}]$), top surface flatness (`topNy >= 0.85f`), and standing vs. crouched destination capsule clearance.
  - `StepMantle(...)` evaluates normalized progress $u = \text{clamp}(t / T, 0, 1)$ along a vertical-lead Hermite spline:
    $$y(u) = y_0 + (y_1 - y_0)\,\text{smoothstep}(0.0, 0.72, u) + h_{\text{crest}}\sin(\pi u), \qquad \mathbf{p}_{xz}(u) = \mathbf{p}_{xz,0} + (\mathbf{p}_{xz,1} - \mathbf{p}_{xz,0})\,\text{smoothstep}(0.38, 1.0, u)$$
    Raising feet above `ledgeTopY` *before* advancing horizontally over the ledge eliminates corner-snagging on `BoxShape3D` edges while `EntPlayer` remains collision-safe.
- **`StepPlanarVelocityWithInertia(...)`:**
  - Advances current `(velX, velZ)` toward target `ComputeHorizontalVelocity(...)` by `maxDelta = accel * deltaSeconds` (`28.0 m/s²` grounded accelerating, `32.0 m/s²` grounded braking, `9.0 m/s²` airborne), sanitizing all non-finite inputs to `(0.0f, 0.0f)`.
- **`CameraKinestheticState` & `StepCameraKinesthetics(...)`:**
  - Computes bounded additive `(OffsetX, OffsetY, OffsetZ, PitchOffsetRadians, RollOffsetRadians)` scaled uniformly by `Math.Clamp(immersionMotionScale, 0.0f, 1.0f)`, enforcing hard safety clamps (`|OffsetX| <= 0.03f`, `OffsetY >= -0.085f` and `<= +0.035f`, `|PitchOffset| <= 3.0°`, `|RollOffset| <= 2.5°`) so downward `-85°` pitch never violates the `0.04 m` near clip plane.
- **`DetectFootstepPhaseCrossing(...)` & `ComputeLandingAudioIntensity(...)`:**
  - `DetectFootstepPhaseCrossing(float prevNormalizedPhase, float currNormalizedPhase, bool isMovingOnFloor)` detects wrap-safe crossings of `LeftFootPlantPhase = 0.05f` and `RightFootPlantPhase = 0.55f`, returning `FootstepTrigger` (`None`, `LeftFoot`, `RightFoot`) with zero duplicate firing on stationary frames.
  - `ComputeLandingAudioIntensity(float preImpactVerticalVelocity)` maps downward impact speeds `[1.5 m/s, 8.0 m/s]` into normalized `[0.0f, 1.0f]` gain and selects `Soft` (`< 4.5 m/s`) vs. `Heavy` (`>= 4.5 m/s`) cue tier.

### 2. Godot 4.7 Scene Hierarchy & Node Wiring (`src/Runtime/Entities/Player/`)
```text
EntPlayer (CharacterBody3D — EntPlayerController.cs)
├── CollisionShape3D (CapsuleShape3D: r=0.30 m, h=1.70 / 1.85 m, resource_local_to_scene=true)
├── CeilingCheck (ShapeCast3D — SphereShape3D r=0.28 m, overhead standing clearance guard)
├── MantleProbeRig (Node3D — rotated by BodyYaw)
│   ├── ForwardWallCheck (ShapeCast3D — SphereShape3D r=0.12 m at Y=0.55 m -> (0, 0, -0.72), enabled=false, forced on jump press)
│   └── LedgeTopCheck (RayCast3D / ShapeCast3D — SphereShape3D r=0.14 m cast downward at forward ledge inset, enabled=false)
├── MdlFemaleBase (or active Mdl* rig)
│   ├── Armature/Skeleton3D (51 unchanged deform bones)
│   │   ├── BodyMesh (MeshInstance3D — ShadowCastingSetting.On)
│   │   ├── HeadMesh (MeshInstance3D — ShadowCastingSetting.ShadowsOnly)
│   │   └── ImmersionSkeletonModifier (EntPlayerImmersionModifier : SkeletonModifier3D — Spine/Chest lean + Neck freelook twist)
│   └── AnimationPlayer (Idle, Walk, WalkBack, StrafeLeft, StrafeRight, Run, CrouchIdle, CrouchWalk, Jump, Mantle)
├── FootstepAudioOrigin (Node3D — local pos=(0, 0.02, 0), anchor for 3D spatial footfall & landing SFX)
└── CameraPivot (Node3D — eye height + lean lateral/vertical arc + pitch & freelook yaw)
    ├── LeanClearanceCast (ShapeCast3D — SphereShape3D r=0.10 m sweeping laterally from centered eye to leaned target)
    └── CameraKinestheticOffset (Node3D — additive stride bob, landing knee dip, strafe/lean roll & idle breathing * ImmersionMotionScale)
        └── Camera3D (current=true, fov=80.0, near=0.04, far=200.0)
```
- **On-Demand Zero-Idle Physics Probes:** Just like `CeilingCheck` (`EntPlayerController.cs`, `lines 254–258, 787`), `ForwardWallCheck`, `LedgeTopCheck`, and `LeanClearanceCast` keep `Enabled = false` at rest and invoke `ForceShapecastUpdate()` **only** on ticks where `jumpJustPressed == true` or `|rawLeanTarget| > 0.001f`, incurring `0.00 ms` physics overhead during ordinary straight-line walking.

### 3. Two-Tier Procedural `rFXGen` Audio Pipeline & `IAudioService` (`snd/Sound/` -> `src/Runtime/assets/audio/`)
Following `.agents/skills/rfxgen-sound-effects/SKILL.md` and `doc/93 Resource Naming.md` (Section 2, line 36):
- **Tier-1 Reproducible `.rfx` Masters (`snd/Sound/`):** Commit `8` deterministic `104`-byte `.rfx` parameter patches (`SfxFootstepStone01.rfx`, `SfxFootstepStone02.rfx`, `SfxJumpTakeoff.rfx`, `SfxLandSoft.rfx`, `SfxLandHeavy.rfx`, `SfxStanceShift.rfx`, `SfxMantleGrab.rfx`, `SfxUiHudFocusToggle.rfx`) authored via `.agents/skills/rfxgen-sound-effects/scripts/build_rfx_sfx.py`.
- **Tier-2 Runtime `.wav` Exports (`src/Runtime/assets/audio/`):**
  - Positional world foley under `res://assets/audio/sfx/` compiled strictly as **Mono (`44100,16,1`)** normalized to `-2.0 dBFS` so Godot `AudioStreamPlayer3D` performs accurate 3D panning and inverse-distance attenuation.
  - 2D UI feedback under `res://assets/audio/ui/` compiled strictly as **Stereo (`44100,16,2`)** normalized to `-2.0 dBFS`.
  - All `.wav.import` sidecars enforce `edit/loop_mode=0`. Because `.wav` is not a texture or shader format, `helpers/e2e/checks/check_r3_godot.py` (`TEXTURE_FILE_EXTENSIONS` in `helpers/e2e/config.py`, `lines 149–159`) passes **100% unmodified**.
- **`IAudioService` & `AudioService` (`src/Runtime/Core/Services/`):**
  - Contract `IAudioService` (`Contracts/IAudioService.cs`): `PlaySpatialSfx(ImmersionSfxId cueId, float worldX, float worldY, float worldZ, float volumeDbOffset = 0.0f, float pitchScale = 1.0f)`, `PlayUiSfx(ImmersionSfxId cueId, float volumeDbOffset = 0.0f)`, `SetBusVolumeDb(string busName, float volumeDb)`, and `int RecentPlayedCueCount { get; }` (for deterministic headless unit-test telemetry).
  - Guarded with `#if GODOT` and `GodotEngineHelper.IsEngineInitialized()` so headless `MSTest` tests exercise cue routing, cooldown deduplication, and `IFeatureService.IsSfxEnabled` gating without launching Godot.

### 4. Cross-Feature Composition With Sibling In-Review Specifications
- **`First-Person Sprinting` (`2026-12-08_FirstPersonSprinting.md`):** Sprinting (`Shift + W`, `6.5 m/s`, `"Run"`) automatically cancels active `Q`/`E` lean, supports `Alt` over-the-shoulder free-look while running straight forward, scales stride bob to `±0.024 m` and footstep gain by `+2.5 dB` locked to `"Run"`'s `0.67 s` cycle, and chains seamlessly into `ChestMantle` onto `BlockChestPlatform`.
- **`First-Person Held Weapons` (`2026-12-05_FirstPersonStagedWeapons.md`):** Upper-torso `Lean` tilts `Chest` and `WeaponRigPivot` coherently around cover corners (`Q`/`E` tactical cant); `ChestMantle` asserts `MantleHandOverrideWeight = 1.0f` to tuck any held weapon cleanly during the `0.68 s` climb; and raising a weapon above `Unarmed` keeps `UiCrosshair` active (`1.0f` alpha) in `ContextualAutoFade` mode until `AimDownSights` (`>= 0.85`) takes over.
- **`Natural Mesh Animations & Hand Augmentation` (`2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md`):** Shares the `SkeletonModifier3D` post-`AnimationPlayer` chain (`Spine`/`Chest` lean + `Neck` freelook compose additively with coupled spine pitch) and suppresses passive `TwoBoneIK3D` wall-touch while `IsMantling == true`.
- **`Data-Driven Character Resource & Multi-Model Selection` (`2026-12-09_CharacterResourceDefinition.md`, `2026-12-09_CharacterSelectionWithPreview.md`):** Reads `StandingCapsuleHeightMeters`, `CrouchCapsuleHeightMeters`, and `EyeHeightMeters` dynamically from the active `CharacterRigProfile` / `CharacterSpec` when validating `Mantle` landing volume and scaling `Lean` eye-arc radius across `1.60 m .. 1.95 m` rigs.

## 🧪 Testing Plan
- **Headless Pure C# & Service Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - Add `ImmersionKinematicsTests.cs` under `src/Runtime.Tests/` verifying:
    - **Lean Kinematics & Wall Clamping:** Symmetric `±14.0°` torso / `±6.5°` camera roll / `±0.22 m` standing (`±0.16 m` crouched) lateral offsets, mutual `Q+E` cancellation, sprint cancellation, `0.80x` walk-speed factor, wall-obstruction clamping (`safeFraction = 0.35f` -> `Camera3D` stays `>= 0.06 m` inside hit surface), and `NaN`/`±Infinity` sanitization.
    - **Free-Look Decoupling:** `BodyYawRadians` invariance while `isFreelookActive == true`, `±65.0°` `HeadYawOffsetRadians` clamping, `±π` wraparound safety, and monotonic `12.0 1/s` spring return to `0.0f` on release.
    - **Mantle Classification & Trajectory:** Exact tier resolution for `0.20 m` (`None`), `0.50 m` (`LowStepUp` matching `BlockLowStep`), `1.40 m` (`ChestMantle` matching `BlockChestPlatform`), `1.45 m` (`ChestMantle` matching `BlockWaistCube`), and `1.60 m` (`None` rejecting `BlockRearAnchor` / `BlockCrouchLintel`); auto-crouch fallback when ledge headroom is `1.35 m`; rejection when crouched headroom is obstructed; and vertical-lead Hermite monotonicity ($y(0.62) \ge y_{\text{ledge}}$ before horizontal center crosses ledge face).
    - **Momentum Inertia, Camera Kinesthetics & Comfort Zeroing:** Finite acceleration/braking convergence (`28.0 / 32.0 m/s²`), exact zero additive camera offsets across all motion states when `ImmersionMotionScale == 0.0f`, bounded landing knee-dip (`<= 0.085 m`) scaled by downward impact velocity, and wrap-safe footstep phase-crossing triggers at `0.05f` and `0.55f`.
  - Extend `src/Runtime.Tests/CrosshairLayoutTests.cs` and `src/Runtime.Tests/CoreServicesTests.cs` to verify `HudImmersionMode` opacity transitions (`AlwaysVisible`, `ContextualAutoFade`, `MinimalHidden`), new `IFeatureService` immersion flags, and headless `IAudioService` cue dispatch and deduplication.
- **Blender 5.3 & Procedural `rFXGen` Asset Audits:**
  - Verify `MdlFemaleBase.glb` and `MdlMaleBase.glb` pass `helpers/e2e/checks/check_r2_blender.py` (`51/51` bone parity, `0` unweighted vertices, `0` textures, `min_z >= -0.005 m`, and `"Mantle"` camera near-plane collar clearance `cam_dist >= 0.065 m`).
  - Verify all compiled `.wav` files via `.agents/skills/rfxgen-sound-effects/scripts/build_rfx_sfx.py inspect` (`104`-byte `.rfx` source parity, `44100 Hz`, `16-bit`, `1-ch` Mono for `sfx/*.wav`, `2-ch` Stereo for `ui/*.wav`, peak within `[-3.0, -1.0] dBFS`).
- **Godot Build, Static Structure Audit & 4-Tier E2E Runtime Verification (`helpers/build.bat` & `helpers/e2e/run_e2e.py`):**
  - Confirm `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` succeed with `0` warnings and `0` errors, and `helpers/build.bat` exports `bin/CI_Build/BodyFPS.exe` cleanly.
  - Confirm `helpers/e2e/checks/check_r1_concept.py` and `helpers/e2e/checks/check_r3_godot.py` pass with `0` broken references, `0` unauthorized texture files, and `0` forbidden texture/shader references.
  - Extend `helpers/e2e/godot/e2e_probe.gd` across Tiers 1–4 to verify:
    1. `Q`/`E` lean shifts `Camera3D` global position laterally in open space, clamps cleanly without wall clipping when pressed flush against `WallWest` / `BlockTallPillarLeft`, and tilts `Spine`/`Chest` bones.
    2. Holding `Alt` + mouse yaw rotates `CameraPivot` yaw up to `±65°` while `EntPlayer` walks straight along `-Z` (`|ΔX| < 0.02 m` over `1.0 s`), returning smoothly to `0°` on release.
    3. Pressing `Space` against `BlockLowStep` (`0.50 m`) and `BlockChestPlatform` (`1.40 m`) climbs cleanly onto each top surface (`EntPlayer.GlobalPosition.Y` settles at `0.50 m` and `1.40 m` respectively with zero floor/block penetration), whereas `WallNorth` (`4.00 m`) and `BlockRearAnchor` (`1.60 m`) reject mantling.
    4. Dropping off `BlockChestPlatform` (`1.40 m -> 0.00 m`) produces a bounded damped `CameraKinestheticOffset.Position.Y` landing dip that recovers to `0.000 m` at rest (`0.000 m` throughout when `ImmersionMotionScale = 0.0f`), and dispatches `SfxLandHeavy` + walking `SfxFootstepStone*` cues with `0` Godot runtime errors.

## ❓ Open Design Questions for Review
1. **Lean Input Ergonomics (`Hold` vs. `Toggle` Default):** Should `game_lean_left` (`Q`) and `game_lean_right` (`E`) default to **Hold-to-Lean** (matching `ToggleCrouch = false` and `ToggleSprint = false`, with `[Export] public bool ToggleLean { get; set; } = false;`), or support quick-tap toggle / hold auto-release? *(Proposed default: Hold-to-Lean with `[Export] bool ToggleLean = false`.)*
2. **Contextual Mantle Trigger (`Space` Reuse vs. Dedicated Key):** Should `LowStepUp` (`0.25–0.65 m`) and `ChestMantle` (`0.65–1.50 m`) trigger contextually on a fresh `game_jump` (`Space`) press when facing a valid climbable ledge within `<= 0.72 m` (keeping controls intuitive and one-button), or require a separate dedicated keybinding? *(Proposed default: Contextual `game_jump` (`Space`) press on valid ledges `<= 0.72 m`, falling back immediately to standard vertical jump everywhere else.)*
3. **Startup `HudImmersionMode` Default (`AlwaysVisible` vs. `ContextualAutoFade`):** Should `UiCrosshair` start in `HudImmersionMode.AlwaysVisible` (preserving `100%` startup reticle opacity for existing `e2e_probe.gd` center-pixel checks while allowing `Tab` switching to `ContextualAutoFade` / `MinimalHidden`), or default directly to `ContextualAutoFade`? *(Proposed default: `AlwaysVisible` at startup for seamless E2E backward compatibility, toggleable via `Tab` and configurable via `[Export] HudImmersionMode DefaultHudMode`.)*
4. **Ambient Room Tone (`AmbShowcaseRoom.wav`):** Alongside event-driven foley (`Footsteps`, `Jump`, `Landing`, `Stance`, `Mantle`), should `Lvl01Showcase` remain acoustically silent at rest so individual footfalls and body movements stand out crisply, or include a very quiet (`-32 dBFS`) procedural room-air tone toggleable under `IFeatureService`? *(Proposed default: Pure event-driven spatial foley only—zero continuous background loop—keeping idle silence clean and deterministic.)*

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Coordinate Spaces & Pure C# Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Dual Female & Male Blender 5.3 Rig Pipeline](../../30%20Asset%20Pipeline.md)
- [42 Game Services — Split `ServiceLocator` & `GameBootstrapper` DI](../../42%20Game%20Services.md)
- [43 Game Objects — `EntPlayer` Camera, Capsule & `Lvl01Showcase` Blocks](../../43%20Game%20Objects.md)
- [50 Art Style — Zero-Texture Matte Architectural Clay Swatches](../../50%20Art%20Style.md)
- [57 Key Bindings — Centralized `InputActions` Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — Scene Hierarchy & Near-Plane Clearance Math](../../71%20Game%20Scene%20Setup.md)
- [90 Development Flows — Local Build, Headless Import & 4-Tier E2E](../../90%20Development%20Flows.md)
- [91 Feature Toggles — `FeatureConfig` & `IFeatureService`](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Mandatory `Ent` / `Mdl` / `Sfx` / `Ui` Role Prefixes](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Baseline Specification: Full-Body First-Person Showcase](../implemented/2026-12-04_FullBodyFpsShowcase.md)
- [Implemented HUD Specification: Center-Screen Crosshair](../implemented/2026-12-04_CenterScreenCrosshair.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](../implemented/2026-12-05_JumpingAndCrouching.md)
- [Implemented UI Specification: Modal Escape Pause Menu](../implemented/2026-12-06_EscapePauseMenu.md)
- [Implemented Character Variant Specification: Runtime Character Model Selection](../implemented/2026-12-07_CharacterModelSelection.md)
- [Proposed Equipment Specification: First-Person Held Weapons & Staged Readiness Hold](./2026-12-05_FirstPersonStagedWeapons.md)
- [Proposed Animation Specification: Natural Mesh Animations and Hand Augmentation](./2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md)
- [Proposed HUD Specification: Corner Character Portrait HUD](./2026-12-08_CornerCharacterPortraitHud.md)
- [Implemented Locomotion Specification: First-Person Sprinting](../implemented/2026-12-08_FirstPersonSprinting.md)
- [Proposed UI Specification: Pause Menu Frosted Background Blur & Darkening](./2026-12-08_PauseMenuBackgroundBlurAndDarken.md)
- [Proposed Data Specification: Data-Driven Character Resource Class](./2026-12-09_CharacterResourceDefinition.md)
- [Implemented UI Specification: Multi-Model Character Selection & Live 3D Preview](../implemented/2026-12-09_CharacterSelectionWithPreview.md)
- [Runtime & Core Services Architectural Code Review](../implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md)
