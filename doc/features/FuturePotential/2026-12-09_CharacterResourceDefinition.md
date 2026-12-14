# Data-Driven Character Resource Class (`.tres` Persistence & Godot Inspector Editing)

* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)
* **Created:** 2026-12-09
* **Updated:** 2026-12-11
* **Requirements:** CHAR-RES-1 through CHAR-RES-8 (`[Tool] [GlobalClass] Character : Resource` `.tres` Schema, `CharacterCatalog.tres` Export-Safe Registry, Pure C# `CharacterSpec` & `CharacterVitalsState` in `Scripts.Core`, `ICharacterSelectionService` Resource-Driven Migration & Pre-Transition Clearance Validator, `EntPlayerController` & `ScrPauseMenu` Dynamic Integration, Pre-Shipped `FemaleCharacter.tres` & `MaleCharacter.tres` Presets & 4-Tier E2E Verification)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Baseline Alignment:** `v1.0.0` ([`2026-12-09_CharacterSelectionWithPreview.md`](../implemented/2026-12-09_CharacterSelectionWithPreview.md) and [`2026-12-10_GitHubShowcaseReadiness.md`](../implemented/2026-12-10_GitHubShowcaseReadiness.md)) already implemented the pure-C# string-keyed `CharacterCatalog`, pre-mutation `ICharacterSelectionService` clearance validator (`[CRIT-02]`), startup fallback (`[CRIT-01]`), per-instance `CapsuleShape3D.Duplicate()` (`[MAJ-01]`), centralized `ISettingsService` (`[MAJ-05]`), dynamic `EntPlayerController.ResolveCharacterScene(...)`, and `ScrCharacterSelect` live 3D turntable. Remaining `v1.1+` work in this specification focuses on `[Tool] [GlobalClass] Character : Resource` `.tres` Inspector authoring (`CharacterCatalog.tres`) and per-entity `CharacterVitalsState` health/armor modeling.

## 📖 Overview
Introduce a first-class, Inspector-editable Godot 4.7 custom `Resource` class (`[Tool] [GlobalClass] public partial class Character : Resource` in `src/Runtime/Entities/Characters/Character.cs`) that encapsulates a playable or non-playable character's complete archetype definition—**identity/name, 3D model scene/file, health and armor vitals, anatomical first-person camera/collider dimensions, and locomotion speeds**—and persists natively on disk as human-readable `format=3` `.tres` files (starting with `src/Runtime/Entities/Characters/FemaleCharacter.tres` and `src/Runtime/Entities/Characters/MaleCharacter.tres`, indexed via `src/Runtime/CharacterCatalog.tres`).

Empirical inspection of the current baseline (`v0.1.1+1000`) identifies three architectural limitations in how character data is modeled today:
1. **Hardcoded C# Rig Constants & Fixed Two-Variant Enum:** Playable character metadata is currently hardcoded inside `src/Runtime/Scripts/Core/FirstPersonKinematics.cs` across the two-value `CharacterModelVariant` enum (`lines 159–170`), `CharacterRigProfile` (`lines 175–274`), and static constants in `GetCharacterRigProfile(...)` (`lines 330–408, 1166–1200`). Adding a third character preset or tuning an existing character's name, model path, or eye height requires modifying C# source files and recompiling.
2. **Split Scene/Controller Exports & Missing Health/Vitals Domain:** `src/Runtime/Entities/Player/EntPlayer.tscn` (`lines 4–5, 17–18`) and `src/Runtime/Entities/Player/EntPlayerController.cs` (`lines 24–80`) hardwire separate `FemaleModelScene` and `MaleModelScene` `PackedScene` exports alongside character-agnostic controller scalars (`WalkSpeed = 4.0f`, `CrouchWalkSpeed = 2.0f`, `JumpVelocity = 4.2f`), and define **zero** character health, armor, or regeneration properties.
3. **Transition Validation & Shared-Resource Mutation Risks:** As identified in `doc/features/implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md` (`[CRIT-01]`, `[CRIT-02]`, `[MAJ-01]`), optimistic character-swap event broadcasting and in-place sub-resource mutation risk state desynchronization when overhead clearance rejects a taller rig or when shared resources are mutated at runtime.

Following the repository's established `[Tool] [GlobalClass]` `FeatureConfig.cs` / `FeatureConfig.tres` pattern, this feature separates **Inspector-authored `.tres` archetype data** (`Entities.Characters.Character`) from **pure zero-Godot C# validation and per-entity mutable vitals** (`Scripts.Core.CharacterSpec` and `Scripts.Core.CharacterVitalsState`), preserving 100% headless `MSTest` coverage, zero-texture 3D compliance (`ADR-0001` / `ADR-0002`), and backward-compatible `ScrPauseMenu` + `user://settings.cfg` character persistence.

## 🎯 Goals & Use Cases
- **Goal 1 (Native Godot 4.7 Inspector Authoring & `.tres` Persistence):** Register `[Tool] [GlobalClass] public partial class Character : Resource` so designers and engineers can create, duplicate, inspect, and edit character `.tres` files directly inside the Godot Editor (**FileSystem -> Create New -> Resource -> `Character`**) with grouped Inspector categories, range sliders, file/scene pickers, and descriptive tooltips.
- **Goal 2 (Unified Character Schema — Model, Name, Health, Spatial Rig & Movement):** Consolidate identity (`CharacterId`, `DisplayName`, `Description`, `Variant`), 3D rig references (`ModelScene`, `ModelResourcePath`, optional `PortraitModelScene`, `InstancedNodeName`), health and survivability (`MaxHealth`, `InitialHealth`, `MaxArmor`, `InitialArmor`, `HealthRegenPerSecond`, `IsInvulnerable`), first-person camera/capsule geometry (`CrownHeightMeters`, `StandingEyeHeightMeters`, `CrouchEyeHeightMeters`, `CapsuleRadiusMeters`, `StandingCapsuleHeightMeters`, `CrouchCapsuleHeightMeters`, `StandingCameraForwardOffsetMeters`, `CrouchCameraForwardOffsetMeters`), and movement tuning (`WalkSpeedMetersPerSecond`, `SprintSpeedMetersPerSecond`, `CrouchWalkSpeedMetersPerSecond`, `JumpVelocityMetersPerSecond`, `GravityScale`) in one cohesive `.tres` resource.
- **Goal 3 (Immutable `.tres` Archetype vs. Per-Entity Runtime Vitals & Export-Safe Packaging):** Treat loaded `.tres` `Character` resources as immutable templates at runtime while initializing an isolated pure-C# `CharacterVitalsState` (`CurrentHealth`, `CurrentArmor`, `IsAlive`) per entity instance, and reference all selectable `.tres` presets from `src/Runtime/CharacterCatalog.tres` so `fgvm godot --headless --export-release` automatically bundles every `.tres` and `.glb` dependency into `BodyFPS.exe` / `.pck`.
- **Goal 4 (Zero-Godot `Scripts.Core` Boundary & Seamless Backward Compatibility):** Keep all property sanitization, clamping, health damage/heal/regen math, and legacy `CharacterModelVariant` bridging in pure C# (`src/Runtime/Scripts/Core/CharacterSpec.cs`, zero `using Godot;` dependency) linked into `src/Runtime.Tests/Runtime.Tests.csproj`, while eliminating re-entrant swap rejection bugs (`[CRIT-01]`, `[CRIT-02]`) via pre-transition clearance validation.
- **Use Case A (Authoring or Tuning a Character `.tres` in the Godot Editor):** A developer right-clicks `res://Entities/Characters/` in the Godot FileSystem dock, selects **Create New -> Resource -> `Character`**, saves `VanguardCharacter.tres`, assigns `MdlMaleBase.glb` to `ModelScene`, sets `DisplayName = "Vanguard"`, `MaxHealth = 150.0`, `InitialHealth = 150.0`, and `WalkSpeedMetersPerSecond = 3.8`, and appends `VanguardCharacter.tres` to `res://CharacterCatalog.tres`—making `"Character: Vanguard"` immediately selectable in `ScrPauseMenu` with zero C# code edits.
- **Use Case B (Inspector Single-Scene Testing Override on `EntPlayer`):** While iterating on a prototype character `.tres` in the Godot Editor, a designer drags the `.tres` onto `EntPlayer`'s `[Export] public Character? CharacterOverride` slot in `Lvl01Showcase.tscn` (or `EntPlayer.tscn`) to test its model, eye height, capsule clearance, speeds, and initial health directly on play.
- **Use Case C (Runtime Pause-Menu Cycling Across `.tres` Presets):** Pressing `Escape` opens `ScrPauseMenu`; clicking `"Character: Female"` cycles through `CharacterCatalog.tres` entries (`FemaleCharacter.tres` -> `MaleCharacter.tres` -> any additional cataloged `.tres`), validating `StandingCapsuleHeightMeters + 0.02 m` overhead headroom prior to commit, swapping the instanced 3D rig, snapping eye/capsule geometry and locomotion speeds on the exact same frame, and persisting `[character] id` in `user://settings.cfg`.
- **Use Case D (Deterministic Runtime Health & Vitals Lifecycle):** On character initialization or archetype swap, `EntPlayerController` initializes its owned `CharacterVitalsState` from the `.tres` archetype's sanitized `MaxHealth` / `InitialHealth` (preserving normalized health percentage or resetting cleanly per policy) without ever mutating the cached `Character` `.tres` resource in memory or on disk.

## 👥 Target Audience / User Roles
- **Game Designers & Character Artists:** Creating and balancing character `.tres` files (models, names, health pools, eye heights, and movement speeds) visually inside the Godot 4.7 Inspector without recompiling C#.
- **Gameplay, UI & Architecture Engineers:** Consuming strongly typed, validated `CharacterSpec` and `CharacterVitalsState` models across `EntPlayerController`, `ICharacterSelectionService`, `ScrPauseMenuController`, `UiCharacterPortrait`, and future combat/HUD systems.
- **Showcase Players & Technical Evaluators:** Inspecting data-driven full-body first-person character presets with distinct physical dimensions, movement attributes, and vitals inside `Lvl01Showcase`.

## ⚙️ Functional Requirements
- [ ] **Requirement 1 (CHAR-RES-1 — `[Tool] [GlobalClass] Character : Resource` `.tres` Schema):** Implement `src/Runtime/Entities/Characters/Character.cs` (`namespace Entities.Characters`, `#nullable enable`, `[Tool]`, `[GlobalClass]`) inheriting `Godot.Resource` so Godot 4.7 serializes `[gd_resource type="Resource" script_class="Character" format=3]` `.tres` files and exposes organized `[ExportGroup]` Inspector sections:
  - **Identity & Metadata:** `CharacterId` (`string`), `DisplayName` (`string`), `Description` (`string`, `PropertyHint.MultilineText`), and `Variant` (`CharacterModelVariant` rig family tag).
  - **3D Model & Presentation:** `ModelScene` (`PackedScene?`, primary `.glb`/`.tscn` character rig), `ModelResourcePath` (`string`, `PropertyHint.File` `"*.glb,*.tscn"` synchronized automatically in `[Tool]` mode when `ModelScene` has a valid `ResourcePath`), `PortraitModelScene` (`PackedScene?`, optional dedicated portrait bust for `UiCharacterPortrait` falling back to `ModelScene`), and `InstancedNodeName` (`string`).
  - **Health & Vitals:** `MaxHealth` (`float`, default `100.0f`), `InitialHealth` (`float`, default `100.0f`), `MaxArmor` (`float`, default `0.0f`), `InitialArmor` (`float`, default `0.0f`), `HealthRegenPerSecond` (`float`, default `0.0f`), and `IsInvulnerable` (`bool`, default `false`).
  - **Spatial & First-Person Camera Rig:** `CrownHeightMeters` (`float`), `StandingEyeHeightMeters` (`float`), `CrouchEyeHeightMeters` (`float`), `CapsuleRadiusMeters` (`float`, default `0.30f`), `StandingCapsuleHeightMeters` (`float`), `CrouchCapsuleHeightMeters` (`float`), `StandingCameraForwardOffsetMeters` (`float`, default `-0.10f`), and `CrouchCameraForwardOffsetMeters` (`float`, default `-0.14f`).
  - **Locomotion & Kinematics:** `WalkSpeedMetersPerSecond` (`float`, default `4.0f`), `SprintSpeedMetersPerSecond` (`float`, default `6.5f`), `CrouchWalkSpeedMetersPerSecond` (`float`, default `2.0f`), `JumpVelocityMetersPerSecond` (`float`, default `4.2f`), and `GravityScale` (`float`, default `1.0f`).
- [ ] **Requirement 2 (CHAR-RES-2 — Pre-Shipped `.tres` Character Presets & Export-Safe `CharacterCatalog.tres`):**
  - Author and commit two canonical `.tres` character files under `src/Runtime/Entities/Characters/`:
    - `FemaleCharacter.tres` (`CharacterId = "female_base"`, `DisplayName = "Female"`, `Variant = Female`, `ModelScene = res://assets/models/MdlFemaleBase.glb`, `MaxHealth = 100.0`, `InitialHealth = 100.0`, `CrownHeightMeters = 1.70`, `StandingEyeHeightMeters = 1.57`, `StandingCapsuleHeightMeters = 1.70`, `CrouchCapsuleHeightMeters = 1.15`, `CrouchEyeHeightMeters = 1.02`, `WalkSpeedMetersPerSecond = 4.0`, `SprintSpeedMetersPerSecond = 6.5`, `CrouchWalkSpeedMetersPerSecond = 2.0`, `JumpVelocityMetersPerSecond = 4.2`).
    - `MaleCharacter.tres` (`CharacterId = "male_base"`, `DisplayName = "Male"`, `Variant = Male`, `ModelScene = res://assets/models/MdlMaleBase.glb`, `MaxHealth = 100.0`, `InitialHealth = 100.0`, `CrownHeightMeters = 1.85`, `StandingEyeHeightMeters = 1.72`, `StandingCapsuleHeightMeters = 1.85`, `CrouchCapsuleHeightMeters = 1.22`, `CrouchEyeHeightMeters = 1.14`, `WalkSpeedMetersPerSecond = 4.0`, `SprintSpeedMetersPerSecond = 6.5`, `CrouchWalkSpeedMetersPerSecond = 2.0`, `JumpVelocityMetersPerSecond = 4.2`).
  - Implement `[Tool] [GlobalClass] public partial class CharacterCatalog : Resource` (`src/Runtime/Entities/Characters/CharacterCatalog.cs`) and `src/Runtime/CharacterCatalog.tres` (`res://CharacterCatalog.tres`) holding `[Export] public Character? DefaultCharacter` (`FemaleCharacter.tres`) and `[Export] public Godot.Collections.Array<Character> Characters` (`[FemaleCharacter.tres, MaleCharacter.tres]`), guaranteeing deterministic `.pck` export bundling without runtime directory-scan fragility.
- [ ] **Requirement 3 (CHAR-RES-3 — Pure C# `CharacterSpec` & `CharacterVitalsState` in `Scripts.Core`):** Add `src/Runtime/Scripts/Core/CharacterSpec.cs` (`namespace Scripts.Core`, zero `using Godot;` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj`) containing:
  - Immutable `readonly struct CharacterSpec` holding all sanitized identity, model path, vitals, spatial rig, and locomotion fields, plus `ToRigProfile()` conversion into `CharacterRigProfile` so all existing `FirstPersonKinematics` callers remain 100% compatible.
  - Pure factory/sanitizer `CharacterSpec.CreateSanitized(...)` clamping non-finite (`NaN` / `±Infinity`), negative, or inverted Inspector inputs into safe physical bounds (e.g., `MaxHealth >= 1.0f`, `InitialHealth` clamped to `[1.0f, MaxHealth]`, `MaxArmor >= 0.0f`, `InitialArmor` clamped to `[0.0f, MaxArmor]`, `CrouchCapsuleHeightMeters <= StandingCapsuleHeightMeters`, `CrouchEyeHeightMeters <= StandingEyeHeightMeters`, non-empty `CharacterId` and `DisplayName` fallbacks, and near-plane wall margin check `CapsuleRadiusMeters >= |CameraForwardOffset| + 0.04f + 0.04f`).
  - Pure deterministic `readonly struct CharacterVitalsState` (`MaxHealth`, `CurrentHealth`, `MaxArmor`, `CurrentArmor`, `HealthRegenPerSecond`, `IsInvulnerable`, `NormalizedHealth`, `IsAlive`) with pure transition helpers `FromSpec(in CharacterSpec spec)`, `ApplyDamage(float amount)`, `Heal(float amount)`, `StepRegeneration(float deltaSeconds)`, and `TransferToSpec(in CharacterSpec nextSpec, bool preserveHealthFraction = true)`.
- [ ] **Requirement 4 (CHAR-RES-4 — `ICharacterSelectionService` Resource Catalog Migration & Pre-Transition Clearance Guard):** Evolve `src/Runtime/Core/Services/Contracts/ICharacterSelectionService.cs` and `src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs` (`#if GODOT`-guarded for `ResourceLoader.Load<CharacterCatalog>("res://CharacterCatalog.tres")` while remaining 100% instantiate-able in headless `MSTest` via pure `IReadOnlyList<CharacterSpec>` constructor injection):
  - Expose `IReadOnlyList<CharacterSpec> AvailableCharacters { get; }`, `CharacterSpec CurrentCharacter { get; }`, `event Action<CharacterSpec>? CharacterChanged`, `bool SelectCharacter(string characterId, bool persist = true)`, and `CharacterSpec CycleCharacter(bool persist = true)`, while retaining `CurrentVariant`, `CurrentProfile`, `SetVariant(...)`, `CycleVariant(...)`, and `VariantChanged` as synchronized backward-compatible adapters.
  - Add `RegisterTransitionValidator(Func<CharacterSpec, bool> validator)` / `UnregisterTransitionValidator(...)` evaluated **before** mutating `CurrentCharacter` / `CurrentVariant` or firing `CharacterChanged` / `VariantChanged`, resolving `[CRIT-02]` out-of-order multicast rollback events when low ceiling geometry rejects expanding into a taller character `.tres`.
  - Persist `[character] id="<CharacterId>"` alongside legacy `[character] variant="<Female|Male>"` in `user://settings.cfg` during interactive sessions, migrating existing `variant="Male"` profiles seamlessly to `"male_base"` and defaulting deterministically to `DefaultCharacter` (`"female_base"`) when unset, unknown, or running under `--headless` / E2E automation.
- [ ] **Requirement 5 (CHAR-RES-5 — `EntPlayerController` `.tres` Consumption, Per-Instance Capsule Duplication & Vitals Wiring):** Update `src/Runtime/Entities/Player/EntPlayerController.cs` and `src/Runtime/Entities/Player/EntPlayer.tscn`:
  - Add `[Export] public Character? CharacterOverride { get; set; }` on `EntPlayerController` (when assigned in a scene, takes precedence over `ICharacterSelectionService` for standalone testing; when `null`, resolves the active character from `ICharacterSelectionService` / `CharacterCatalog.tres`).
  - Duplicate `CapsuleShape3D` into a private per-instance shape during `_Ready()` (`(CapsuleShape3D)_capsuleShape.Duplicate()`, resolving `[MAJ-01]`) and fall back deterministically to `FemaleCharacter.tres` if a persisted taller `.tres` fails startup headroom validation (resolving `[CRIT-01]`).
  - Drive `CapsuleShape3D` (`Radius`, `Height`), `CameraPivot` (`StandingEyeHeightMeters`, `CrouchEyeHeightMeters`, `StandingCameraForwardOffsetMeters`, `CrouchCameraForwardOffsetMeters`), locomotion speeds (`WalkSpeedMetersPerSecond`, `CrouchWalkSpeedMetersPerSecond`, `JumpVelocityMetersPerSecond`, `Gravity * GravityScale`, plus `SprintSpeedMetersPerSecond` when `SPR-1..SPR-8` is active), and instanced `PackedScene` (`Character.ModelScene` or `ResourceLoader.Load<PackedScene>(spec.ModelResourcePath)`) directly from the active `CharacterSpec`.
  - Expose `public CharacterSpec ActiveCharacter { get; }` and `public CharacterVitalsState Vitals { get; }` (plus `ApplyDamage(float)` / `Heal(float)` methods delegating to `CharacterVitalsState`) on `EntPlayerController`, ticking passive `StepRegeneration(deltaSeconds)` in `_PhysicsProcess` without mutating the source `Character` `.tres`.
- [ ] **Requirement 6 (CHAR-RES-6 — Dynamic `ScrPauseMenu` Label & Multi-Preset Cycling):** Update `src/Runtime/Scripts/Core/PauseMenuState.cs` and `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs` so `CharacterButton` displays `"Character: <CurrentCharacter.DisplayName>"` (`FormatCharacterOptionLabel(string? displayName)`) and invokes `ICharacterSelectionService.CycleCharacter(persist: true)`, cycling cleanly across 2 or `N` cataloged `.tres` character definitions while remaining styled strictly through `src/Runtime/UI/Themes/Default.tres`.
- [ ] **Requirement 7 (CHAR-RES-7 — Documentation & Downstream Feature Alignment):**
  - Update `doc/42 Game Services.md`, `doc/43 Game Objects.md`, and `doc/93 Resource Naming.md` on implementation closeout to document `Entities/Characters/*.tres` and `res://CharacterCatalog.tres`.
  - Ensure `PortraitModelScene` / `PortraitModelResourcePath` on `Character` integrates cleanly with `doc/features/FuturePotential/2026-12-08_CornerCharacterPortraitHud.md` (`UiCharacterPortrait`), and `SprintSpeedMetersPerSecond` integrates cleanly with `doc/features/implemented/2026-12-08_FirstPersonSprinting.md`.
- [ ] **Requirement 8 (CHAR-RES-8 — Explicit Out-of-Scope Boundaries & Repository Standards Compliance):**
  - **Explicitly Out of Scope:** HUD health/armor bars (deferred to a dedicated HUD vitals specification), enemy AI damage dealers or hitboxes, death/respawn screen overlays, runtime `.tres` save-game writing to `res://` (read-only inside exported `.pck`; user preferences remain in `user://settings.cfg`), 3D albedo/normal/roughness textures (`0` textures enforced by `ADR-0001`, `ADR-0002`, and `check_r3_godot.py`), modifications to `./img/`, or edits to `doc/**/_*_Template.md`.
  - **C# Standards Compliance:** Enforce `#nullable enable`, Allman braces, single `result` return variable per non-`void` method, explicit `this.` qualifiers, `#region` wrappers, complete XML doc comments, and `//Do nothing` in empty branches across all new and modified `.cs` files.

## 🎨 UI/UX Design & Interactions

### 1. Godot 4.7 Inspector Property Matrix (`Character : Resource`)

| Inspector `[ExportGroup]` | Property Name | C# / Godot Type | Inspector `PropertyHint` | `FemaleCharacter.tres` | `MaleCharacter.tres` | Sanitized Runtime Invariant (`CharacterSpec`) |
|---|---|---|---|---|---|---|
| **Identity & Metadata** | `CharacterId` | `string` | None (slug text) | `"female_base"` | `"male_base"` | Trimmed lowercase slug; fallback `"female_base"` |
| **Identity & Metadata** | `DisplayName` | `string` | None | `"Female"` | `"Male"` | Trimmed non-empty string; fallback `"Female"` |
| **Identity & Metadata** | `Description` | `string` | `MultilineText` | `"1.70 m low-poly female showcase rig."` | `"1.85 m low-poly male showcase rig."` | Trimmed string (`string.Empty` if `null`) |
| **Identity & Metadata** | `Variant` | `CharacterModelVariant` | Enum dropdown | `Female` (`0`) | `Male` (`1`) | Valid `CharacterModelVariant` enum (`Female` fallback) |
| **3D Model & Presentation** | `ModelScene` | `PackedScene?` | Resource picker (`.glb`/`.tscn`) | `MdlFemaleBase.glb` | `MdlMaleBase.glb` | Primary instanced 3D rig (`0` textures per `ADR-0001`) |
| **3D Model & Presentation** | `ModelResourcePath` | `string` | `File` (`"*.glb,*.tscn"`) | `"res://assets/models/MdlFemaleBase.glb"` | `"res://assets/models/MdlMaleBase.glb"` | Auto-synced from `ModelScene.ResourcePath`; fallback Female `.glb` |
| **3D Model & Presentation** | `PortraitModelScene` | `PackedScene?` | Resource picker (`.glb`/`.tscn`) | `null` *(uses `ModelScene`)* | `null` *(uses `ModelScene`)* | Optional dedicated bust for `UiCharacterPortrait` |
| **3D Model & Presentation** | `InstancedNodeName` | `string` | None | `"MdlFemaleBase"` | `"MdlMaleBase"` | Sanitized non-empty node identifier |
| **Health & Vitals** | `MaxHealth` | `float` | `Range` (`"1,1000,1,or_greater"`) | `100.0` | `100.0` | Finite `>= 1.0f` (`100.0f` fallback) |
| **Health & Vitals** | `InitialHealth` | `float` | `Range` (`"1,1000,1,or_greater"`) | `100.0` | `100.0` | Clamped to `[1.0f, MaxHealth]` |
| **Health & Vitals** | `MaxArmor` | `float` | `Range` (`"0,500,1,or_greater"`) | `0.0` | `0.0` | Finite `>= 0.0f` |
| **Health & Vitals** | `InitialArmor` | `float` | `Range` (`"0,500,1,or_greater"`) | `0.0` | `0.0` | Clamped to `[0.0f, MaxArmor]` |
| **Health & Vitals** | `HealthRegenPerSecond` | `float` | `Range` (`"0,100,0.5,or_greater"`) | `0.0` | `0.0` | Finite `>= 0.0f` (`HP/s`) |
| **Health & Vitals** | `IsInvulnerable` | `bool` | Checkbox | `false` | `false` | When `true`, `ApplyDamage` leaves `CurrentHealth` unchanged |
| **Spatial & First-Person Rig** | `CrownHeightMeters` | `float` | `Range` (`"1.0,2.5,0.01"`) | `1.70` | `1.85` | Clamped to `[1.00f, 2.50f]` |
| **Spatial & First-Person Rig** | `StandingEyeHeightMeters` | `float` | `Range` (`"0.9,2.4,0.01"`) | `1.57` | `1.72` | Clamped to `[0.90f, CrownHeightMeters]` |
| **Spatial & First-Person Rig** | `CrouchEyeHeightMeters` | `float` | `Range` (`"0.5,1.8,0.01"`) | `1.02` | `1.14` | Clamped to `[0.50f, StandingEyeHeightMeters]` |
| **Spatial & First-Person Rig** | `CapsuleRadiusMeters` | `float` | `Range` (`"0.18,0.60,0.01"`) | `0.30` | `0.30` | Clamped `>= |CameraForwardOffset| + 0.08f` (near-plane wall margin) |
| **Spatial & First-Person Rig** | `StandingCapsuleHeightMeters` | `float` | `Range` (`"1.0,2.5,0.01"`) | `1.70` | `1.85` | Clamped `>= max(1.00f, 2.0f * CapsuleRadiusMeters)` |
| **Spatial & First-Person Rig** | `CrouchCapsuleHeightMeters` | `float` | `Range` (`"0.6,2.0,0.01"`) | `1.15` | `1.22` | Clamped to `[2.0f * CapsuleRadiusMeters, StandingCapsuleHeightMeters]` |
| **Spatial & First-Person Rig** | `StandingCameraForwardOffsetMeters` | `float` | `Range` (`"-0.30,0.00,0.01"`) | `-0.10` | `-0.10` | Clamped to `[-0.30f, 0.00f]` |
| **Spatial & First-Person Rig** | `CrouchCameraForwardOffsetMeters` | `float` | `Range` (`"-0.30,0.00,0.01"`) | `-0.14` | `-0.14` | Clamped to `[-0.30f, 0.00f]` |
| **Locomotion & Kinematics** | `WalkSpeedMetersPerSecond` | `float` | `Range` (`"0.5,15.0,0.1"`) | `4.0` | `4.0` | Finite `>= 0.0f` (`4.0f` fallback) |
| **Locomotion & Kinematics** | `SprintSpeedMetersPerSecond` | `float` | `Range` (`"0.5,20.0,0.1"`) | `6.5` | `6.5` | Finite `>= WalkSpeedMetersPerSecond` |
| **Locomotion & Kinematics** | `CrouchWalkSpeedMetersPerSecond` | `float` | `Range` (`"0.5,10.0,0.1"`) | `2.0` | `2.0` | Clamped to `[0.0f, WalkSpeedMetersPerSecond]` |
| **Locomotion & Kinematics** | `JumpVelocityMetersPerSecond` | `float` | `Range` (`"0.0,15.0,0.1"`) | `4.2` | `4.2` | Finite `>= 0.0f` (`4.2f` fallback) |
| **Locomotion & Kinematics** | `GravityScale` | `float` | `Range` (`"0.1,5.0,0.05"`) | `1.0` | `1.0` | Clamped to `[0.10f, 5.00f]` |

### 2. Godot Editor Inspector View & `.tres` Disk Format

```text
Godot 4.7 Inspector — FemaleCharacter.tres (Character)
┌──────────────────────────────────────────────────────────┐
│ ▼ Character                                              │
│   ▼ Identity & Metadata                                  │
│     Character Id             [ female_base             ] │
│     Display Name             [ Female                  ] │
│     Description              [ 1.70 m low-poly female… ] │
│     Variant                  [ Female                ▼ ] │
│   ▼ 3D Model & Presentation                              │
│     Model Scene              [ 🎬 MdlFemaleBase.glb  ▼ ] │
│     Model Resource Path      [ res://assets/models/… 📁] │
│     Portrait Model Scene     [ <empty>               ▼ ] │
│     Instanced Node Name      [ MdlFemaleBase           ] │
│   ▼ Health & Vitals                                      │
│     Max Health               [ ──────●────────── 100.0 ] │
│     Initial Health           [ ──────●────────── 100.0 ] │
│     Max Armor                [ ●────────────────   0.0 ] │
│     Initial Armor            [ ●────────────────   0.0 ] │
│     Health Regen Per Second  [ ●────────────────   0.0 ] │
│     Is Invulnerable          [ ☐ On                    ] │
│   ▼ Spatial & First-Person Rig                           │
│     Crown Height Meters      [ ────────●────────  1.70 ] │
│     Standing Eye Height      [ ───────●─────────  1.57 ] │
│     Crouch Eye Height        [ ────●────────────  1.02 ] │
│     Capsule Radius Meters    [ ───●─────────────  0.30 ] │
│     Standing Capsule Height  [ ────────●────────  1.70 ] │
│     Crouch Capsule Height    [ ─────●───────────  1.15 ] │
│   ▼ Locomotion & Kinematics                              │
│     Walk Speed (m/s)         [ ────●────────────   4.0 ] │
│     Sprint Speed (m/s)       [ ───────●─────────   6.5 ] │
│     Crouch Walk Speed (m/s)  [ ──●──────────────   2.0 ] │
│     Jump Velocity (m/s)      [ ────●────────────   4.2 ] │
│     Gravity Scale            [ ───●─────────────  1.00 ] │
└──────────────────────────────────────────────────────────┘
```

Persisted `.tres` format (`src/Runtime/Entities/Characters/FemaleCharacter.tres`):
```ini
[gd_resource type="Resource" script_class="Character" format=3]

[ext_resource type="Script" path="res://Entities/Characters/Character.cs" id="1_script"]
[ext_resource type="PackedScene" path="res://assets/models/MdlFemaleBase.glb" id="2_model"]

[resource]
script = ExtResource("1_script")
CharacterId = "female_base"
DisplayName = "Female"
Description = "1.70 m low-poly female humanoid showcase rig."
Variant = 0
ModelScene = ExtResource("2_model")
ModelResourcePath = "res://assets/models/MdlFemaleBase.glb"
InstancedNodeName = "MdlFemaleBase"
MaxHealth = 100.0
InitialHealth = 100.0
MaxArmor = 0.0
InitialArmor = 0.0
HealthRegenPerSecond = 0.0
IsInvulnerable = false
CrownHeightMeters = 1.7
StandingEyeHeightMeters = 1.57
CrouchEyeHeightMeters = 1.02
CapsuleRadiusMeters = 0.3
StandingCapsuleHeightMeters = 1.7
CrouchCapsuleHeightMeters = 1.15
StandingCameraForwardOffsetMeters = -0.1
CrouchCameraForwardOffsetMeters = -0.14
WalkSpeedMetersPerSecond = 4.0
SprintSpeedMetersPerSecond = 6.5
CrouchWalkSpeedMetersPerSecond = 2.0
JumpVelocityMetersPerSecond = 4.2
GravityScale = 1.0
```

Persisted catalog format (`src/Runtime/CharacterCatalog.tres`):
```ini
[gd_resource type="Resource" script_class="CharacterCatalog" format=3]

[ext_resource type="Script" path="res://Entities/Characters/CharacterCatalog.cs" id="1_catalog"]
[ext_resource type="Resource" path="res://Entities/Characters/FemaleCharacter.tres" id="2_female"]
[ext_resource type="Resource" path="res://Entities/Characters/MaleCharacter.tres" id="3_male"]

[resource]
script = ExtResource("1_catalog")
DefaultCharacter = ExtResource("2_female")
Characters = [ExtResource("2_female"), ExtResource("3_male")]
```

### 3. Resource-to-Runtime Data Flow & Archetype/Instance Separation

```mermaid
flowchart LR
    subgraph "Godot Inspector & Disk (.tres Assets)"
        FemaleTres["res://Entities/Characters/FemaleCharacter.tres (Character)"]
        MaleTres["res://Entities/Characters/MaleCharacter.tres (Character)"]
        CustomTres["res://Entities/Characters/<Custom>.tres (Character)"]
        Catalog["res://CharacterCatalog.tres (CharacterCatalog)"]
        FemaleTres --> Catalog
        MaleTres --> Catalog
        CustomTres -.->|"Add in Inspector"| Catalog
    end

    subgraph "Pure C# Domain (Scripts.Core — Zero Godot Dependency)"
        Spec["CharacterSpec (Immutable Sanitized Value Struct)"]
        Vitals["CharacterVitalsState (Per-Entity CurrentHealth / CurrentArmor / IsAlive)"]
    end

    subgraph "Runtime Services & Scene Controllers"
        Svc["ICharacterSelectionService (user://settings.cfg + Clearance Validator)"]
        Player["EntPlayerController (CharacterOverride | Service Active Spec)"]
        Menu["ScrPauseMenu ('Character: <DisplayName>')"]
        Portrait["UiCharacterPortrait (Optional PortraitModelScene | ModelScene)"]
    end

    Catalog -->|"Character.ToSpec()"| Spec
    Spec --> Svc
    Svc <-->|"CycleCharacter() / CharacterChanged"| Menu
    Svc -->|"Pre-Validated CharacterSpec"| Player
    Spec -->|"FromSpec()"| Vitals
    Vitals -->|"Owned Mutable Instance"| Player
    Svc -.->|"CharacterChanged"| Portrait
```

## 💻 Technical Details

### 1. Colocation, Namespace & Project Link Architecture (`doc/93 Resource Naming.md`)
- **Godot `Resource` Layer (`src/Runtime/Entities/Characters/`, compiled only by `Godot.NET.Sdk` in `src/Runtime/Runtime.csproj`):**
  - `src/Runtime/Entities/Characters/Character.cs` (`namespace Entities.Characters`)
  - `src/Runtime/Entities/Characters/CharacterCatalog.cs` (`namespace Entities.Characters`)
  - `src/Runtime/Entities/Characters/FemaleCharacter.tres`
  - `src/Runtime/Entities/Characters/MaleCharacter.tres`
  - `src/Runtime/CharacterCatalog.tres` (root-level configuration manifest parallel to `src/Runtime/FeatureConfig.tres`)
- **Pure C# Domain Layer (`src/Runtime/Scripts/Core/`, zero `using Godot;` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj`):**
  - `src/Runtime/Scripts/Core/CharacterSpec.cs` (`CharacterSpec` + `CharacterVitalsState`, with `CharacterSpec.DefaultFemale` and `CharacterSpec.DefaultMale` static presets matching `FemaleCharacter.tres` and `MaleCharacter.tres` for headless fallback when Godot's `ResourceLoader` is not initialized).
- **DI Service Layer (`src/Runtime/Core/Services/`, `#if GODOT`-guarded & linked into `src/Runtime.Tests/Runtime.Tests.csproj`):**
  - `src/Runtime/Core/Services/Contracts/ICharacterSelectionService.cs`
  - `src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs`

### 2. Godot 4.7 `[Tool] [GlobalClass]` `Character` Class Contract
Adheres strictly to repository C# coding standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` wrappers, XML docs, and `//Do nothing` empty branches):

```csharp
#nullable enable
using Godot;
using Scripts.Core;

namespace Entities.Characters
{
    /// <summary>
    /// Godot Inspector-editable character archetype resource persisted as a <c>.tres</c> file.
    /// Encapsulates identity, 3D model scene, health/armor vitals, spatial first-person rig bounds,
    /// and locomotion kinematics, converting cleanly into an immutable <see cref="CharacterSpec"/>.
    /// </summary>
    [Tool]
    [GlobalClass]
    public partial class Character : Resource
    {
        #region Properties

        private PackedScene? _modelScene;

        /// <summary>
        /// Gets or sets the unique stable identifier used for persistence and catalog lookup.
        /// </summary>
        [ExportGroup("Identity & Metadata")]
        [Export]
        public string CharacterId { get; set; } = CharacterSpec.DefaultFemaleId;

        /// <summary>
        /// Gets or sets the human-readable character name displayed in menus and UI widgets.
        /// </summary>
        [ExportGroup("Identity & Metadata")]
        [Export]
        public string DisplayName { get; set; } = FirstPersonKinematics.FemaleDisplayName;

        /// <summary>
        /// Gets or sets an optional editor description or character summary.
        /// </summary>
        [ExportGroup("Identity & Metadata")]
        [Export(PropertyHint.MultilineText)]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the base rig variant family associated with this character.
        /// </summary>
        [ExportGroup("Identity & Metadata")]
        [Export]
        public CharacterModelVariant Variant { get; set; } = CharacterModelVariant.Female;

        /// <summary>
        /// Gets or sets the 3D character rig <see cref="PackedScene"/> (<c>.glb</c> or <c>.tscn</c>),
        /// synchronizing <see cref="ModelResourcePath"/> automatically when assigned in the Godot Inspector.
        /// </summary>
        [ExportGroup("3D Model & Presentation")]
        [Export]
        public PackedScene? ModelScene
        {
            get
            {
                PackedScene? result = this._modelScene;
                return result;
            }
            set
            {
                this._modelScene = value;
                if (value != null && !string.IsNullOrWhiteSpace(value.ResourcePath))
                {
                    this.ModelResourcePath = value.ResourcePath;
                }
                else
                {
                    //Do nothing
                }
            }
        }

        /// <summary>
        /// Gets or sets the <c>res://</c> path to the 3D character model asset.
        /// </summary>
        [ExportGroup("3D Model & Presentation")]
        [Export(PropertyHint.File, "*.glb,*.tscn")]
        public string ModelResourcePath { get; set; } = FirstPersonKinematics.FemaleModelResourcePath;

        /// <summary>
        /// Gets or sets an optional dedicated 3D portrait bust scene for <c>UiCharacterPortrait</c>.
        /// Falls back to <see cref="ModelScene"/> when <c>null</c>.
        /// </summary>
        [ExportGroup("3D Model & Presentation")]
        [Export]
        public PackedScene? PortraitModelScene { get; set; }

        /// <summary>
        /// Gets or sets the child node name assigned when instancing the 3D rig under <c>EntPlayer</c>.
        /// </summary>
        [ExportGroup("3D Model & Presentation")]
        [Export]
        public string InstancedNodeName { get; set; } = FirstPersonKinematics.FemaleModelNodeName;

        /// <summary>
        /// Gets or sets the maximum health pool capacity (<c>&gt;= 1.0</c>).
        /// </summary>
        [ExportGroup("Health & Vitals")]
        [Export(PropertyHint.Range, "1.0,1000.0,1.0,or_greater")]
        public float MaxHealth { get; set; } = CharacterSpec.DefaultMaxHealth;

        /// <summary>
        /// Gets or sets the starting health on spawn, clamped to <c>[1.0, MaxHealth]</c>.
        /// </summary>
        [ExportGroup("Health & Vitals")]
        [Export(PropertyHint.Range, "1.0,1000.0,1.0,or_greater")]
        public float InitialHealth { get; set; } = CharacterSpec.DefaultMaxHealth;

        // ... MaxArmor, InitialArmor, HealthRegenPerSecond, IsInvulnerable,
        //     Spatial & First-Person Rig properties, and Locomotion & Kinematics properties ...

        #endregion Properties

        #region Methods

        #region ToSpec
        /// <summary>
        /// Projects this Godot <see cref="Character"/> resource into a sanitized, immutable pure-C# <see cref="CharacterSpec"/>.
        /// </summary>
        /// <returns>The validated <see cref="CharacterSpec"/> snapshot.</returns>
        public CharacterSpec ToSpec()
        {
            string resolvedModelPath = (this._modelScene != null && !string.IsNullOrWhiteSpace(this._modelScene.ResourcePath))
                ? this._modelScene.ResourcePath
                : this.ModelResourcePath;
            string? resolvedPortraitPath = (this.PortraitModelScene != null && !string.IsNullOrWhiteSpace(this.PortraitModelScene.ResourcePath))
                ? this.PortraitModelScene.ResourcePath
                : null;

            CharacterSpec result = CharacterSpec.CreateSanitized(
                this.CharacterId,
                this.DisplayName,
                this.Description,
                this.Variant,
                resolvedModelPath,
                resolvedPortraitPath,
                this.InstancedNodeName,
                this.MaxHealth,
                this.InitialHealth,
                this.MaxArmor,
                this.InitialArmor,
                this.HealthRegenPerSecond,
                this.IsInvulnerable,
                this.CrownHeightMeters,
                this.StandingEyeHeightMeters,
                this.CrouchEyeHeightMeters,
                this.CapsuleRadiusMeters,
                this.StandingCapsuleHeightMeters,
                this.CrouchCapsuleHeightMeters,
                this.StandingCameraForwardOffsetMeters,
                this.CrouchCameraForwardOffsetMeters,
                this.WalkSpeedMetersPerSecond,
                this.SprintSpeedMetersPerSecond,
                this.CrouchWalkSpeedMetersPerSecond,
                this.JumpVelocityMetersPerSecond,
                this.GravityScale);
            return result;
        }
        #endregion ToSpec

        #endregion Methods
    }
}
```

### 3. `user://settings.cfg` Persistence Migration & Zero-Texture Compliance
- **Backward-Compatible Settings Format (`user://settings.cfg`):**
  - Reads `[character] id` first (e.g., `"female_base"`, `"male_base"`, or custom `.tres` `CharacterId`).
  - If `[character] id` is absent, falls back to legacy `[character] variant` (`"Female"` -> `"female_base"`, `"Male"` -> `"male_base"`), ensuring existing local `user://settings.cfg` files from `v0.1.1` upgrade transparently without losing the user's selected character.
  - Writes both `id` and `variant` under `[character]` on interactive selection changes; skips file I/O and defaults to `CharacterCatalog.DefaultCharacter` (`FemaleCharacter.tres`) under `--headless` and scripted E2E probes.
- **Static E2E Audit Safety (`helpers/e2e/checks/check_r3_godot.py`):**
  - `FemaleCharacter.tres`, `MaleCharacter.tres`, `CharacterCatalog.tres`, `Character.cs`, and `CharacterCatalog.cs` reference only `Script` (`.cs`), `Resource` (`.tres`), and untextured `PackedScene` (`.glb`) resources—introducing **zero** `.png`/`.jpg`/`.ktx` files and **zero** `_FORBIDDEN_TEXTURE_REFS` tokens (`ImageTexture`, `CompressedTexture2D`, `ShaderMaterial`, `albedo_texture`, etc.).

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - Add `src/Runtime.Tests/CharacterResourceTests.cs`:
    - **Sanitization & Invariant Clamping:** Verifies `CharacterSpec.CreateSanitized(...)` across valid presets, `NaN` / `±Infinity` / negative health, `InitialHealth > MaxHealth`, `CrouchCapsuleHeight > StandingCapsuleHeight`, `CrouchEyeHeight > StandingEyeHeight`, overly small `CapsuleRadiusMeters` (enforcing near-plane wall clearance), blank `CharacterId`/`DisplayName`, and `ToRigProfile()` parity with `FirstPersonKinematics.GetCharacterRigProfile(...)`.
    - **`CharacterVitalsState` Transitions:** Verifies `FromSpec`, `ApplyDamage` (armor absorption or direct health reduction, `0.0f` floor, `IsAlive == false` at `0.0f`, `IsInvulnerable == true` no-op, negative/non-finite damage ignored), `Heal` (capped at `MaxHealth`, dead-state policy), `StepRegeneration`, and `TransferToSpec` across character swaps.
    - **On-Disk `.tres` Integrity Audit:** Parses `src/Runtime/Entities/Characters/FemaleCharacter.tres`, `src/Runtime/Entities/Characters/MaleCharacter.tres`, and `src/Runtime/CharacterCatalog.tres` directly from disk in `MSTest`, asserting `script_class="Character"` / `script_class="CharacterCatalog"`, valid `res://` `ExtResource` paths, matching baseline metric dimensions (`1.70 m` / `1.57 m` Female; `1.85 m` / `1.72 m` Male), `MaxHealth = 100.0`, and zero forbidden texture tokens.
  - Extend `src/Runtime.Tests/CoreServicesTests.cs` and `src/Runtime.Tests/PauseMenuTests.cs`:
    - Verifies `CharacterSelectionService` with 2-character default catalog and a 3-character custom catalog (`Female -> Male -> Heavy -> Female` cycling), legacy `variant="Male"` migration to `"male_base"`, pre-transition validator rejection (confirming `CurrentCharacter` does **not** mutate and **zero** out-of-order `CharacterChanged` / `VariantChanged` events fire on blocked swaps, verifying `[CRIT-02]` fix), and `PauseMenuState.FormatCharacterOptionLabel(string)` formatting `"Character: <DisplayName>"`.
- **Headless Godot Import, Build & Export (`helpers/build.bat`):**
  - Confirm `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` complete with `0` warnings and `0` errors.
  - Run `fgvm godot --headless --editor --quit` and confirm Godot registers global classes `Character` and `CharacterCatalog` in `.godot/global_script_class_cache.cfg`, imports `FemaleCharacter.tres`, `MaleCharacter.tres`, and `CharacterCatalog.tres` with `0` errors, and packages them cleanly into `bin/CI_Build/BodyFPS.exe`.
- **Automated 4-Tier E2E Runtime Verification (`helpers/e2e/run_e2e.py`):**
  - Confirm `audit_runtime_structure` (`check_r3_godot.py`) passes with `0` unauthorized textures and `0` runtime test-package leaks.
  - Extend `helpers/e2e/godot/e2e_probe.gd` to load `res://CharacterCatalog.tres`, verify `EntPlayerController.ActiveCharacter` and `EntPlayerController.Vitals` (`CurrentHealth == 100.0`, `MaxHealth == 100.0`, `IsAlive == true`), cycle characters through `ScrPauseMenu` (`FemaleCharacter.tres -> MaleCharacter.tres -> FemaleCharacter.tres`), verify same-frame eye/capsule/speed application, and verify startup fallback when overhead clearance blocks a taller character preset.

## ❓ Open Design Questions for Review
1. **`[GlobalClass]` Type Name (`Character` vs. `CharacterDefinition` / `CharacterProfile`):** Do you prefer naming the Godot `[GlobalClass]` `Resource` class literally **`Character`** (`script_class="Character"`, appearing as **`Character`** in Godot's *Create New -> Resource* dialog under `namespace Entities.Characters`, paired with pure-C# `Scripts.Core.CharacterSpec`), or **`CharacterDefinition`** (`script_class="CharacterDefinition"`) so the word `Character` is reserved in case an abstract actor base class is introduced later? *(Proposed default: **`Character`** per your request to introduce a character class persisted as a `.tres` file.)*
2. **Runtime Health Transfer Policy Across Pause-Menu Character Swaps:** When a player has taken damage (e.g., `60 / 100 HP`, `60%`) and switches in `ScrPauseMenu` to a character `.tres` with `MaxHealth = 150`, should `EntPlayerController.Vitals` **preserve the normalized health percentage** (`60% -> 90 / 150 HP`, proposed default so switching characters mid-session cannot be exploited as an instant full heal) or **reset to the target resource's `InitialHealth`** (`150 / 150 HP`)?
3. **Armor & Regeneration Scope in v1 Schema:** Are the optional **`MaxArmor` / `InitialArmor` / `HealthRegenPerSecond` / `IsInvulnerable`** fields welcome in the initial `Character` `.tres` Inspector group (`Health & Vitals`, all defaulting conservatively to `0.0` / `false`), or do you prefer keeping `Health & Vitals` strictly minimal (`MaxHealth` and `InitialHealth` only) for the initial milestone? *(Proposed default: include them with `0.0` / `false` defaults so `.tres` schema migrations are unnecessary when combat/damage mechanics land.)*
4. **Precedence Between `Character` `.tres` Speeds and `EntPlayerController` Inspector Exports:** Once movement speeds (`WalkSpeedMetersPerSecond`, `SprintSpeedMetersPerSecond`, `CrouchWalkSpeedMetersPerSecond`, `JumpVelocityMetersPerSecond`) live on each `Character` `.tres`, should `EntPlayerController` treat the active `Character` `.tres` as the **single authoritative source** (retaining controller-level scalar properties only as fallback defaults when no `Character` resource is bound), or keep optional per-instance multiplier overrides on `EntPlayer`? *(Proposed default: active `Character` `.tres` is authoritative.)*

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — `.NET 10` Solution Topology & Pure C# `Scripts.Core` Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Dual Female & Male Blender 5.3 Rig Workflow](../../30%20Asset%20Pipeline.md)
- [42 Game Services — `ServiceLocator`, `GameBootstrapper`, `IFeatureService` & `ICharacterSelectionService`](../../42%20Game%20Services.md)
- [43 Game Objects — `EntPlayer` (`CharacterBody3D`), `ScrPauseMenu` & `Lvl01Showcase`](../../43%20Game%20Objects.md)
- [50 Art Style — Zero-Texture Matte Clay Swatches](../../50%20Art%20Style.md)
- [71 Game Scene Setup — Composite Scene Tree & Capsule-vs-Near-Plane Clearance Math](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig.cs` / `FeatureConfig.tres` Custom Resource Precedent](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Feature Colocation, Role Prefixes & `doc/features/` Lifecycle](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Character Variant Specification: Runtime Character Model Selection (Female & Male Rigs)](../implemented/2026-12-07_CharacterModelSelection.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](../implemented/2026-12-05_JumpingAndCrouching.md)
- [Implemented Pause Menu Specification: Escape Modal Pause Menu (`Resume` & `Quit`)](../implemented/2026-12-06_EscapePauseMenu.md)
- [Implemented Locomotion Specification: First-Person Sprinting Locomotion](../implemented/2026-12-08_FirstPersonSprinting.md)
- [Reviewed HUD Specification: Corner Character Portrait HUD](./2026-12-08_CornerCharacterPortraitHud.md)
- [Runtime & Core Services Architectural Code Review (`[CRIT-01]`, `[CRIT-02]`, `[MAJ-01]`)](../implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md)
