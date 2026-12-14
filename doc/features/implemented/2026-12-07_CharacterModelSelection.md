# Runtime Character Model Selection (Female & Male Rigs)

* **Status:** Implemented
* **Created:** 2026-12-07
* **Updated:** 2026-12-11
* **Requirements:** CHR-1 through CHR-6 (Player Character Variant Selection across `MdlFemaleBase.glb` and `MdlMaleBase.glb` via `ScrPauseMenu`, `ICharacterSelectionService` `user://settings.cfg` Persistence, Same-Frame Eye/Capsule Geometry Snap & Headless Tests)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Evolution:** UI surface and catalog layer upgraded in [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) (data-driven N-model `CharacterCatalog` with 9 locomotion clips, pre-mutation clearance validation resolving `[CRIT-02]`, and two-column `ScrCharacterSelect` live `OwnWorld3D` 360° 3D turntable) and [`2026-12-10_GitHubShowcaseReadiness.md`](./2026-12-10_GitHubShowcaseReadiness.md) (centralized `ISettingsService` persistence).

## 📖 Overview
Enable players and technical evaluators to switch at runtime between the `1.70 m` (`4864`-quad) low-poly **Female** humanoid rig (`src/Runtime/assets/models/MdlFemaleBase.glb`) and the `1.85 m` (`4552`-quad) low-poly **Male** humanoid rig (`src/Runtime/assets/models/MdlMaleBase.glb`) exclusively through an interactive selector inside the Escape modal Pause Menu (`src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`).

Because `v0.1.0` builds both character assets deterministically through `helpers/blender/build_character_models.py` with an identical **51-bone deform `Armature`**, identical `HeadMesh` / `BodyMesh` collar separation, untextured matte clay materials (`MatFemaleClay` / `MatMaleClay`), and an identical 7-clip animation library (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `Jump`), selecting a character in `ScrPauseMenu` preserves world position, velocity, look angles, active animation clip, normalized gait phase, and real-time `ShadowsOnly` head shadows while snapping first-person eye height (`1.57 m` <-> `1.72 m`) and capsule clearance (`1.70 m` <-> `1.85 m`) instantaneously on the same frame and persisting the choice in `user://settings.cfg`.

