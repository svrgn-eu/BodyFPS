# Multi-Model Character Selection & Live 3D Full-Body Preview

* **Status:** Implemented
* **Created:** 2026-12-09
* **Updated:** 2026-12-11
* **Extends / Supersedes UI Surface of:** [Runtime Character Model Selection (`Female` & `Male` Rigs)](../implemented/2026-12-07_CharacterModelSelection.md)
* **Companion Release Specification:** [GitHub Public Showcase Readiness (`PUB-1..10`, `ISettingsService` & `v1.0.0` Freeze)](./2026-12-10_GitHubShowcaseReadiness.md)
* **Requirements:** CHR-SEL-1 through CHR-SEL-8 ($N$-Model Data-Driven `CharacterCatalog`, Decoupled `Preview` vs. `Committed` Selection State, Pre-Validated `ICharacterSelectionService` Contract Resolving `[CRIT-02]`, Two-Column `ScrCharacterSelect` Modal & Scrollable Roster, Live `OwnWorld3D` `SubViewportContainer` Full-Body 3D Turntable Stage, Generalized `EntPlayerController` Dynamic Rig Loading & Per-Instance `CapsuleShape3D` Resolving `[CRIT-01]` / `[MAJ-01]`, Centralized `Default.tres` Styling & Headless `MSTest` / 4-Tier E2E Verification)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)

## 📖 Overview
Replace the single blind-cycling Pause Menu toggle button (`CharacterButton` in `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`, currently toggling `"Character: Female"` <-> `"Character: Male"`) with a **dedicated multi-model Character Selection & Live 3D Full-Body Preview modal (`ScrCharacterSelect`)** engineered around the working assumption that **`BodyFPS` will host more than two selectable character models ($N \ge 3$)**.

Empirical inspection of the `v0.1.1` character selection baseline reveals five structural bottlenecks once $N > 2$ character rigs exist:
1. **Hardcoded Binary `Female`/`Male` Branching Across Four Layers:** `FirstPersonKinematics.GetCharacterRigProfile`, `CycleCharacterVariant`, and `TryParseCharacterVariant` (`src/Runtime/Scripts/Core/FirstPersonKinematics.cs`, `lines 1166–1264`), `PauseMenuState.SetSelectedCharacterVariant` and `FormatCharacterOptionLabel` (`src/Runtime/Scripts/Core/PauseMenuState.cs`, `lines 148–200`), and `CharacterSelectionService.SetVariant` (`src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs`, `lines 128–130`) coerce every non-`Male` value back to `CharacterModelVariant.Female`. Similarly, `EntPlayer.tscn` (`lines 17–18`) and `EntPlayerController.cs` (`lines 653–697`) bind only two hardcoded `FemaleModelScene` / `MaleModelScene` properties and check expansion headroom solely for `Male`.
2. **No Visual 3D Full-Body Preview Before Committing:** In first-person view, `EntPlayer`'s own `HeadMesh` is set to `ShadowCastingSetting.ShadowsOnly` and the frozen showcase room behind `ModalPanel` is dimmed (`0.72` alpha or frosted blur) along a horizontal sightline—preventing players from comparing full-body proportions, cranial silhouette, clay material swatches, or relative height across $N$ candidate rigs before resuming gameplay.
3. **Destructive Intermediate Swaps & Disk Churn During Multi-Model Browsing:** Cycling directly on `CharacterButton` destroys and instantiates live `EntPlayer` `.glb` rigs, resizes physics colliders, and rewrites `user://settings.cfg` on every intermediate click—and blocks cycling past a tall rig whenever the player happens to be paused beneath low overhead geometry.
4. **Unidirectional 2-Way Toggle Ergonomics:** A single cycle button cannot step backward (`Previous`), jump directly to model `#k` in a roster of `4–12+` characters, or display comparative anatomical metrics (`CrownHeightMeters`, `EyeHeightMeters`, clay swatch, and clearance eligibility).
5. **Re-Entrant Swap-Rejection Desynchronization (`[CRIT-02]`):** As identified in `doc/features/implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md` (`lines 86–150`), optimistic `CurrentVariant` mutation prior to headroom validation causes out-of-order `VariantChanged` events when an expansion swap is rejected.

The proposed architecture introduces a **table-driven $N$-model `CharacterCatalog`** in pure C# (`namespace Scripts.Core`), upgrades `ICharacterSelectionService` with **available-catalog enumeration and pre-mutation clearance validation**, generalizes `EntPlayerController` to load and cache arbitrary registered `Mdl*.glb` scenes dynamically, and adds a two-column **`ScrCharacterSelect` modal sub-screen** featuring a **scrollable $N$-item character roster** alongside a **live, interactive 360° 3D full-body turntable preview** rendered via Godot's native `SubViewportContainer` + `SubViewport` (`OwnWorld3D = true`, `TransparentBg = true`, `Msaa3D = Msaa4X`). Because `SubViewportContainer` composites live untextured 3D clay rigs directly without `.png` thumbnails, `ViewportTexture` resources, or 3D shaders, adding models `3..N` requires **zero static thumbnail maintenance** and maintains **100% compliance with `ADR-0001`, `ADR-0002`, and `helpers/e2e/checks/check_r3_godot.py`** at **`0.00 ms` active-gameplay GPU cost**.

## 🎯 Goals & Use Cases
- **Goal 1 (Data-Driven $N$-Model Catalog Without Binary Branching):** Replace all hardcoded two-branch `Female`/`Male` conditionals across `Scripts.Core`, `CharacterSelectionService`, `PauseMenuState`, and `EntPlayerController` with an ordered, immutable `CharacterCatalog` (`IReadOnlyList<CharacterRigProfile>`) supporting arbitrary $N \ge 2$ models (`Female`, `Male`, and future variants `3..N`) with bidirectional wrap-around stepping (`Previous` / `Next`), direct index/ID lookup, and backward-compatible `user://settings.cfg` string-ID persistence.
- **Goal 2 (Live 3D Full-Body `Idle` Preview With True Relative Metric Scale & 360° Turntable):** Render the currently highlighted candidate rig inside an isolated `OwnWorld3D` `SubViewport` (`HeadMesh` and `BodyMesh` both `Visible = true` and `ShadowCastingSetting.On`) playing its continuous `Idle` breathing animation on an untextured architectural pedestal framed against a fixed `[-0.05 m, 2.05 m]` vertical frustum so height differences (`1.60 m` vs. `1.70 m` vs. `1.85 m` vs. `1.95 m`), limb proportions, and matte clay swatches are directly comparable across a gentle `12.0°/s` idle auto-turntable and manual `360°` orbit controls.
- **Goal 3 (Decoupled Preview vs. Commit Lifecycle & Pre-Validated Clearance Feedback):** Separate non-destructive browsing (`PreviewProfile`) from active player mutation (`CommittedProfile`) so players can inspect all $N$ models—including tall rigs while paused under a low ceiling—without mutating `EntPlayer` or writing `user://settings.cfg` until `"Apply Character"` is confirmed, while displaying live overhead-clearance eligibility via `ICharacterSelectionService.CanSelectProfile(...)` (eliminating `[CRIT-02]`).
- **Goal 4 (Zero-Texture `Default.tres` Styling, `0.00 ms` Unpaused Cost & Pure C# Testability):** Style `ScrCharacterSelect` strictly via `src/Runtime/UI/Themes/Default.tres` variations (`0` `.png` thumbnails, `0` `ViewportTexture` references, `0` inline `theme_override_*`), tear down the preview model instance whenever `ScrCharacterSelect` closes (`0.00 ms` GPU/CPU overhead during gameplay), and verify all $N$-model catalog, framing, turntable, and modal-stack logic headlessly under `dotnet test`.
- **Use Case A (Browsing & Comparing $N > 2$ Characters Before Applying):** During exploration of `Lvl01Showcase`, the player presses `Escape` to open the compact `320 px` `ScrPauseMenu` and activates `"Character: Female..."`. The dedicated two-column `760x480 px` `ScrCharacterSelect` modal opens with `"Female"` marked `[ACTIVE]` in the left roster and rendered full-body in `Idle` motion at an initial `+22°` 3/4 angle on the right 3D stage. The player steps through `3+` models via `Up`/`Down`, `< Prev` / `Next >`, or mouse clicks—comparing heights (`1.60 m`, `1.70 m`, `1.85 m`, `1.95 m`), eye levels, and clay tones in real time—then clicks `"Apply Character"` to swap `EntPlayer` on the exact same frame and persist the choice.
- **Use Case B (Idle Turntable Orbit & Manual 360° Sculptural Inspection):** While previewing a candidate model in `ScrCharacterSelect`, the rig breathes in its grounded `Idle` loop while gently orbiting at `12.0°/s`. Dragging horizontally across the 3D preview stage (or clicking `◄ Rotate` / `Rotate ►`) pauses idle auto-rotation so the evaluator can inspect the featureless mannequin head, neck collar seam, 5-finger hands, and back silhouette at any exact angle across `360°` (with `Reset View` returning to `+22°`).
- **Use Case C (Non-Destructive Cancel & Low-Ceiling Clearance Guard):** Paused beneath a `1.75 m` overhang where a `1.85 m` or `1.95 m` rig cannot stand, the player opens `ScrCharacterSelect` and highlights a taller model. The 3D preview stage still renders the tall model normally for visual inspection, while the status badge displays `"Insufficient headroom (requires 1.87 m)"` and disables `"Apply"`. Pressing `Escape` or `"Back"` returns cleanly to `ScrPauseMenu` with `EntPlayer` untouched on the active `1.70 m` rig.
- **Use Case D (Zero-Friction Onboarding of Models `3..N`):** When a character artist exports a third or fourth shared-51-bone `.glb` rig from `res/models/` into `src/Runtime/assets/models/` via `helpers/blender/build_character_models.py` and registers its `CharacterRigProfile` in `CharacterCatalog`, the new character appears automatically in `ScrCharacterSelect`'s scrollable roster, live 3D preview turntable, `user://settings.cfg` persistence, and `EntPlayerController` dynamic loader with zero UI scene edits and zero thumbnail generation scripts.

## 👥 Target Audience / User Roles
- **Showcase Players & Evaluators:** Browsing, rotating, and comparing an expanding roster ($N > 2$) of full-body low-poly humanoid rigs with clear visual feedback on height, proportions, and clay tone prior to switching bodies.
- **Character Artists & Technical Animators:** Validating newly authored 51-bone `.glb` rigs (`HeadMesh` + `BodyMesh` seam integrity, metric scale, clay value contrast, and `Idle`/`Walk`/`CrouchIdle` clips) directly inside the in-engine 360° turntable stage.
- **Gameplay & UI Engineers:** Consuming a data-driven $N$-model catalog and pre-validated `ICharacterSelectionService` contract free of hardcoded binary enum assumptions and re-entrant event bugs.

## ⚙️ Functional Requirements
- [x] **Requirement 1 (CHR-SEL-1 — Data-Driven $N$-Model `CharacterCatalog` & Extended `CharacterRigProfile` in `Scripts.Core`):** Refactor character metadata in `src/Runtime/Scripts/Core/FirstPersonKinematics.cs` and introduce `CharacterSelectionState.cs` under `src/Runtime/Scripts/Core/` (`namespace Scripts.Core`, zero `using Godot;` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj`):
  - Extend `CharacterRigProfile` with stable string `ProfileId` (persisted key, e.g., `"Female"`, `"Male"`, plus future slugs `"Compact"`, `"Athletic"`, `"Heavy"`, etc.), `CharacterModelVariant Variant`, `DisplayName`, `SummaryDescription`, `ModelResourcePath` (`res://assets/models/Mdl*.glb`), `NodeName` (`Mdl*`), `CrownHeightMeters`, `EyeHeightMeters`, `StandingCapsuleHeightMeters`, `CapsuleCenterYMeters`, `CrouchCapsuleHeightMeters`, `CrouchEyeHeightMeters`, `CapsuleRadiusMeters` (`0.30f` default), and untextured clay swatch RGB `(ClayR, ClayG, ClayB)`.
  - Provide an ordered, immutable `CharacterCatalog` supporting $N \ge 2$ registered `CharacterRigProfile` entries (seeded out of the box with `Female` `1.70 m` at index `0` and `Male` `1.85 m` at index `1`, and architected for arbitrary `3..N` registrations as well as custom catalog injection in unit tests).
  - Replace binary `CycleCharacterVariant` and `TryParseCharacterVariant` logic with table-driven $N$-entry lookup and modulo wrap-around helpers: `StepCatalogIndex(int currentIndex, int delta, int count)` (supporting both `-1` Previous and `+1` Next across `count >= 1`), `TryResolveProfileById(string? rawId, IReadOnlyList<CharacterRigProfile> catalog, out CharacterRigProfile profile)` (case-insensitive, whitespace-trimmed, defaulting deterministically to index `0` `Female`), and `FilterAvailableProfiles(IReadOnlyList<CharacterRigProfile> catalog, Func<string, bool>? resourceExistsPredicate)` (guaranteeing at least the default fallback profile if no predicate is supplied).
  - Enforce the shared 3D asset contract across all $1..N$ catalog rigs: identical 51-bone humanoid deform `Armature`, watertight `HeadMesh` + `BodyMesh` neck-collar split, `0` textures (untextured matte `StandardMaterial3D` clay with `Roughness = 0.85`), and the canonical 9-clip animation set (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`).
- [x] **Requirement 2 (CHR-SEL-2 — Pure C# `CharacterSelectionState` & Two-Level `PauseMenuState` Modal Hierarchy):**
  - Extend `src/Runtime/Scripts/Core/PauseMenuState.cs` with `PauseModalView` (`Hidden = 0`, `PauseRoot = 1`, `CharacterSelect = 2`):
    - Pressing `Escape` (`ui_pause_menu_toggle`) from `Hidden` transitions to `PauseRoot`.
    - Opening character selection from `PauseRoot` transitions to `CharacterSelect`.
    - Pressing `Escape` while in `CharacterSelect` pops **one modal level** back to `PauseRoot` (canceling uncommitted preview selection without unpausing `Lvl01Showcase`!).
    - Format `ScrPauseMenu`'s entry button via `FormatCharacterMenuEntryLabel(CharacterRigProfile activeProfile, int activeIndex, int totalAvailable)` returning `"Character: <DisplayName>..."` (e.g., `"Character: Female..."`).
  - Implement pure C# `CharacterSelectionState` encapsulating:
    - `IReadOnlyList<CharacterRigProfile> Catalog`, `int CommittedIndex`, `int PreviewIndex`, `CharacterRigProfile CommittedProfile`, `CharacterRigProfile PreviewProfile`, `bool HasUncommittedChange`, `float PreviewYawRadians`, `bool IsManualOrbitPinned`, and constant preview clip `PreviewAnimationClipName = FirstPersonKinematics.IdleAnimationName` (`"Idle"`).
    - Deterministic methods `OpenWithCommitted(string committedProfileId)`, `SelectPreviewIndex(int index)`, `StepPreview(int direction)` (`±1` wrap-around across all $N$ entries), `StepAutoTurntable(float deltaSeconds, float autoRotateRadiansPerSecond)` (advancing yaw at `12.0°/s` default only while `!IsManualOrbitPinned`), `AddManualYawDelta(float deltaRadians)` (latching `IsManualOrbitPinned = true`, sanitizing `NaN`/`±Infinity` and wrapping cleanly to `[-π, π)`), `ResetPreviewYaw()` (`+22°` / `+0.3839724f` rad default 3/4 sculptural presentation and re-enabling idle turntable), and `ComputeFixedStageCameraFraming(...)`.
- [x] **Requirement 3 (CHR-SEL-3 — Upgraded `ICharacterSelectionService` Contract & Pre-Mutation Clearance Validator):** Extend `src/Runtime/Core/Services/Contracts/ICharacterSelectionService.cs` and `src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs`:
  - Expose `IReadOnlyList<CharacterRigProfile> AvailableProfiles { get; }`, `int CurrentIndex { get; }`, `CharacterRigProfile CurrentProfile { get; }`, and `event Action<CharacterRigProfile>? ProfileChanged` (while preserving `CurrentVariant`, `SetVariant`, `CycleVariant`, and `VariantChanged` for backward compatibility with existing consumers such as `UiCharacterPortrait`).
  - Add `CharacterTransitionValidation CanSelectProfile(string profileId)` (and overload `CanSelectVariant(CharacterModelVariant variant, out string? rejectionReason)`) backed by `RegisterTransitionValidator(Func<CharacterRigProfile, CharacterTransitionValidation> validator)` and `UnregisterTransitionValidator(...)`.
  - Resolve `[CRIT-02]` permanently: `SetProfile(string profileId, bool persist = true)` / `SetVariant(...)` evaluates registered validators **before** mutating `CurrentProfile` / `CurrentVariant`, writing `user://settings.cfg`, or invoking `VariantChanged` / `ProfileChanged`—guaranteeing zero re-entrant rollback events when overhead clearance is obstructed.
  - Add `CharacterRigProfile StepProfile(int direction, bool persist = true)` stepping `+1` or `-1` across all $N$ `AvailableProfiles` (skipping or reporting obstructed candidates deterministically) and persisting `[character] variant="<ProfileId>"` in `user://settings.cfg` across all $N$ catalog IDs during interactive sessions (falling back to index `0` `Female` when unset, unknown, disabled by `IFeatureService.IsCharacterSelectionEnabled`, or running headlessly).
- [x] **Requirement 4 (CHR-SEL-4 — Dedicated `ScrCharacterSelect` Modal Sub-Screen & Scrollable $N$-Model Roster):** Author colocated `ScrCharacterSelect.tscn` and `ScrCharacterSelectController.cs` inside `src/Runtime/UI/Menus/` (`res://UI/Menus/CharacterSelect/ScrCharacterSelect.tscn`, `namespace UI.Menus.CharacterSelect`), mounted under `UILayer` in `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`:
  - **Left Column ($N$-Model Roster & Stepper Header):**
    - Top pager row with `PrevButton` (`"<"`), `RosterCountLabel` (`"1 / N"`), and `NextButton` (`">"`), supporting rapid wrap-around stepping across arbitrarily large model counts.
    - `RosterScrollContainer` (`ScrollContainer`, `follow_focus = true`, horizontal scroll disabled, vertical scroll automatic) hosting `RosterListContainer` (`VBoxContainer`) populated dynamically at runtime from `ICharacterSelectionService.AvailableProfiles` (`1` button per profile, `custom_minimum_size = Vector2(240, 40)`).
    - Each roster row displays the profile's `DisplayName`, metric height badge (`"1.70 m"`), and `"[ACTIVE]"` suffix on `CommittedProfile`, visually distinguishing the **highlighted preview row** from the **currently active in-game rig**.
  - **Right Column (Live 3D `Idle` Preview Stage, Spec Readout & Confirm/Cancel Actions):**
    - Displays the live 3D `SubViewportContainer` turntable stage (`300x340 px`), rotation toolbar (`RotateLeftButton` `"◄ Rotate"`, `ResetViewButton` `"Reset View"`, `RotateRightButton` `"Rotate ►"`), selected character specification block (`CharacterNameLabel`, `CharacterMetricsLabel` showing standing crown height, first-person eye height, and clay tone, plus `ClearanceStatusLabel`), and bottom action bar (`BackButton` `"Back"` and `ApplyButton` `"Apply Character"`).
  - **Keyboard, Mouse & Modal Focus Ergonomics:**
    - Opening `ScrCharacterSelect` sets `PreviewProfile = CommittedProfile`, spawns its 3D preview rig, and grabs keyboard focus on the active roster button.
    - Navigating roster rows (hover/focus or click/stepper) updates `PreviewProfile`, swaps the 3D preview rig, and refreshes `ApplyButton.Disabled` (`disabled` only when `!CanSelectProfile(PreviewProfile).IsAllowed`).
    - Activating `ApplyButton` (or pressing `ui_accept` on an already-focused roster item twice / clicking `Apply Character`) commits `ICharacterSelectionService.SetProfile(PreviewProfile.ProfileId, persist: true)` and returns to `ScrPauseMenu` with focus restored to `ScrPauseMenu.CharacterButton`.
    - Activating `BackButton` or pressing `Escape` (`InputActions.UiPauseMenuToggle`) closes `ScrCharacterSelect` **without** mutating `ICharacterSelectionService` or `EntPlayer`, returning focus to `ScrPauseMenu.CharacterButton`.
- [x] **Requirement 5 (CHR-SEL-5 — Isolated `OwnWorld3D` Live 3D Full-Body Preview Stage & Fixed-Scale Camera Framing):** Configure the live 3D preview hierarchy inside `ScrCharacterSelect.tscn`:
  - `PreviewViewportContainer` (`SubViewportContainer`, `custom_minimum_size = Vector2(300, 340)`, `stretch = true`) -> `PreviewViewport` (`SubViewport`, `size = Vector2I(300, 340)`, `own_world_3d = true`, `transparent_bg = true`, `msaa_3d = Viewport.Msaa.Msaa4X`, `render_target_update_mode = SubViewport.UpdateMode.WhenVisible`, `handle_input_locally = false`, `gui_disable_input = true`).
  - Private untextured `World3D` containing:
    - `PreviewEnvironment` (`WorldEnvironment` with `BG_CLEAR_COLOR`, cool ambient bounce `Color(0.85, 0.87, 0.90)` at `0.50` energy, zero sky/HDRI maps).
    - 3-point directional studio lighting (`KeyLight`, `FillLight`, `RimLight`) calibrated for `0.85`-roughness matte clay facet separation.
    - `PedestalMesh` (`MeshInstance3D` with `CylinderMesh`, `top_radius = 0.48 m`, `bottom_radius = 0.52 m`, `height = 0.04 m`, centered at `Y = -0.02 m` so soles rest flush at `Y = 0.000 m`, untextured `StandardMaterial3D` slate `Color(0.24, 0.27, 0.31)`).
    - `TurntablePivot` (`Node3D`) parenting the active visual-only character `.glb` instance with **all** `MeshInstance3D` children (`HeadMesh` and `BodyMesh`) set to `Visible = true` and `ShadowCastingSetting.On`.
    - `PreviewCamera3D` (`Camera3D`, `current = true`, `fov = 32.0°`, `near = 0.05 m`, `far = 10.0 m`, positioned at `(0.00, 0.98, 4.10)` looking horizontally along `-Z`) framing a fixed `Y ∈ [-0.05 m, 2.05 m]` vertical reference window so **true relative height differences** across `[1.50 m, 2.00 m]` character models are immediately visible rather than normalized away by auto-zoom.
  - Drive the instanced preview rig's `AnimationPlayer` continuously in the grounded `"Idle"` breathing loop (`FirstPersonKinematics.IdleAnimationName`), paired with gentle idle auto-turntable rotation (`[Export] public float IdleAutoRotateDegreesPerSecond { get; set; } = 12.0f;`) that pauses immediately upon horizontal left-mouse drag (`InputEventMouseMotion` while primary button held over `PreviewViewportContainer`) or discrete `±22.5°` rotation step button clicks (`◄ Rotate` / `Rotate ►`, re-enabled via `Reset View` or re-opening the modal). Detach and `QueueFree()` the preview `.glb` instance inside `CloseMenu()` so unpaused gameplay holds **zero** background skeleton/animation instances.
- [x] **Requirement 6 (CHR-SEL-6 — Generalized `EntPlayerController` Dynamic Rig Resolution, Arbitrary Height Clearance & Shared-Shape Fix):** Refactor `src/Runtime/Entities/Player/EntPlayerController.cs` and `src/Runtime/Entities/Player/EntPlayer.tscn`:
  - Replace hardcoded `FemaleModelScene` / `MaleModelScene` two-slot lookup with a generalized `ResolveCharacterScene(CharacterRigProfile profile)` dictionary cache (`Dictionary<string, PackedScene>`, checking optional exported overrides first and loading `profile.ModelResourcePath` via `ResourceLoader.Load<PackedScene>` on demand) so models `3..N` require zero new `[Export]` properties on `EntPlayer.tscn`.
  - Generalize `HasExpansionHeadroom(CharacterRigProfile targetProfile)` to test overhead clearance whenever `targetProfile.StandingCapsuleHeightMeters > currentActiveStandingHeight + 0.001f`, sweeping up to `targetProfile.StandingCapsuleHeightMeters + FirstPersonKinematics.OverheadClearanceMarginMeters` (`+0.02 m`), and register `EntPlayerController`'s clearance check with `ICharacterSelectionService.RegisterTransitionValidator(...)` in `_Ready()` (unregistering in `_ExitTree()`).
  - Incorporate `[CRIT-01]` and `[MAJ-01]` fixes from `doc/features/implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md`: verify startup `ApplyCharacterProfile(initialProfile)` return status with deterministic fallback to index-`0` `Female`, and duplicate `CapsuleShape3D` per-instance (`resource_local_to_scene = true` + runtime `Duplicate()`) before mutating `Height` or `Radius` across $N$ rigs.
- [x] **Requirement 7 (CHR-SEL-7 — Centralized `Default.tres` Theme Variations & Zero-Texture Compliance):** Extend `src/Runtime/UI/Themes/Default.tres` with procedural `StyleBoxFlat` and typography variations (zero inline `theme_override_*` overrides in `.tscn` or `.cs`, zero `.png` files, zero `ViewportTexture` references):
  - `CharacterSelectModalPanel` (`base_type = &"PanelContainer"`): Studio Slate modal card (`Color(0.129, 0.145, 0.169, 0.96)`, `1 px` slate border, `6 px` corner radius, `24 px` padding, `760x480 px` minimum footprint).
  - `CharacterPreviewStagePanel` (`base_type = &"PanelContainer"`): recessed mid-slate preview stage backdrop (`Color(0.165, 0.188, 0.224, 0.96)`, `1 px` border `Color(0.243, 0.267, 0.318, 1.0)`, `2 px` steel-blue bottom accent rule `Color(0.302, 0.616, 0.878, 0.85)`, `6 px` corner radius) behind the transparent `SubViewportContainer`.
  - `CharacterRosterSelectedButton` (`base_type = &"Button"`): highlighted steel-blue border/fill variation denoting the currently previewed roster entry even when keyboard focus moves to `Rotate`, `Reset View`, `Apply Character`, or `Back`.
  - `CharacterMetaTitleLabel`, `CharacterMetaDetailLabel`, and `CharacterStatusWarningLabel` (`base_type = &"Label"`): clean hierarchical typography for model specs and clearance warnings.
- [x] **Requirement 8 (CHR-SEL-8 — Explicit Out-of-Scope Boundaries & Standards Compliance):**
  - **Explicitly Out of Scope:** In-game gameplay hotkeys for character switching (selection remains strictly inside the `Escape` Pause Menu flow; zero new actions added to `src/Runtime/Core/InputActions.cs` or `src/Runtime/project.godot`), parametric body-morph sliders, modular armor/clothing equipment slots, 3D surface/skin textures (prohibited by `ADR-0001`), static 2D `.png` portrait thumbnails (prohibited without an `ADR-0002` amendment and unnecessary with live `SubViewportContainer`), network/multiplayer replication, modifications to `./img/`, or edits to `doc/**/_*_Template.md`.
  - **Standards Preservation:** Maintain 100% compliance with repository C# standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` wrappers, complete XML doc comments, and `//Do nothing` empty branches).

## 🎨 UI/UX Design & Interactions

### 1. Extensible $N$-Model Catalog Schema & Reference Roster ($N > 2$ Working Assumption)

| Catalog Slot | `ProfileId` (`settings.cfg`) | Asset Status | Runtime `.glb` (`res://assets/models/`) | Crown Height | FPV Eye Height | Capsule `(R, H)` | Matte Clay Swatch `(R, G, B)` | Required Swap Headroom |
|---|---|---|---|---|---|---|---|---|
| **`0` (Default)** | `"Female"` | **Committed (`v0.1.1`)** | `MdlFemaleBase.glb` | `1.70 m` | `1.57 m` | `(0.30 m, 1.70 m)` | `(0.72, 0.70, 0.69)` Warm Clay | `1.72 m` |
| **`1`** | `"Male"` | **Committed (`v0.1.1`)** | `MdlMaleBase.glb` | `1.85 m` | `1.72 m` | `(0.30 m, 1.85 m)` | `(0.68, 0.70, 0.72)` Cool Clay | `1.87 m` |
| **`2` *(Schema Slot)*** | `"Compact"` / `"Scout"` | *Catalog-Ready ($N \ge 3$)* | `MdlCompactBase.glb` *(future)* | `1.60 m` | `1.48 m` | `(0.28 m, 1.60 m)` | `(0.74, 0.68, 0.62)` Ochre Clay | `1.62 m` |
| **`3` *(Schema Slot)*** | `"Athletic"` | *Catalog-Ready ($N \ge 4$)* | `MdlAthleticBase.glb` *(future)* | `1.78 m` | `1.65 m` | `(0.30 m, 1.78 m)` | `(0.66, 0.71, 0.68)` Sage Clay | `1.80 m` |
| **`4..N` *(Schema Slot)*** | `"Heavy"` / `"..."` | *Catalog-Ready ($N \ge 5$)* | `MdlHeavyBase.glb` *(future)* | `1.95 m` | `1.81 m` | `(0.34 m, 1.95 m)` | `(0.58, 0.60, 0.64)` Basalt Clay | `1.97 m` |

*Note:* At startup, `CharacterSelectionService` filters `CharacterCatalog.DefaultProfiles` through an injectable `resourceExistsPredicate` (`ResourceLoader.Exists(profile.ModelResourcePath)` in Godot; configurable mock predicate in `MSTest`). Every staged `.glb` present under `src/Runtime/assets/models/` populates `AvailableProfiles` automatically, allowing immediate shipping with the 2 committed `.glb` rigs while verifying `3..12+` model rosters in unit tests and supporting drop-in `.glb` additions with zero UI refactoring.

### 2. Two-Column `ScrCharacterSelect` Modal Wireframe (`1280x720` Reference Viewport)

```text
┌──────────────────────────────────────────────────────────────────────────────────┐
│  SELECT CHARACTER                                                    Model 2 / 5 │
│  ──────────────────────────────────────────────────────────────────────────────  │
│  ┌─ Roster (ScrollContainer) ───────┐  ┌─ Live 3D Preview (300x340 SubViewport)┐ │
│  │  [ < Prev ]    2 / 5   [ Next > ]│  │      OwnWorld3D + TransparentBg       │ │
│  │ ┌──────────────────────────────┐ │  │                                       │ │
│  │ │  Female (1.70 m)    [ACTIVE] │ │  │               .───.                   │ │
│  │ └──────────────────────────────┘ │  │              (     )  <- HeadVisible  │ │
│  │ ╔══════════════════════════════╗ │  │             .─┴───┴─.                 │ │
│  │ ║► Male (1.85 m)               ║ │  │            /  │   │  \                │ │
│  │ ╚══════════════════════════════╝ │  │           /   │   │   \               │ │
│  │ ┌──────────────────────────────┐ │  │          │    ├───┤    │              │ │
│  │ │  Scout (1.60 m)              │ │  │               │   │                   │ │
│  │ └──────────────────────────────┘ │  │               │   │                   │ │
│  │ ┌──────────────────────────────┐ │  │              _┴_ _┴_                  │ │
│  │ │  Athletic (1.78 m)           │ │  │         .───═════════───.             │ │
│  │ └──────────────────────────────┘ │  │         `───────────────´ Pedestal    │ │
│  │ ┌──────────────────────────────┐ │  │  (Idle motion • Drag or ◄ / ► orbit)  │ │
│  │ │  Heavy (1.95 m)              │ │  └───────────────────────────────────────┘ │
│  │ └──────────────────────────────┘ │  [ ◄ Rotate ]  [ Reset View ]  [ Rotate ► ]│
│  └──────────────────────────────────┘  Male • 1.85 m Crown • 1.72 m Eye Level    │
│                                        Cool Matte Clay • Clearance: OK (>=1.87m) │
│  ──────────────────────────────────────────────────────────────────────────────  │
│                                              [    Back    ]  [ Apply Character ] │
└──────────────────────────────────────────────────────────────────────────────────┘
```

### 3. Modal Navigation, Non-Destructive Preview & Commit Sequence

```mermaid
sequenceDiagram
    participant User as Player (Keyboard / Mouse)
    participant Win as SysMainGameWindow
    participant Pause as ScrPauseMenuController
    participant Select as ScrCharacterSelectController
    participant Stage as PreviewViewport (OwnWorld3D)
    participant Svc as ICharacterSelectionService
    participant Player as EntPlayerController

    User->>Win: Press Escape -> PauseModalView.PauseRoot
    Win->>Pause: OpenMenu() ("Character: Female...")
    User->>Pause: Activate CharacterButton
    Pause->>Win: CharacterSelectRequested
    Win->>Select: OpenMenu() -> Preview = Committed ("Female")
    Select->>Stage: Instantiate MdlFemaleBase (HeadMesh=Visible, Clip=Idle, Yaw=+22°, AutoOrbit=12°/s)

    loop Browse N > 2 Models Without Mutating EntPlayer
        User->>Select: Click / Arrow / Next > across Models 1..N
        Select->>Stage: Swap Preview Mdl*.glb (Idle Loop) on Fixed [-0.05m..2.05m] Stage
        Select->>Svc: CanSelectProfile(previewId)
        Svc->>Player: Invoke Clearance Validator (ShapeCast3D / TestMove)
        Svc-->>Select: Validation Result (IsAllowed / Warning Message)
        User->>Select: Optional Mouse-Drag / ◄ Rotate / Rotate ► (Pauses Auto-Orbit)
    end

    alt Player Confirms ("Apply Character")
        User->>Select: Click ApplyButton
        Select->>Svc: SetProfile(previewId, persist: true)
        Svc->>Player: Pre-validated ProfileChanged -> Same-frame Rig + Eye + Capsule Snap
        Svc->>Svc: Write [character] variant="<ProfileId>" to user://settings.cfg
        Select->>Win: Close CharacterSelect -> Return Focus to ScrPauseMenu.CharacterButton
    else Player Cancels ("Back" or Escape)
        User->>Win: Press Escape / Click BackButton
        Win->>Select: CloseMenu() -> Free Preview Instance (EntPlayer & settings.cfg untouched)
        Win->>Pause: Restore ScrPauseMenu (Focus on CharacterButton)
    end
```

## 💻 Technical Details

### 1. Godot 4.7 Scene Hierarchy & Modal Coexistence (`SysMainGameWindow` + `ScrCharacterSelect`)
```text
SysMainGameWindow (Node3D — Always)
├── Lvl01Showcase (Node3D — Pausable, frozen while SceneTree.Paused == true)
└── UILayer (CanvasLayer — Always, layer = 10)
    ├── UiCrosshair (Hidden while paused)
    ├── [Optional HUD Widgets, e.g., UiCharacterPortrait]
    ├── ScrPauseMenu (Control — Always, backdrop stays active across PauseRoot & CharacterSelect)
    └── ScrCharacterSelect (Control — Always, visible only in PauseModalView.CharacterSelect, theme = Default.tres)
        └── CenterContainer (Full-Rect, Ignore mouse)
            └── SelectModalPanel (PanelContainer — variation = &"CharacterSelectModalPanel", min_size = (760, 480))
                └── RootVBox (VBoxContainer)
                    ├── HeaderRow (HBoxContainer — TitleLabel "SELECT CHARACTER" + RosterCounterLabel "1 / N")
                    ├── TopSeparator (HSeparator)
                    ├── BodyColumns (HBoxContainer)
                    │   ├── LeftRosterColumn (VBoxContainer — min_width = 280)
                    │   │   ├── PagerRow (HBoxContainer — PrevButton "<", PageLabel, NextButton ">")
                    │   │   └── RosterScroll (ScrollContainer — follow_focus = true, size_flags_vertical = ExpandFill)
                    │   │       └── RosterList (VBoxContainer — dynamically populated 1..N CharacterRosterButtons)
                    │   └── RightPreviewColumn (VBoxContainer — size_flags_horizontal = ExpandFill)
                    │       ├── PreviewStagePanel (PanelContainer — variation = &"CharacterPreviewStagePanel")
                    │       │   └── PreviewViewportContainer (SubViewportContainer — min_size = (300, 340), stretch = true)
                    │       │       └── PreviewViewport (SubViewport — size = (300, 340), own_world_3d = true, transparent_bg = true, msaa_3d = 2, update_mode = WhenVisible, gui_disable_input = true)
                    │       │           └── PreviewStage3D (Node3D)
                    │       │               ├── PreviewEnvironment (WorldEnvironment — BG_CLEAR_COLOR, cool ambient 0.50, zero textures)
                    │       │               ├── KeyLight (DirectionalLight3D — (-35°, +38°, 0°), energy = 1.15)
                    │       │               ├── FillLight (DirectionalLight3D — (-15°, -50°, 0°), energy = 0.45)
                    │       │               ├── RimLight (DirectionalLight3D — (+20°, +155°, 0°), energy = 0.90)
                    │       │               ├── PedestalMesh (MeshInstance3D — CylinderMesh R=0.50m, H=0.04m, Y=-0.02m, matte slate)
                    │       │               ├── TurntablePivot (Node3D — Y-axis orbit yaw)
                    │       │               │   └── [Instanced Preview Rig: Mdl*.glb with HeadMesh & BodyMesh Visible]
                    │       │               └── PreviewCamera3D (Camera3D — current = true, fov = 32.0°, pos = (0.00, 0.98, 4.10))
                    │       ├── TurntableControlsRow (HBoxContainer — RotateLeftButton, ResetYawButton, RotateRightButton)
                    │       ├── CharacterNameLabel (Label — variation = &"CharacterMetaTitleLabel")
                    │       ├── CharacterSpecsLabel (Label — variation = &"CharacterMetaDetailLabel")
                    │       └── ClearanceStatusLabel (Label — variation = &"CharacterStatusWarningLabel")
                    ├── BottomSeparator (HSeparator)
                    └── FooterButtonsRow (HBoxContainer — alignment = End: BackButton "Back", ApplyButton "Apply Character")
```

### 2. Fixed-Scale Full-Body Camera Framing Formula (`ComputeFixedStageCameraFraming`)
If a preview camera auto-fitted its distance to each rig's individual bounding box, a `1.60 m` rig and a `1.95 m` rig would occupy identical pixel heights inside `PreviewViewport`, hiding their true metric scale difference. Instead, `CharacterSelectionState.ComputeFixedStageCameraFraming(...)` anchors `PreviewCamera3D` to a fixed vertical reference window $[Y_{\min}, Y_{\max}] = [-0.05\text{ m}, 2.05\text{ m}]$ ($H_{\text{span}} = 2.10\text{ m}$, $Y_{\text{center}} = 0.98\text{ m}$) with vertical field-of-view $\theta_{\text{fov}} = 32.0^\circ$:
$$Z_{\text{cam}} = \frac{H_{\text{span}} / 2}{\tan(\theta_{\text{fov}} / 2)} + R_{\text{pedestal}} = \frac{1.05}{\tan(16.0^\circ)} + 0.44 \approx 4.10\text{ m}$$
At `(0.00, 0.98, 4.10)`, the `0.50 m`-radius pedestal base stays anchored near the bottom edge of the `300x340` viewport while `1.60 m`, `1.70 m`, `1.85 m`, and `1.95 m` characters visibly rise to `~78%`, `~82%`, `~89%`, and `~94%` of the stage height respectively—preserving exact comparative scale across $N$ models without head or foot clipping.

### 3. Why Live `SubViewportContainer` Satisfies `ADR-0001`, `ADR-0002` & `check_r3_godot.py` With Zero Exceptions
Static audit `audit_runtime_structure` in `helpers/e2e/checks/check_r3_godot.py` (`lines 26–55` and `154–190`) rejects any new `.png` texture files under `src/Runtime/` and forbids `ImageTexture`, `CompressedTexture2D`, `AtlasTexture`, `ViewportTexture`, and `ShaderMaterial` across `.tscn`, `.tres`, and `.cs` files:
- `SubViewportContainer` composites its direct child `SubViewport` (`own_world_3d = true`, `transparent_bg = true`) natively inside Godot's `CanvasItem` draw tree **without** referencing `ViewportTexture` or saving `.png` thumbnails.
- Every previewed character rig (`Mdl*.glb`) and `PedestalMesh` uses untextured matte `StandardMaterial3D` swatches (`0` image or procedural textures).
- Consequently, `check_r3_godot.py` passes **100% unmodified** with zero new whitelist rules and zero texture exceptions.

### 4. Built-In Remediation of Code Review Findings (`[CRIT-01]`, `[CRIT-02]`, `[MAJ-01]`) & `.tres` Catalog Alignment
Implementing this specification simultaneously resolves three open findings from `doc/features/implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md` and aligns directly with the string-ID `.tres` character schema in `doc/features/FuturePotential/2026-12-09_CharacterResourceDefinition.md`:
- **`[CRIT-01]` (Startup Variant Rejection Fallback):** `EntPlayerController._Ready()` checks `ApplyCharacterProfile(initialProfile)` and falls back deterministically to `CharacterCatalog.DefaultProfile` (`Female`) while synchronizing `ICharacterSelectionService` if persisted startup headroom is obstructed.
- **`[CRIT-02]` (Re-Entrant `VariantChanged` Out-of-Order Broadcast):** `CharacterSelectionService` runs `EntPlayerController`'s registered transition validator (`CanSelectProfile`) **prior** to mutating `CurrentProfile` / `CurrentVariant`, eliminating optimistic state mutation and re-entrant rollback calls.
- **`[MAJ-01]` (Shared `CapsuleShape3D` SubResource Mutation):** `EntPlayer.tscn` marks `CapsuleShape3D_Player` `resource_local_to_scene = true` and `EntPlayerController` duplicates `CapsuleShape3D` per instance in `_Ready()` before resizing height/radius across $N$ character profiles.
- **Seamless `.tres` Resource Catalog Binding (`CHAR-RES-1..CHAR-RES-8`):** Because `CharacterSelectionState` and `ICharacterSelectionService` key characters by case-insensitive string `ProfileId` / `CharacterId`, `ScrCharacterSelect` binds identically to pure-C# `CharacterRigProfile` entries or `.tres`-authored `CharacterSpec` entries loaded from `res://CharacterCatalog.tres`.

## 🧪 Testing Plan
- **Headless Pure C# & Service Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - Add `CharacterSelectionPreviewTests.cs` inside `src/Runtime.Tests/` verifying multi-model ($N = 2, 3, 5, 12$) behavior without launching Godot:
    - **Catalog & Modulo Stepping:** Verifies `CharacterCatalog` lookup by `ProfileId` (case-insensitive, trimmed, unknown/null fallback to index `0` `Female`), `StepCatalogIndex` bidirectional wrap-around (`0 - 1 -> N - 1`, `N - 1 + 1 -> 0`) for `N = 5` and `N = 12` synthetic profiles, and `FilterAvailableProfiles` asset-existence filtering.
    - **Decoupled Preview vs. Commit State:** Verifies browsing across `5` models in `CharacterSelectionState` mutates `PreviewIndex` / `PreviewProfile` and `HasUncommittedChange` while leaving `CommittedIndex` untouched until commit; verifies `Reset` / `Cancel` restores `PreviewIndex == CommittedIndex`.
    - **Turntable, `Idle` Motion & Fixed-Stage Camera Math:** Verifies `StepAutoTurntable` advances yaw at `12.0°/s` while unpinned, `AddManualYawDelta` pins manual orbit, wraps arbitrary angles into `[-π, π)`, and ignores `NaN`/`±Infinity`, `ResetPreviewYaw` restores `+22°` and unpins auto-orbit, `PreviewAnimationClipName` remains locked to `"Idle"`, and `ComputeFixedStageCameraFraming` keeps both `Y = 0.00 m` soles and `Y = 2.00 m` crowns inside the `32°` vertical frustum.
    - **Pre-Validated `CharacterSelectionService` (`[CRIT-02]` Regression Test):** Verifies that when a registered transition validator rejects a tall profile (`1.95 m`), `CanSelectProfile` returns `IsAllowed == false` with a non-empty reason, and `SetProfile` returns `false` **without** mutating `CurrentProfile`, **without** firing `VariantChanged`/`ProfileChanged`, and **without** writing `user://settings.cfg`.
    - **Two-Level `PauseMenuState` Modal Stack:** Verifies `Escape` transitions `Hidden -> PauseRoot` and `CharacterSelect -> PauseRoot` (never jumping `CharacterSelect -> Hidden` directly).
    - **Scene & Theme Static Contract Test:** Parses on-disk `ScrPauseMenu.tscn`, `ScrCharacterSelect.tscn`, and `src/Runtime/UI/Themes/Default.tres` to assert zero inline `theme_override_*` attributes, valid `OwnWorld3D` + `TransparentBg` `SubViewport` configuration, and zero forbidden texture references.
- **Blender 5.3 Multi-Model Parity Audit (`helpers/e2e/blender/`):**
  - Any newly added `.glb` rig in `CharacterCatalog` (`MdlFemaleBase.glb`, `MdlMaleBase.glb`, and future `Mdl*.glb` variants) must pass `helpers/e2e/blender/blender_inspect.py` and `helpers/e2e/blender/blender_deformation_test.py` (`51/51` matching deform bone names/parents, watertight `HeadMesh` + `BodyMesh` collar parity, `9/9` matching locomotion clips, `0` unweighted vertices, `0` textures).
- **Godot Build, Export & 4-Tier E2E Runtime Verification (`helpers/build.bat` & `helpers/e2e/run_e2e.py`):**
  - Confirm `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` succeed with `0` warnings and `0` errors, and `helpers/build.bat` exports `bin/CI_Build/BodyFPS.exe` cleanly.
  - Confirm `check_r1_concept.py` and `check_r3_godot.py` pass with `0` broken references, `0` unauthorized texture files, and `0` forbidden texture/shader tokens.
  - Extend `helpers/e2e/godot/e2e_probe.gd` to test:
    1. Pressing `Escape` -> clicking `CharacterButton` opens `ScrCharacterSelect` (`PauseModalView.CharacterSelect`).
    2. Previewing a different character updates `PreviewViewport` (`HeadMesh.Visible == true`, opaque 3D clay pixels at center, `Alpha == 0` in upper corners) **without** changing `EntPlayer.ActiveCharacterVariant` until `"Apply Character"` is pressed, and pressing `Escape` inside `ScrCharacterSelect` cancels back to `ScrPauseMenu` without mutating `EntPlayer`.
    3. Pressing `"Apply Character"` snaps `EntPlayer` rig, `CameraPivot.Position.Y` (`1.57 m` <-> `1.72 m`), and per-instance `CapsuleShape3D.Height` (`1.70 m` <-> `1.85 m`) on the exact same frame while keeping main-world `HeadMesh` in `ShadowsOnly` mode.

## ✅ Resolved Architectural Decisions (2026-12-09)
1. **Dedicated Two-Column `ScrCharacterSelect` Sub-Modal Topology:** **Approved.** Keep the primary `Escape` Pause Menu (`ScrPauseMenu`) compact (`320 px` with `Resume`, `Character: <DisplayName>...`, `Quit`) and open the dedicated two-column `760x480 px` `ScrCharacterSelect` modal sub-screen when `CharacterButton` is activated, popping back one modal level (`CharacterSelect -> PauseRoot`) on `Back` or `Escape`.
2. **Explicit `"Apply Character"` Commit Lifecycle:** **Approved.** Decouple non-destructive roster previewing (`PreviewProfile`) from active player mutation (`CommittedProfile`). Browsing across $N$ models updates only the 3D preview stage (with zero intermediate `EntPlayer` rig churn or `user://settings.cfg` writes, and full 3D preview inspection even when low overhead geometry blocks applying a taller rig) until `"Apply Character"` is confirmed.
3. **String `ProfileId` Catalog Registry With `CharacterModelVariant` Compatibility Bridge:** **Approved.** Key `CharacterCatalog`, `CharacterSelectionState`, `ICharacterSelectionService`, and `user://settings.cfg` persistence by stable case-insensitive string `ProfileId`s (`"Female"`, `"Male"`, and models `3..N`, aligning directly with `.tres` `CharacterId`s) while retaining `CharacterModelVariant` overloads for backward compatibility.
4. **`Idle` Preview Animation Motion & Gentle Idle Auto-Turntable:** **Approved.** Drive the previewed 3D rig exclusively with the grounded `"Idle"` breathing animation clip (omitting multi-pose `Walk` / `CrouchIdle` toggle buttons for a cleaner preview toolbar) paired with gentle `12.0°/s` idle auto-turntable rotation that pauses on manual mouse-drag or `◄ Rotate` / `Rotate ►` orbit input and resets to `+22°` via `Reset View`.

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Coordinate Spaces & Pure C# `Scripts.Core` Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Shared 51-Bone Blender 5.3 to Godot `.glb` Workflow](../../30%20Asset%20Pipeline.md)
- [42 Game Services — `ServiceLocator`, `IFeatureService` & `ICharacterSelectionService`](../../42%20Game%20Services.md)
- [43 Game Objects — `EntPlayer`, `ScrPauseMenu` & `Lvl01Showcase`](../../43%20Game%20Objects.md)
- [50 Art Style — Zero-Texture Matte Clay Swatches & Sculptural Mannequin Head](../../50%20Art%20Style.md)
- [57 Key Bindings — Centralized `InputActions` Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — `SysMainGameWindow` & `UILayer` Composite Hierarchy](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig.tres` & `IFeatureService` Registry](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Mandatory `Scr`, `Ent`, `Ui` & `Mdl` Role Prefixes](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Pause Menu Specification: Escape Modal Pause Menu (`Resume` & `Quit`)](../implemented/2026-12-06_EscapePauseMenu.md)
- [Implemented Baseline Character Specification: Runtime Character Model Selection (`Female` & `Male` Rigs)](../implemented/2026-12-07_CharacterModelSelection.md)
- [Future Potential Character Resource Specification: Data-Driven Character Resource Class (`.tres` Persistence & Godot Inspector Editing)](../FuturePotential/2026-12-09_CharacterResourceDefinition.md)
- [Future Potential HUD Specification: Corner Character Portrait HUD](../FuturePotential/2026-12-08_CornerCharacterPortraitHud.md)
- [Future Potential Pause Backdrop Specification: Pause Menu Frosted Background Blur & Calibrated Darkening](../FuturePotential/2026-12-08_PauseMenuBackgroundBlurAndDarken.md)
- [Runtime & Core Services Architectural Code Review (`[CRIT-01]`, `[CRIT-02]`, `[MAJ-01]`)](./2026-12-08_GeneralArchitecture_CodeReviewResults.md)