## 🎯 Goals & Use Cases
- **Goal 1 (Pause-Menu Character Switching Between Female & Male Rigs):** Allow clean, zero-clutter switching between `CharacterModelVariant.Female` (`MdlFemaleBase.glb`) and `CharacterModelVariant.Male` (`MdlMaleBase.glb`) strictly inside `ScrPauseMenu` (`Escape`) without reloading `Lvl01Showcase.tscn`, adding gameplay keybindings, or resetting player position, look orientation, or velocity.
- **Goal 2 (Same-Frame Anatomical Eye-Level & Collider Snap):** Snap `CameraPivot` eye height (`1.57 m` Female vs. `1.72 m` Male) and bottom-anchored `CapsuleShape3D` height (`1.70 m` Female vs. `1.85 m` Male) on the exact frame of the rig swap—guarded by an upward headroom check (`>= 1.87 m`) and preserving `HeadMesh` `ShadowCastingSetting.ShadowsOnly` with zero `0.04 m` near-plane or collar clipping across `[-85°, +85°]` pitch.
- **Goal 3 (Session Persistence via `ICharacterSelectionService` & Zero-Texture UI):** Style the Pause Menu selector strictly through `src/Runtime/UI/Themes/Default.tres` (zero textures, zero inline `theme_override_*`) and persist the selected variant across interactive sessions in `user://settings.cfg` (`[character] variant="Female"|"Male"`), falling back deterministically to `CharacterModelVariant.Female` when unset or under headless/E2E runs.
- **Goal 4 (Seamless Animation Continuity & Downstream Compatibility):** Preserve active directional locomotion playback (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`) and normalized animation playback position across model swaps so future locomotion (`Jumping & Crouching`) and upper-body equipment (`First-Person Held Weapons`) layers remain variant-agnostic across the shared 51-bone skeleton.
- **Use Case A (Selecting Character Variant in the Escape Pause Menu):** Pressing `Escape` (`ui_pause_menu_toggle`) opens `ScrPauseMenu`; clicking or pressing `Enter` on `"Character: Female"` toggles the option to `"Character: Male"` (and vice versa), swapping `EntPlayer`'s active rig and snapping `CameraPivot.Position.Y` on the same frame so resuming gameplay places the player immediately in the chosen body and eye height.
- **Use Case B (Scale & Downward Body Comparison in `Lvl01Showcase`):** Standing before `BlockWaistCube` (`top Y = 1.45 m`) or `BlockRearAnchor` (`top Y = 1.60 m`) or pitching down (`-65°`), the evaluator opens `ScrPauseMenu` (`Escape`), switches between the `1.70 m` Female body (`MatFemaleClay`, `1.57 m` eye line just below the `1.60 m` rear anchor) and the `1.85 m` Male body (`MatMaleClay`, `1.72 m` eye line overlooking the `1.60 m` rear anchor), and resumes to inspect full-body limb proportions and directional ground shadows.
- **Use Case C (Session Persistence Across Interactive Launches):** Selecting `CharacterModelVariant.Male` writes `[character] variant="Male"` to `user://settings.cfg`; on the next interactive application launch, `CharacterSelectionService` restores `Male` automatically, while fresh profiles and `--headless` / E2E probe runs start deterministically on `CharacterModelVariant.Female`.

## 👥 Target Audience / User Roles
- **Showcase Players & Evaluators:** Comparing full-body first-person presence, downward torso/hand/foot framing, real-time ground shadows, and room obstacle scale across distinct `1.70 m` female and `1.85 m` male proportions via the Escape Pause Menu.
- **Gameplay, UI & Animation Engineers:** Consuming a unified DI character-selection contract (`ICharacterSelectionService`) and shared 51-bone rig convention across menus, locomotion modifiers, and held-equipment systems.

## ⚙️ Functional Requirements
- [x] **Requirement 1 (CHR-1 — Shared 51-Bone Asset & Material Contract Verification):** Consume the Tier-2 runtime models `src/Runtime/assets/models/MdlFemaleBase.glb` (`1.70 m`, `4864` base quads, `MatFemaleClay`) and `src/Runtime/assets/models/MdlMaleBase.glb` (`1.85 m`, `4552` base quads, `MatMaleClay`) generated from `res/models/source/BaseMesh_Female_4864_Rigged.blend` and `res/models/source/BaseMesh_Male_4552_Rigged.blend` via `helpers/blender/build_character_models.py`, verifying that both rigs expose identical 51 deform bone names/parents, `BodyMesh` + `HeadMesh` separation, zero textures, and all 7 basic animations (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `Jump`).
- [x] **Requirement 2 (CHR-2 — Pure C# Character Profile & Transition Math in `Scripts.Core`):** Extend `src/Runtime/Scripts/Core/FirstPersonKinematics.cs` and `src/Runtime/Scripts/Core/PauseMenuState.cs` (zero `using Godot;` dependency) with:
  - Readonly struct `CharacterRigProfile` encapsulating `Variant`, `DisplayName` (`"Female"` / `"Male"`), `ModelResourcePath`, `NodeName` (`"MdlFemaleBase"` / `"MdlMaleBase"`), `CrownHeightMeters` (`1.70f` / `1.85f`), `EyeHeightMeters` (`1.57f` / `1.72f`), `StandingCapsuleHeightMeters` (`1.70f` / `1.85f`), and `CapsuleCenterYMeters` (`0.85f` / `0.925f`).
  - `CycleCharacterVariant(CharacterModelVariant current)` toggling deterministically between `Female` and `Male`, `TryParseCharacterVariant(string? rawValue, out CharacterModelVariant variant)` parsing `"Female"` / `"Male"` case-insensitively with safe `Female` fallback, and `FormatCharacterOptionLabel(CharacterModelVariant variant)` returning `"Character: Female"` or `"Character: Male"`.
  - Normalized animation phase transfer helper `ComputeTransferredAnimationTime(float previousPosition, float previousLength, float nextLength)` sanitizing non-finite/zero lengths so mid-stride swaps preserve gait phase without out-of-range seeks.
- [x] **Requirement 3 (CHR-3 — `ICharacterSelectionService` DI Contract, `user://settings.cfg` Persistence & `IFeatureService` Gate):**
  - Add `ICharacterSelectionService.cs` under `src/Runtime/Core/Services/Contracts/` and `CharacterSelectionService.cs` under `src/Runtime/Core/Services/Implementations/` (`#if GODOT`-guarded and linked into `src/Runtime.Tests/Runtime.Tests.csproj`), registered as a singleton in `src/Runtime/Core/Services/GameBootstrapper.cs`.
  - Expose `CharacterModelVariant CurrentVariant { get; }`, `CharacterRigProfile CurrentProfile { get; }`, `bool SetVariant(CharacterModelVariant variant, bool persist = true)`, `CharacterModelVariant CycleVariant(bool persist = true)`, and `event Action<CharacterModelVariant>? VariantChanged` (fired idempotently only when the active variant changes).
  - Persist `[character] variant="Female"|"Male"` in `user://settings.cfg` during interactive Godot runs (`GodotEngineHelper.IsEngineInitialized()` and `DisplayServer.GetName() != "headless"` / non-probe runs), falling back deterministically to `CharacterModelVariant.Female` whenever unset, invalid, or running under headless unit/E2E tests.
  - Add `[Export] public bool EnableCharacterSelection { get; set; } = true;` in `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` and `src/Runtime/FeatureConfig.tres`, exposing `IsCharacterSelectionEnabled` on `src/Runtime/Core/Services/Contracts/IFeatureService.cs` and `src/Runtime/Core/Services/Implementations/FeatureService.cs`. When `false`, hide `CharacterButton` in `ScrPauseMenu` and enforce `CharacterModelVariant.Female`.
- [x] **Requirement 4 (CHR-4 — Pause-Menu-Only Character Selector in `ScrPauseMenu`):** Extend `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`, `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`, and `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` (adding **zero** new gameplay keybindings to `InputActions` or `project.godot`):
  - Insert `CharacterButton` (`Button`, `custom_minimum_size = Vector2(240, 44)`, text `"Character: Female"` / `"Character: Male"`) between `ResumeButton` and `QuitButton` inside `CenterContainer/ModalPanel/ContentLayout`, styled strictly via `src/Runtime/UI/Themes/Default.tres` (zero inline `theme_override_*` properties, zero textures).
  - Maintain closed cyclic vertical keyboard focus navigation (`ResumeButton` <-> `CharacterButton` <-> `QuitButton`, collapsing cleanly back to `ResumeButton` <-> `QuitButton` when `CharacterButton` is hidden via `IFeatureService`) and keep initial focus on `ResumeButton` whenever `OpenMenu()` runs.
  - Clicking or pressing `ui_accept` on `CharacterButton` invokes `ICharacterSelectionService.CycleVariant()`, updates the button label to reflect the active applied variant (reverting the label if `EntPlayerController` rejects a `Female -> Male` expansion due to insufficient overhead headroom), and keeps the modal paused until `"Resume"` or `Escape` is activated.
- [x] **Requirement 5 (CHR-5 — Same-Frame Rig Swap, Eye/Capsule Snap, Animation Phase Preservation & Overhead Clearance Guard in `EntPlayerController`):** Enhance `EntPlayerController.ApplyCharacterVariant(CharacterModelVariant)` in `src/Runtime/Entities/Player/EntPlayerController.cs`:
  - Resolve `ICharacterSelectionService` in `_Ready()`, apply `CurrentVariant` during startup initialization, subscribe to `VariantChanged` (with `ProcessMode` allowing safe rig swap execution while `SceneTree.Paused == true`), and unsubscribe cleanly in `_ExitTree()`.
  - Before replacing the active `Mdl*` node, verify upward headroom (`TestMove` upward sweep of `+0.17 m`, requiring `>= 1.87 m` total vertical clearance) when expanding from `Female` (`1.70 m`) to `Male` (`1.85 m`); if obstructed, reject the swap cleanly via `ILogService.Info` without wedging the collider into ceiling geometry.
  - Snapshot `_animationPlayer.CurrentAnimation`, normalized phase (`CurrentAnimationPosition / CurrentAnimationLength`), and playing state; instantiate the target `PackedScene` (`FemaleModelScene` / `MaleModelScene`), apply `ConfigureMeshShadows` (`HeadMesh` -> `ShadowsOnly`, `BodyMesh` -> `On`), configure linear loop modes, and seek the matching animation clip to the transferred phase.
  - **Snap on the exact same frame:** Immediately set `CameraPivot.Position.Y` (`1.57 m` Female / `1.72 m` Male), `CapsuleShape3D.Height` (`1.70 m` Female / `1.85 m` Male), and `CollisionShape3D.Position.Y` (`0.850 m` Female / `0.925 m` Male) in the same synchronous `ApplyCharacterVariant` call—with zero multi-frame camera interpolation—so there is never a transient 1-frame collar/neck clip.
- [x] **Requirement 6 (CHR-6 — Out-of-Scope Boundaries & Repository Standards Compliance):**
  - **Explicitly Out of Scope:** In-game gameplay hotkeys for character switching (selection is restricted exclusively to `ScrPauseMenu`), custom body morph sliders, modular clothing/armor attachments, skin/albedo textures (prohibited by `ADR-0001` & `ADR-0002`), third-person camera modes, or additional levels beyond `Lvl01Showcase.tscn`.
  - **Standards Enforcement:** Preserve the 5 canonical `InputMap` actions, untouched `./img/` SHA-256 baseline, untouched `doc/**/_*_Template.md`, and 100% adherence to C# coding standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` wrappers, XML docs, and `//Do nothing` empty branches).

## 🎨 UI/UX Design & Interactions

### 1. Character Variant Spatial & Visual Comparison Matrix

| Attribute | Female Variant (Default) | Male Variant (Selectable) | Runtime Invariant |
|---|---|---|---|
| **Enum Value** | `CharacterModelVariant.Female` (`0`) | `CharacterModelVariant.Male` (`1`) | Pure C# enum in `Scripts.Core` |
| **Tier-1 Master `.blend`** | `res/models/FemaleBaseMesh.blend` | `res/models/MaleBaseMesh.blend` | Built via `helpers/blender/build_character_models.py` |
| **Tier-2 Runtime `.glb`** | `src/Runtime/assets/models/MdlFemaleBase.glb` | `src/Runtime/assets/models/MdlMaleBase.glb` | Pre-bound on `EntPlayer.tscn` |
| **Base Polygon Budget** | `4864` base quads (`9768` total tris w/ collar caps) | `4552` base quads (`9144` total tris w/ collar caps) | Within `[500, 15000]` low-poly showcase budget |
| **Untextured Material** | `MatFemaleClay` (`RGB (0.72, 0.70, 0.69)`, `Roughness 0.85`) | `MatMaleClay` (`RGB (0.68, 0.70, 0.72)`, `Roughness 0.85`) | `0` textures / `0` `TEX_*` nodes (`ADR-0001`) |
| **Standing Crown Height** | `1.700 m` (soles flush at `Y = 0.000 m`) | `1.850 m` (soles flush at `Y = 0.000 m`) | Within `[1.50 m, 1.85 m]` human metric range |
| **`CameraPivot` `(X, Y, Z)`** | `(0.00, 1.57, -0.10)` (`Near = 0.04 m`) | `(0.00, 1.72, -0.10)` (`Near = 0.04 m`) | Same-frame snap within `[1.45 m, 1.75 m]` |
| **`CapsuleShape3D` `(R, H)`** | `(0.30 m, 1.70 m)` (`CenterY = 0.850 m`) | `(0.30 m, 1.85 m)` (`CenterY = 0.925 m`) | Same-frame snap; `0.16 m` wall near-plane margin |
| **Skeleton & Animation Set** | 51 deform bones, 7 NLA clips (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `Jump`) | Identical 51 deform bones & identical 7 NLA clips | 1:1 bone/track parity for seamless phase handoff |

### 2. Modal Pause Menu (`ScrPauseMenu`) Layout & Focus Topology

```text
┌──────────────────────────────────────────┐
│                  PAUSED                  │  <- TitleLabel (PauseTitleLabel)
│  ──────────────────────────────────────  │  <- HeaderSeparator (HSeparator)
│  ┌────────────────────────────────────┐  │
│  │               Resume               │  │  <- ResumeButton (Initial Focus)
│  └────────────────────────────────────┘  │       ▲  ▼
│  ┌────────────────────────────────────┐  │
│  │         Character: Female          │  │  <- CharacterButton (Cycles Female <-> Male)
│  └────────────────────────────────────┘  │       ▲  ▼
│  ┌────────────────────────────────────┐  │
│  │                Quit                │  │  <- QuitButton (Wraps to ResumeButton)
│  └────────────────────────────────────┘  │
└──────────────────────────────────────────┘
```

### 3. Pause-Menu Character Selection & Same-Frame Rig Swap Sequence

```mermaid
sequenceDiagram
    participant User as Player (Keyboard / Mouse)
    participant Menu as ScrPauseMenuController
    participant Svc as ICharacterSelectionService
    participant Player as EntPlayerController
    participant Rig as MdlFemaleBase / MdlMaleBase

    User->>Menu: Press Escape -> Open ScrPauseMenu
    User->>Menu: Click / Press Enter on "Character: Female"
    Menu->>Svc: CycleVariant(persist: true)
    Svc->>Svc: Update CurrentVariant -> Male & save user://settings.cfg
    Svc-->>Player: VariantChanged(Male)
    Player->>Player: Verify overhead clearance >= 1.87 m & snapshot anim clip + phase
    Player->>Rig: QueueFree MdlFemaleBase -> Instantiate MdlMaleBase
    Player->>Rig: ConfigureMeshShadows(HeadMesh=ShadowsOnly) & restore anim phase
    Player->>Player: Same-frame snap CapsuleShape3D (H=1.85m) & CameraPivot.Y (1.72m)
    Svc-->>Menu: VariantChanged(Male) -> Button Text = "Character: Male"
    User->>Menu: Click Resume / Press Escape -> Return to Captured FPV
```

## 💻 Technical Details
- **Pure C# Domain Types (`src/Runtime/Scripts/Core/`):**
  - `src/Runtime/Scripts/Core/FirstPersonKinematics.cs`: Extend `CharacterModelVariant` helpers with `CharacterRigProfile`, `GetCharacterRigProfile(CharacterModelVariant)`, `CycleCharacterVariant(CharacterModelVariant)`, `TryParseCharacterVariant(string?, out CharacterModelVariant)`, and `ComputeTransferredAnimationTime(float, float, float)`.
  - `src/Runtime/Scripts/Core/PauseMenuState.cs`: Add `CharacterOptionPrefix = "Character: "`, `SelectedCharacterVariant` state tracking, and `FormatCharacterOptionLabel(CharacterModelVariant)`.
- **DI Service & Feature Toggle Wiring (`src/Runtime/Core/`):**
  - `src/Runtime/Core/Services/Contracts/` (`ICharacterSelectionService.cs`, `IFeatureService.cs`) and `src/Runtime/Core/Services/Implementations/` (`CharacterSelectionService.cs`, `FeatureConfig.cs`, `FeatureService.cs`), registered in `src/Runtime/Core/Services/GameBootstrapper.cs` and linked into `src/Runtime.Tests/Runtime.Tests.csproj`.
  - Persistence uses Godot `ConfigFile` at `user://settings.cfg` (`section = "character"`, `key = "variant"`, values `"Female"` / `"Male"`) behind `#if GODOT` + `GodotEngineHelper.IsEngineInitialized()`.
  - `src/Runtime/Core/InputActions.cs` and `src/Runtime/project.godot` remain unchanged (no in-game switch hotkey).
- **Player Entity & Pause Menu Controllers (`src/Runtime/Entities/Player/` & `src/Runtime/UI/Menus/PauseMenu/`):**
  - `src/Runtime/Entities/Player/EntPlayerController.cs`: Resolve `ICharacterSelectionService` and `IFeatureService` from `ServiceLocator.Provider` (falling back safely to exported `ActiveCharacterVariant = Female` in standalone scenes), perform synchronous same-frame `CameraPivot.Position.Y` and `CapsuleShape3D` height updates, transfer normalized animation playback position, and enforce upward `TestMove` headroom validation inside `ApplyCharacterVariant(...)`.
  - `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`, `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`, and `src/Runtime/Core/MainWindow/SysMainGameWindow.cs`: Bind `CharacterButton` to `ICharacterSelectionService` with `ProcessMode = Always` so model switching executes cleanly while `Lvl01Showcase` is paused (`SceneTree.Paused = true`).

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - Extend `src/Runtime.Tests/FirstPersonKinematicsTests.cs` to verify:
    - `GetCharacterRigProfile` dimensions/paths for `Female` (`1.70 m` crown, `1.57 m` eye, `1.70 m` capsule) and `Male` (`1.85 m` crown, `1.72 m` eye, `1.85 m` capsule).
    - `CycleCharacterVariant`, `TryParseCharacterVariant` (valid, mixed-case, whitespace, unknown/null fallback to `Female`), and `ComputeTransferredAnimationTime` (proportional phase mapping and `NaN`/`Infinity`/`<= 0` safety).
  - Extend `src/Runtime.Tests/PauseMenuTests.cs` and `src/Runtime.Tests/CoreServicesTests.cs` to verify:
    - `CharacterSelectionService` default `Female` state, `SetVariant` / `CycleVariant` idempotent `VariantChanged` firing, `Mock<ICharacterSelectionService>` contract verification, and `IFeatureService.IsCharacterSelectionEnabled` default (`true`).
    - `PauseMenuState.FormatCharacterOptionLabel` (`"Character: Female"` / `"Character: Male"`).
    - `ScrPauseMenu.tscn` on-disk presence of `ResumeButton`, `CharacterButton`, and `QuitButton` with valid cyclic focus neighbors and zero inline `theme_override_*` entries.
- **Blender 5.3 Dual-Model Parity Audit:**
  - Verify both `res/models/FemaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlFemaleBase.glb` and `res/models/MaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlMaleBase.glb` pass `helpers/e2e/blender/blender_inspect.py` and `helpers/e2e/blender/blender_deformation_test.py` (`--extreme` stretch `<= 2.50`, `0` unweighted vertices, `51/51` matching bone names and parents, `7/7` matching animation names, `0` textures).
- **Godot Build, Export & 4-Tier E2E Runtime Verification (`helpers/build.bat` & `helpers/e2e/run_e2e.py`):**
  - Confirm `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` complete with `0` warnings and `0` errors, and `helpers/build.bat` packages both `.glb` rigs into `bin/CI_Build/BodyFPS.exe`.
  - Extend `helpers/e2e/godot/e2e_probe.gd` to test opening `ScrPauseMenu`, activating `CharacterButton` (`Female -> Male -> Female`), and resuming gameplay, asserting same-frame eye-height snap (`1.570 m -> 1.720 m -> 1.570 m`), `HeadMesh` `ShadowsOnly` preservation, visible `BodyMesh` downward screenshots on both rigs, animation continuity, and zero wall/block collision penetration.

## ✅ Resolved Architectural Decisions (2026-12-07)
1. **Startup Persistence (`user://settings.cfg`):** **Approved.** Persist the selected character variant under `[character] variant` in `user://settings.cfg` across interactive launches, with deterministic `CharacterModelVariant.Female` fallback when unset or during headless/E2E probe execution.
2. **Pause-Menu-Only Selection Surface:** **Approved.** Character switching is performed exclusively via `CharacterButton` inside `ScrPauseMenu` (`Escape`); no in-game quick-switch hotkey is added to `InputActions` or `project.godot`.
3. **Same-Frame Camera & Collider Snap:** **Approved.** `CameraPivot.Position.Y` (`1.57 m` <-> `1.72 m`) and `CapsuleShape3D` height (`1.70 m` <-> `1.85 m`) snap synchronously on the exact same frame as the rig swap to prevent any transient collar/neck misalignment.

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Coordinate Spaces & Pure C# Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Dual Female & Male Blender 5.3 Rig Workflow](../../30%20Asset%20Pipeline.md)
- [42 Game Services & Dependency Injection](../../42%20Game%20Services.md)
- [43 Game Objects — `EntPlayer`, `ScrPauseMenu` & `Lvl01Showcase`](../../43%20Game%20Objects.md)
- [50 Art Style — Zero-Texture Matte Clay Swatches](../../50%20Art%20Style.md)
- [57 Key Bindings — Centralized `InputActions` Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — Composite Window & Near-Plane Clearance](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig` & `IFeatureService`](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Mandatory `Ent` / `Scr` / `Mdl` Role Prefixes](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Specification: Escape Modal Pause Menu (`Resume` & `Quit`)](./2026-12-06_EscapePauseMenu.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](./2026-12-05_JumpingAndCrouching.md)
- [Proposed Animation Specification: Natural Mesh Animations and Hand Augmentation](../FuturePotential/2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md)
