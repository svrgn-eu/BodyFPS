# GitHub Public Showcase Readiness, In-Game Onboarding & Release Packaging

* **Status:** Implemented
* **Created:** 2026-12-10
* **Updated:** 2026-12-11
* **Incorporates Companion Milestone:** [Multi-Model Character Selection & Live 3D Full-Body Preview (`CHR-SEL-1..8`)](./2026-12-09_CharacterSelectionWithPreview.md)
* **Requirements:** PUB-1 through PUB-10 (Critical Runtime & Focus-Loss Hardening + `ScrCharacterSelect` Live 3D Preview Integration, Centralized `ISettingsService` & Desktop Controls Polish, Zero-Texture `F1`/`F3` Showcase Onboarding & Technical Proof HUD, `v1.0.0` Feature-Lifecycle Freeze, MIT `LICENSE` & `THIRD_PARTY_NOTICES.md` IP Clearance, Sanitized Public Export Tree & Private-LAN Hygiene Gate, Production `win-x64`/`linux-x64` Portable Packaging, Reproducible `doc/media/` Visual Showcase Assets & `README.md` Overhaul, GitHub Actions CI/Releases & Static GitHub Pages Microsite)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)

## 📖 Overview
Define the complete product, runtime, legal, repository-hygiene, and release-engineering specification required to transform `BodyFPS` from an internal prototype (`v0.1.1+1000` hosted on the private LAN GitLab instance) into a self-explanatory, zero-friction, legally redistributable **public GitHub technical capability showcase (`v1.0.0`)**—shipping both a public GitHub repository (`https://github.com/<owner>/BodyFPS` + **GitHub Releases**) and a static **GitHub Pages** project showcase microsite (`https://<owner>.github.io/BodyFPS/`).

Empirical audit of the current repository baseline at commit `f0f0c0e` (`v0.1.1+1000`) identifies **six concrete showcase-readiness gaps** standing between the prototype and a public GitHub release:

1. **First-Impression Runtime Soft-Locks & Open Architectural Review Findings (`doc/features/implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md`):**
   - **Focus-Loss Input Soft-Lock (`[CRIT-03]`):** In `src/Runtime/Entities/Player/EntPlayerController.cs` (`_Notification`) and `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` (missing `_Notification`), pressing `Alt-Tab` to read `README.md` releases mouse capture (`Input.MouseModeEnum.Visible`) without opening `ScrPauseMenu` or handling mouse-click recapture. Clicking back into the unpaused window leaves WASD movement and mouse look unresponsive with a hidden crosshair until the evaluator guesses to press `Escape` twice.
   - **Variant Rejection & Shared-Resource Bugs (`[CRIT-01]`, `[CRIT-02]`, `[MAJ-01]`, `[MAJ-03]`):** Discarded startup `ApplyCharacterVariant(...)` return values, re-entrant `CharacterSelectionService.VariantChanged` multicast event ordering on low-ceiling rejection, non-local `CapsuleShape3D` sub-resource mutation in `src/Runtime/Entities/Player/EntPlayer.tscn`, and unscoped `ConfigureMeshShadows(this)` traversal remain unresolved.
   - **CLI Persistence Suppression & Test Race (`[MAJ-05]`, `[MAJ-06]`):** `CharacterSelectionService.IsInteractivePersistenceActive()` (`src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs`, `line 303`) disables settings persistence whenever `OS.GetCmdlineUserArgs().Length > 0`, and `Log4NetLogService` reconfigures global `log4net` state unsynchronized across parallel `MSTest` threads.
2. **Zero In-Game Onboarding, Controls Legend, Technical Proof Telemetry, or Desktop Settings:**
   - Launching `SysMainGameWindow.tscn` (`src/Runtime/project.godot`, `line 15`) drops a first-time visitor directly into captured mouse look inside `Lvl01Showcase.tscn` displaying only the `32x32` `UiCrosshair`. Nothing on screen communicates the showcase's core thesis (*pitch down to `-85°` to inspect the 51-bone body and `ShadowsOnly` full-body floor shadow; `Shift+W` sprint; `Ctrl`/`C` crouch under the `1.30 m` lintel; `Space` jump; `Escape` pause & `Female 1.70 m` / `Male 1.85 m` rig swap*).
   - `ScrPauseMenu.tscn` (`src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`, `lines 54–73`) exposes only `Resume`, `Character: Female/Male`, and `Quit`—lacking **Mouse Sensitivity**, **Invert Y-Axis**, **Fullscreen / Windowed (`F11` / `Alt+Enter`)**, **Reset Position**, and a visible **`IGameVersionService.FullVersion`** badge.
3. **Unconsolidated `doc/features/` Lifecycle State (`6` Implemented vs. `7` In-Review Proposals):**
   - Alongside `6` specs in `doc/features/implemented/`, `7` feature proposals and `1` code review currently reside in `doc/features/review/`. Publishing to GitHub without freezing the `v1.0.0` feature boundary and moving deferred `v1.1+` proposals to `doc/features/FuturePotential/` leaves documentation and runtime behavior ambiguous for external readers.
4. **Missing Open-Source `LICENSE`, Missing `THIRD_PARTY_NOTICES.md` & Unverified `./img/` Redistribution Rights:**
   - No `LICENSE` or `THIRD_PARTY_NOTICES.md` exists at the repository root. Without a `LICENSE` file, GitHub defaults the repository to restrictive *All Rights Reserved* copyright.
   - While `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` includes an explicit **CC-BY 3.0** license (`img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html` by **Eliber**), `8` sibling reference files in `./img/` (`Female Basemesh for sculpting - UPDATED.blend` and `7` `.jpg`/`.webp` proportion reference boards hashed in `helpers/e2e/config.py`, `lines 167–223`) carry **no license metadata confirming public redistribution permission**.
   - Two obsolete dated Blender snapshots—`FemaleBaseMesh.20161205.blend` (`807,422` bytes) and `FemaleBaseMesh.20261206.blend` (`790,762` bytes) under `res/models/`—remained tracked in Git (`1.60 MB` of redundant binary history).
5. **Private LAN & Workstation Path Leakage (`88` Matches Across `11` Tracked Files):**
   - `git grep` across tracked files revealed `88` references to private homelab infrastructure (private LAN FQDNs, RFC-1918 private LAN subnets/LXC topology, private NuGet registry URLs, and local workstation OneDrive vault paths): `66` in `AGENTS.md`, `18` across synced unrelated skills in `.agents/skills/` (because `.ai-skills` was set to wildcard `*`), and `1` each in `00 Copy_AI_Knowledge.bat` (`line 7`), `.gitlab-ci.yml` (`line 1`), `doc/21 Godot Plugins.md`, and `doc/90 Development Flows.md` (`line 5`).
6. **Platform Export Constraints (No Web/WASM in Godot 4.7 Mono), Unpolished Export Preset & Missing Visual Front Door:**
   - **Explicit Platform Capability Constraint:** **HTML5 / WebAssembly in-browser execution is not supported** in Godot `4.7.2-stable-mono` (`.NET 10` C#). Empirical inspection of `%APPDATA%\Godot\export_templates\4.7.2.stable.mono` confirms official Mono export templates exist only for Windows (`x86_64`, `x86_32`, `arm64`), Linux (`x86_64`, `x86_32`, `arm64`, `arm32`), macOS, Android, and iOS—zero Web/WASM templates exist.
   - `src/Runtime/export_presets.cfg` (`lines 24, 31`) currently sets `debug/export_console_script=1` (shipping a debug `BodyFPS.console.exe` launcher) and `application/modify_resources=false` (unbranded PE metadata), defines no Linux `x86_64` preset, includes zero showcase screenshots or demo animations for `README.md`, and defines zero `.github/workflows/` CI/Release/Pages pipelines.

## 🎯 Goals & Use Cases
- **Goal 1 (Zero-Defect First Impression & Desktop FPS Ergonomics):** Resolve all Critical and Major runtime review findings (`[CRIT-01..03]`, `[MAJ-01..06]`, `[MIN-01..03]`) and equip `ScrPauseMenu` + `ISettingsService` with expected PC showcase controls (Mouse Sensitivity, Invert-Y, `F11` Fullscreen toggle, Reset Spawn Position, and version footer) so `Alt-Tab`, low-ceiling rig swaps, and diverse desktop mouse setups work flawlessly on first launch.
- **Goal 2 (Self-Explanatory In-Game Showcase Onboarding & Technical Proof HUD):** Provide a zero-texture, `Default.tres`-styled `UiShowcaseOverlay` offering a concise **`F1` Controls & Showcase Guide** and an optional **`F3` Live Technical Telemetry Card** (displaying active rig metric stature, `HeadMesh = ShadowsOnly` status, `CameraPivot` eye coordinates & `0.04 m` near-plane clearance, capsule geometry, planar/vertical speed, pitch/yaw, FOV, active skeletal clip, and FPS) while preserving `100%` compliance with `ADR-0001`, `ADR-0002`, and `helpers/e2e/checks/check_r3_godot.py`.
- **Goal 3 (Public Open-Source Compliance & Zero Private-Infrastructure Leakage):** Ship a clear root `LICENSE`, complete `THIRD_PARTY_NOTICES.md` (**CC-BY 3.0** Eliber attribution + engine/NuGet notices), verified IP clearance across tracked binaries, pruned backup `.blend` clutter, and an automated `verify_public_hygiene.py` gate guaranteeing `0` private LAN IPs, private LAN hostnames, or local workstation paths reach `github.com`.
- **Goal 4 (High-Impact GitHub Front Door, Portable Desktop Releases & Static GitHub Pages Microsite):** Compensate for `.NET 10` Godot's native desktop-only runtime by pairing **instant above-the-fold visual proof** (automated `1280x720` looping demo media, `ScrCharacterSelect` 360° 3D turntable preview captures, & comparison screenshots in `README.md` plus a live static GitHub Pages microsite at `https://<owner>.github.io/BodyFPS/`) with **one-click portable `win-x64` and `linux-x64` downloads** on **GitHub Releases** backed by public GitHub Actions CI (`dotnet build` + `dotnet test`).
- **Use Case A (30-Second Visual Evaluation on GitHub & GitHub Pages Without Downloading):** A technical recruiter or fellow engineer visits `https://github.com/<owner>/BodyFPS` or `https://<owner>.github.io/BodyFPS/`. Within 30 seconds—without installing Godot or `.NET 10`—they see a crisp `1280x720` looping capture demonstrating horizon look -> `-80°` downward full-body stride -> real-time `ShadowsOnly` head-and-body ground shadow -> `1.30 m` crouch lintel pass -> live 360° 3D `ScrCharacterSelect` turntable swap between `Female (1.70 m)` and `Male (1.85 m)`, supported by an architectural clearance diagram and green GitHub Actions CI badge.
- **Use Case B (Zero-Install Portable Showcase Trial From GitHub Releases):** An evaluator downloads `BodyFPS_v1.0.0_win-x64.zip` from **GitHub Releases**, extracts it anywhere on Windows 10/11, and double-clicks `BodyFPS.exe` (no `.NET 10` SDK installation required, no stray `.console.exe` terminal window). On first launch, an expanded `F1` controls card highlights downward `-85°` body inspection, sprinting, crouching, jumping, and `Escape` character preview/switching (collapsing to a subtle single-line hint on subsequent launches once dismissed); pressing `F3` reveals live camera-clearance and rig telemetry; pressing `Alt-Tab` cleanly opens `ScrPauseMenu`.
- **Use Case C (Clean Open-Source Clone, Headless Test & Local Rebuild):** An external Godot C# developer clones the public GitHub repository and runs `dotnet test src/Runtime.sln -c Release`. Because `src/nuget.config` resolves exclusively from `https://api.nuget.org/v3/index.json` and `Scripts.Core` has zero Godot runtime dependency, all unit tests compile and pass immediately on Windows, Linux, or macOS.
- **Use Case D (Automated Dual-Host Publication From Maintainer Workspace):** Tagging `v1.0.0` runs the full verification gate (unit tests, 4-tier E2E, public hygiene scan, and `win-x64` / `linux-x64` packaging), syncs the sanitized public tree to `github.com`, publishes checksummed archives to **GitHub Releases**, and refreshes the static **GitHub Pages** showcase site.

## 👥 Target Audience / User Roles
- **GitHub Visitors, Technical Evaluators & Hiring Managers:** Assessing C# / `.NET 10` software architecture, full-body first-person camera/rig engineering, automated testing discipline, and interactive feel via `README.md`, GitHub Pages, and downloadable binaries.
- **Open-Source Godot 4 & C# Game Developers:** Studying or forking `BodyFPS` as a reference implementation for unclipped full-body FPV (`ShadowsOnly` head split + pure-C# kinematics + DI service architecture).
- **Repository Maintainer / Release Engineer:** Managing deterministic promotion from internal development (`gitlab2` LAN remote) to public GitHub without leaking private infrastructure context or unverified third-party files.

## ⚙️ Functional Requirements

- [x] **Requirement 1 (PUB-1 — Critical Runtime Stabilization, Code-Review Closure & `ScrCharacterSelect` Integration):** Resolve all open runtime defects in [`2026-12-08_GeneralArchitecture_CodeReviewResults.md`](./2026-12-08_GeneralArchitecture_CodeReviewResults.md) in concert with implementing [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) (`CHR-SEL-1` through `CHR-SEL-8`) prior to tagging `v1.0.0`:
  - **`CHR-SEL-1..8` + `[CRIT-01]`, `[CRIT-02]`, `[MAJ-01]`:** Ship the data-driven $N$-model `CharacterCatalog`, two-level `PauseModalView` stack (`Hidden -> PauseRoot -> CharacterSelect`), and two-column `760x480 px` `ScrCharacterSelect` modal with isolated `OwnWorld3D` (`300x340 px` `SubViewportContainer`) live 360° 3D `Idle` turntable preview—simultaneously enforcing startup `ApplyCharacterProfile` fallback to index-`0` `Female` (`[CRIT-01]`), pre-mutation `RegisterTransitionValidator` headroom checks (`[CRIT-02]`), and per-instance `CapsuleShape3D.Duplicate()` collider isolation (`[MAJ-01]`).
  - **`[CRIT-03]` Focus-Loss Auto-Pause & Click-to-Recapture:** Override `_Notification(int what)` in `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` to open `ScrPauseMenu` (`PauseModalView.PauseRoot`) automatically on `Node.NotificationApplicationFocusOut` when in `PauseModalView.Hidden` (preserving `PauseModalView.CharacterSelect` if already open), and allow primary left-click (`InputEventMouseButton`) recapture when `EntPlayer` runs standalone outside `SysMainGameWindow`.
  - **`[MAJ-03]` & `[MAJ-04]` Scene/Service Decoupling:** Scope `ConfigureMeshShadows(activeModel)` strictly to the instanced character model subtree, replace `HasAncestorMainWindow()` parent-name string walking with `IPauseService.HasModalCoordinator`, bind `ScrPauseMenuController` and `ScrCharacterSelectController` controls via `[Export]` references with missing-node warning logs, and gate `PauseService.SetTacticalPause` via `IFeatureService.IsCombatPauseEnabled` without unconditionally overwriting `Engine.TimeScale = 1.0`.
  - **`[MAJ-02]` & `[MAJ-06]` Event-Driven HUD & Thread-Safe Logging:** Drive `UiCrosshair` visibility via `IPauseService.PauseStateChanged` rather than per-frame dictionary lookups, guard `Log4NetLogService` repository initialization behind a static lock, convert `GodotAppender` to an `O(1)` fixed-capacity ring buffer, and add `[DoNotParallelize]` to `PauseMenuTests`.
  - **`[MIN-01]`..`[MIN-03]` Static Typing & Standards Polish:** Upgrade `HasExpansionHeadroom` `TestMove` to `maxCollisions: 4`, add `<Nullable>enable</Nullable>` to `src/Runtime/Runtime.csproj`, set `[gui] theme/custom="res://UI/Themes/Default.tres"` in `src/Runtime/project.godot`, and complete inner `#region <ConstructorName>` wrappers across all runtime and test constructors.

- [x] **Requirement 2 (PUB-2 — Centralized `ISettingsService` & Desktop Player Ergonomics):**
  - Introduce `ISettingsService` (`src/Runtime/Core/Services/Contracts/ISettingsService.cs`) and `SettingsService` (`src/Runtime/Core/Services/Implementations/SettingsService.cs`, registered in `GameBootstrapper.cs`) backed by pure C# `PlayerSettingsModel` (`src/Runtime/Scripts/Core/PlayerSettingsModel.cs`, zero `using Godot;`), consolidating all `user://settings.cfg` I/O across `FeatureService`, `CharacterSelectionService` (`[character] variant="<ProfileId>"`), `UiShowcaseOverlay`, `EntPlayerController`, and `SysMainGameWindow` (resolving `[MAJ-05]`).
  - Narrow CLI persistence suppression from `userArgs.Length > 0` to explicit automation flags (`--e2e`, `--no-persist`, `--headless`) so desktop shortcuts or launcher flags never silently break user settings persistence.
  - Persist and apply desktop showcase settings with finite-clamped pure-C# defaults:
    - `MouseSensitivityMultiplier` (`[0.20f, 3.00f]`, default `1.00f`, scaling `EntPlayerController.MouseSensitivityRadiansPerPixel`)
    - `InvertYAxis` (`bool`, default `false`, inverting vertical pitch mouse delta in `FirstPersonKinematics.StepLookAngles` / `EntPlayerController`)
    - `IsFullscreen` (`bool`, default `false` -> `1280x720` windowed; toggled via `InputActions.UiFullscreenToggle` / `ui_fullscreen_toggle` bound to `F11` and `Alt+Enter`, plus a Pause Menu toggle calling `DisplayServer.WindowSetMode`)
    - `ShowControlsHintOnStartup` (`bool`, default `true` on first interactive launch so the `F1` Guide starts expanded; persisted as `false` in `user://settings.cfg` once dismissed by pressing `F1` so subsequent launches show only a compact single-line hint pill, and completely hidden whenever `--e2e` is active)
  - Extend `ScrPauseMenu` (`src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` & `ScrPauseMenuController.cs`, where `CharacterButton` displays `"Character: <DisplayName>..."` and opens `ScrCharacterSelect`) with:
    1. **Mouse Sensitivity** slider/stepper (`0.20x – 3.00x`) & **Invert Look Y** toggle.
    2. **Window Mode** toggle (`Windowed 1280x720` <-> `Fullscreen`).
    3. **Reset Position** button returning `EntPlayer` deterministically to spawn `(0.0f, 0.0f, 3.5f)` facing `-Z` (`yaw = 0.0f`, `pitch = 0.0f`, `velocity = Vector3.Zero`, standing uncrouched) and resuming cleanly.
    4. **Version & Engine Footer Label** displaying `BodyFPS {IGameVersionService.FullVersion} • Godot 4.7.2 .NET 10` in muted Studio Slate typography.

- [x] **Requirement 3 (PUB-3 — Self-Explanatory `F1` Controls Card & `F3` Technical Capability Telemetry HUD):**
  - Register `InputActions.UiShowcaseHelpToggle` (`ui_showcase_help_toggle`, default `Key.F1`) and `InputActions.UiShowcaseTelemetryToggle` (`ui_showcase_telemetry_toggle`, default `Key.F3`) in `src/Runtime/project.godot` and `src/Runtime/Core/InputActions.cs`, gated by `IFeatureService.IsShowcaseOverlayEnabled` (`EnableShowcaseOverlay = true` in `src/Runtime/FeatureConfig.tres`).
  - Implement pure C# `ShowcaseOverlayState` and deterministic text/metric formatters in `src/Runtime/Scripts/Core/ShowcaseOverlayState.cs` (`namespace Scripts.Core`, zero `using Godot;`) mounted via `src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.tscn` (`UiShowcaseOverlay.cs`, `MouseFilter = Ignore`) under `SysMainGameWindow/UILayer`:
    - **`F1` Controls & Showcase Thesis Card (Top-Left, `20 px` margin):** Starts **expanded** on first interactive launch (`ShowControlsHintOnStartup == true`), summarizing *Full-Body First-Person Showcase* goals (*Look down `-85°` to inspect full 51-bone body & real-time head/body floor shadow*) and active bindings (`WASD` Walk `4.0 m/s`, `Shift+W` Sprint `6.5 m/s`, `Ctrl/C` Crouch `2.0 m/s`, `Space` Jump, `Esc` Pause / 3D Character Preview & Settings, `F1` Toggle Help, `F3` Live Telemetry, `F11` Fullscreen). Pressing `F1` collapses the card into a subtle single-line top-left pill (`"BodyFPS v1.0.0 — Press F1 for Controls • F3 for Telemetry"`) and persists `ShowControlsHintOnStartup = false` via `ISettingsService` for subsequent launches (pressing `F1` again re-expands it anytime).
    - **`F3` Live Technical Proof Telemetry Card (Top-Right, `20 px` margin, default `Hidden`):** Real-time architectural proof readout displaying:
      - `Rig`: Active `ProfileId` & stature (`Female (1.70 m, 4864 quads)` / `Male (1.85 m, 4552 quads)`)
      - `HeadMesh`: `ShadowsOnly (0 near-plane clip, full ground shadow)`
      - `CameraPivot`: Local `(X, Y, Z)` (`m`), `Near = 0.04 m`, active `FOV` (`80.0°`..`84.0°`), Yaw / Pitch (`°`)
      - `Collider`: `CapsuleShape3D` `R = 0.30 m`, active `H` (`m`), `OnFloor`, `CeilingBlocked`
      - `Kinematics`: Planar speed (`m/s`), Vertical `Vy` (`m/s`), Active `AnimationPlayer` clip & normalized phase
      - `Runtime`: `FPS`, `IGameVersionService.FullVersion`
    - **Zero-Texture & E2E Preservation:** Use **only** `PanelContainer`, `VBoxContainer`, `HBoxContainer`, `HSeparator`, and `Label` nodes styled via `src/Runtime/UI/Themes/Default.tres` (`0` `.png` files, `0` `ShaderMaterial` nodes) and automatically hide `UiShowcaseOverlay` (both expanded card and collapsed hint pill) whenever `PauseModalView != Hidden` (`ScrPauseMenu` or `ScrCharacterSelect` open) or `--e2e` is active unless explicitly queried by E2E overlay assertions.

- [x] **Requirement 4 (PUB-4 — `v1.0.0` Feature-Lifecycle Freeze & Version Alignment):**
  - Enforce Micro-PARA lifecycle closure across `doc/features/` before cutting `v1.0.0`:
    - Complete and move both [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) and `2026-12-10_GitHubShowcaseReadiness.md` to `doc/features/implemented/` with all checkboxes `[x]` verified by unit + E2E tests and indexed in `README.md` (archiving [`2026-12-08_GeneralArchitecture_CodeReviewResults.md`](./2026-12-08_GeneralArchitecture_CodeReviewResults.md) under `doc/features/implemented/` with closure links once all findings are verified).
    - Transition the `6` deferred `v1.1+` specifications from `doc/features/review/` (`PauseMenuBackgroundBlurAndDarken`, `CharacterResourceDefinition`, `CornerCharacterPortraitHud`, `NaturalMeshAnimationsAndHandAugmentation`, `FirstPersonImmersionActions`, `FirstPersonStagedWeapons`) to `doc/features/FuturePotential/` with `* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)` and remove `Code Review Prompt.txt` so `doc/features/ongoing/` and `doc/features/review/` are empty once [`doc/features/implemented/2026-12-10_FinalizeGitHubOwnerPlaceholder.md`](./2026-12-10_FinalizeGitHubOwnerPlaceholder.md) completes.
  - Bump canonical semantic version from `0.1.1` to `1.0.0` across `src/Runtime/project.godot` (`config/version="1.0.0"`), `src/Runtime/Runtime.csproj` (`<Version>1.0.0</Version>`), and `src/Runtime/Core/Services/Implementations/GameVersionService.cs` (`DefaultVersion = "1.0.0"`).

- [x] **Requirement 5 (PUB-5 — MIT `LICENSE`, `THIRD_PARTY_NOTICES.md` & Reference Asset IP Clearance):**
  - Add root `LICENSE` publishing original `BodyFPS` C# source code, Godot scenes/resources, Python/PowerShell tooling, static site assets, and documentation under the **MIT License**.
  - Add root `THIRD_PARTY_NOTICES.md` consolidating all mandatory legal attributions for both repository clones and packaged binary distributions:
    1. **Eliber — *Rigged Base Mesh* (BlendSwap #78150):** Full **Creative Commons Attribution 3.0 (`CC-BY 3.0`)** attribution (`http://creativecommons.org/licenses/by/3.0/`), enumerating exact adaptations performed by `helpers/blender/adapt_eliber_female_base.py` (`1.70 m` metric scaling, `+Y` orientation, featureless mannequin facial plane, `HeadMesh`/`BodyMesh` collar split, normalized humanoid weights, and untextured clay material).
    2. **Rigged Character Source Provenance:** Explicit license and authorship record for `res/models/source/BaseMesh_Female_4864_Rigged.blend`, `res/models/source/BaseMesh_Male_4552_Rigged.blend`, `MdlFemaleBase.glb`, and `MdlMaleBase.glb`.
    3. **Engine & Runtime Libraries:** Godot Engine `4.7.2-stable-mono` (`MIT`), `.NET 10` Runtime (`MIT`), `Apache log4net 3.4.0` (`Apache-2.0`), and `Microsoft.Extensions.DependencyInjection 10.0.10` (`MIT`).
  - **Public Export Exclusion of Unlicensed `./img/` Reference Boards:** Keep the full `11`-file `./img/` reference archive intact on internal GitLab while excluding the `8` unlicensed non-Eliber reference files (`Female Basemesh for sculpting - UPDATED.blend` and `7` `.jpg`/`.webp` reference boards) from the sanitized public GitHub export branch (retaining `img/Rigged Base Mesh/` **CC-BY 3.0** provenance files), and update `helpers/e2e/tiers/tier2_boundaries.py` to support `--public-ci` mode so SHA-256 checks validate all present `./img/` files without failing when internal-only reference boards are omitted on public mirrors.
  - **Prune Redundant `.blend` Snapshots:** Remove tracked dated backups `FemaleBaseMesh.20161205.blend` (`807 KB`) and `FemaleBaseMesh.20261206.blend` (`790 KB`) from `res/models/` Git tracking (`-1.60 MB`), retaining only canonical `res/models/source/*.blend`, `res/models/FemaleBaseMesh.blend`, and `res/models/MaleBaseMesh.blend`.

- [x] **Requirement 6 (PUB-6 — Sanitized Public Export Tree & Private-LAN Hygiene Gate `verify_public_hygiene.py`):**
  - Preserve full Obsidian Vault context on internal GitLab while exporting a **sanitized public tree** to `github.com`:
    - Narrow `.ai-skills` from `*` to an explicit Godot/C# whitelist (`csharp-standards-audit`, `feature-spec-lifecycle`, `gamedev-asset-pipeline`, `godot-code-review`) on internal GitLab, and strip internal Vault/CI files (`AGENTS.md`, `.agents/`, `.ai-domains`, `.ai-skills`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`) plus the `8` unlicensed `./img/` reference boards when assembling the public GitHub branch (`helpers/release/export_public_tree.py` invoked by GitLab `github-sync`), replacing `AGENTS.md` with a clean, LAN-free `CONTRIBUTING.md` documenting C# coding standards, architecture rules, and test workflows.
    - Replace private CI runner hostname mentions in `doc/21 Godot Plugins.md` and `doc/90 Development Flows.md` with generic CI runner terminology.
  - Create `helpers/release/verify_public_hygiene.py` (stdlib Python 3, zero external packages) enforced on the exported public tree in GitLab `github-sync` and on every push/PR in GitHub Actions `ci.yml`, failing with non-zero exit status if any public tracked file contains:
    - Private domain/subnet patterns: private LAN domain suffixes, RFC-1918 private LAN IPv4 subnets, local workstation vault path prefixes, and private registry or access-token assignment patterns
    - Accidental secrets, internal Vault files, or backup artifacts: `AGENTS.md`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`, `*.blend1`, `*.blend2`, `export_credentials.cfg`, `.env`, `secrets.yaml`
    - Missing mandatory root governance files: `README.md`, `LICENSE` (MIT), `THIRD_PARTY_NOTICES.md`, `CONTRIBUTING.md`

- [x] **Requirement 7 (PUB-7 — Production Desktop Export Presets & Portable Release Packaging):**
  - Harden `src/Runtime/export_presets.cfg`:
    - **`[preset.0]` `"Windows Desktop"` (`x86_64`):** Set `debug/export_console_script=0` (eliminating `BodyFPS.console.exe` from public release drops), enable PE metadata stamping (`application/file_version="1.0.0.0"`, `application/product_version="1.0.0.0"`, `application/product_name="BodyFPS"`, `application/file_description="BodyFPS — Full-Body First-Person Godot 4.7 C# Showcase"`), and verify `include_filter="*.config"` ships `log4net.config` cleanly.
    - **`[preset.1]` `"Linux"` (`x86_64`):** Configure `"Linux"` (`platform="Linux"`, `binary_format/architecture="x86_64"`, `debug/export_console_script=0`, `include_filter="*.config"`, `export_path="../../bin/CI_Build_Linux/BodyFPS.x86_64"`) utilizing the pre-installed `linux_release.x86_64` template in `4.7.2.stable.mono`.
  - Add `helpers/release/package_release.py` to build, smoke-test (`BodyFPS.exe --headless --quit-after 5` asserting exit code `0` and `0` Godot `ERROR:` / `SCRIPT ERROR:` lines), and package deterministic flat-root archives:
    - `bin/release/BodyFPS_v<SemVer>_win-x64.zip` (`BodyFPS.exe`, `BodyFPS.pck`, `data_Runtime_windows_x86_64/`, `README.md`, `LICENSE`, `THIRD_PARTY_NOTICES.md` at archive root)
    - `bin/release/BodyFPS_v<SemVer>_linux-x64.tar.gz` (`BodyFPS.x86_64` with executable bit `0755`, `BodyFPS.pck`, `data_Runtime_linuxbsd_x86_64/`, `README.md`, `LICENSE`, `THIRD_PARTY_NOTICES.md`)
    - `bin/release/SHA256SUMS.txt`

- [x] **Requirement 8 (PUB-8 — Reproducible `doc/media/` Showcase Captures & Portfolio `README.md` Front Door):**
  - Create `helpers/release/capture_showcase_media.py` driving Godot `4.7.2-stable-mono` (`--windowed --resolution 1280x720 --fixed-fps 60`) to capture deterministic showcase visuals into `doc/media/` (**strictly outside `src/Runtime/`** so `check_r3_godot.py` zero-texture runtime enforcement passes untouched, and **strictly outside `./img/`** so `IMG_BASELINE_MANIFEST` remains immutable):
    - `doc/media/showcase_hero_loop.webp` (animated `1280x720` showcase reel showing horizon framing -> `-80°` downward full-body walk & `6.5 m/s` sprint -> real-time `ShadowsOnly` full-body floor shadow -> `BlockCrouchLintel` crouch traversal -> live `ScrCharacterSelect` 360° 3D turntable swap between `Female 1.70 m` and `Male 1.85 m`)
    - `doc/media/shot_01_downward_fullbody.png` (`-75°` downward full-body stride & hands/legs/feet framing)
    - `doc/media/shot_02_shadow_grounding.png` (angled `DirectionalLight3D` shadow proving `ShadowsOnly` `HeadMesh` continuity)
    - `doc/media/shot_03_crouch_and_sprint.png` (`1.30 m` lintel crouch & `84°` FOV forward sprint)
    - `doc/media/shot_04_character_preview_and_telemetry.png` (`ScrCharacterSelect` live `OwnWorld3D` 3D full-body turntable & `F3` technical proof telemetry)
  - Restructure `README.md` for immediate GitHub visitor comprehension:
    1. **Title, Badges & One-Sentence Thesis:** Engine (`Godot 4.7.2-mono`), Runtime (`.NET 10 / C#`), CI status, MIT License, GitHub Pages live link, and latest release badge.
    2. **Hero Animated Preview & Download Callout:** Embedded `doc/media/showcase_hero_loop.webp` + direct links to **GitHub Releases (`Windows x64` & `Linux x64` Portable Downloads)** and the **GitHub Pages Showcase Site (`https://<owner>.github.io/BodyFPS/`)** + explicit note that browser WebAssembly execution is unsupported by Godot 4.7 `.NET 10`.
    3. **Engineering Deep-Dive Summary:** Concise Mermaid diagram of the unclipped full-body camera rig (`CameraPivot` + `Near = 0.04 m` + `HeadMesh: ShadowsOnly` + `CapsuleShape3D` wall-margin guarantee) and the pure-C# `Scripts.Core` vs. Godot scene boundary.
    4. **4-Shot Capability Gallery, Controls Table, Reproducible Build/Test Commands & Complete `doc/` Architecture Index.**

- [x] **Requirement 9 (PUB-9 — GitHub Actions CI/Release/Pages Workflows, Sanitized `github-sync` & Static GitHub Pages Microsite):**
  - Add `.github/workflows/ci.yml` triggered on `push` and `pull_request` to `main`:
    - Runs on `ubuntu-latest` and `windows-latest` using `actions/setup-dotnet@v4` (`10.0.x`).
    - Executes `python helpers/release/verify_public_hygiene.py --strict-release`, `python -c` doc/link verification (`check_r1_concept`), `dotnet build src/Runtime.sln -c Debug -warnaserror`, and `dotnet test src/Runtime.sln -c Release --logger trx` (`0` private runner dependencies because `src/nuget.config` uses `NuGet.org`).
  - Configure Dual-Host Release Delivery:
    - Extend `.gitlab-ci.yml` with a gated `github-sync` stage on `main` / `v*` tags executing `helpers/release/export_public_tree.py` + `helpers/release/verify_public_hygiene.py` (using masked GitHub sync variables after `run-unit-tests` and `build-windows` pass) and add `.github/workflows/release.yml` publishing verified `BodyFPS_v<SemVer>_win-x64.zip`, `BodyFPS_v<SemVer>_linux-x64.tar.gz`, and `SHA256SUMS.txt` to **GitHub Releases** on `v*.*.*` tags via `softprops/action-gh-release` or `gh release create`.
  - Add static **GitHub Pages** showcase microsite (`doc/site/index.html` + `doc/site/style.css` deployed automatically via `.github/workflows/pages.yml` -> `actions/upload-pages-artifact` + `actions/deploy-pages` to `https://<owner>.github.io/BodyFPS/`):
    - Pure static HTML5/CSS3 (zero npm/bundler dependencies, zero external trackers, Studio Slate matte theme matching `Default.tres`) showcasing the hero animation, 4-shot visual breakdown (including the `ScrCharacterSelect` 3D turntable vs. `ShadowsOnly` FPV view), camera-clearance SVG diagram, controls reference, links to `doc/` specifications, and direct **Download for Windows / Linux** buttons pointing to `releases/latest`.

- [x] **Requirement 10 (PUB-10 — Explicit Out-of-Scope Boundaries & Standards Preservation):**
  - **Explicitly Out of Scope:**
    - **In-Browser HTML5 / WebAssembly Export:** Not supported by Godot `4.7.2-stable-mono` (`.NET 10` C#).
    - **Storefront DRM, Obfuscar IL Obfuscation, or WiX `.msi` System Service Installers:** `BodyFPS` is an open-source technical showcase distributed as a clean, inspectable source repository plus portable zero-install `.zip` / `.tar.gz` desktop archives.
    - **3D Surface Textures, Skyboxes, or Unauthorized Runtime 2D `.png` Assets:** `ADR-0001` and `ADR-0002` remain strictly enforced (`IcnCrosshair.png` remains the sole `.png` inside `src/Runtime/`); all `README.md` / GitHub Pages screenshots reside exclusively under `doc/media/`.
    - **Additional Gameplay Levels:** `Lvl01Showcase.tscn` remains the single showcase arena.
  - **Coding Standards Preservation:** All new and refactored C# files under `src/Runtime/` and `src/Runtime.Tests/` must strictly enforce `#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` wrappers (including inner constructor regions), XML documentation comments, and `//Do nothing` empty branches.

## 🎨 UI/UX Design & Interactions

### 1. Public GitHub Visitor & Evaluator Journey

```mermaid
flowchart LR
    V["Visitor Lands on GitHub Repo\nor GitHub Pages URL"] --> HERO["30s Visual Proof:\n1280x720 Hero Loop + Clearance Diagram\nin README.md / GitHub Pages"]
    HERO --> PATH_A["Path A: Instant Playable Trial\nDownload BodyFPS_v1.0.0_win-x64.zip\nfrom GitHub Releases"]
    HERO --> PATH_B["Path B: Code & Architecture Audit\ngit clone + dotnet test src/Runtime.sln"]

    PATH_A --> LAUNCH["Launch BodyFPS.exe\n(Zero Console Window, 1280x720)"]
    LAUNCH --> ONBOARD["F1 Controls & Thesis Card\nLook -85 deg Down -> Full Body + Shadow"]
    ONBOARD --> TELEM["F3 Live Engineering Telemetry\nShadowsOnly Head | Near 0.04m | Rig Swap"]
    ONBOARD --> PAUSE["Esc / Alt-Tab Auto-Pause\nRig Toggle | Sensitivity | F11 Fullscreen | Reset"]

    PATH_B --> CI["GitHub Actions Green Badge\nHygiene Gate + Build + MSTest Suite"]
```

### 2. In-Game Showcase Overlay (`UiShowcaseOverlay`) & Enhanced `ScrPauseMenu` Wireframes

Both overlays reside inside `SysMainGameWindow/UILayer` (`CanvasLayer`, `layer = 10`) and use **only** `src/Runtime/UI/Themes/Default.tres` `StyleBoxFlat` panel and typography variations (`0` textures, `0` shaders):

```text
+--------------------------------------------------------------------------------------------------+
| [F1: Showcase Guide]                                                 [F3: Technical Telemetry]   |
| +----------------------------------------+         +-------------------------------------------+ |
| | BODYFPS — FULL-BODY FPV SHOWCASE       |         | Rig      : Female (1.70 m | 4864 quads)   | |
| | Pitch down (-85°) to inspect torso,    |         | HeadMesh : ShadowsOnly (0 clip, +shadow)  | |
| | arms, hands, legs & full ground shadow |         | Eye / FOV: (0.00, 1.57, -0.10)m | 80.0°   | |
| | -------------------------------------- |         | Near / R : 0.04 m near | 0.30x1.70 m cap  | |
| | WASD : Walk (4.0 m/s)                  |         | Velocity : 4.00 m/s XZ | +0.00 m/s Y      | |
| | Shift: Sprint Forward (6.5 m/s)        |         | Look     : Yaw +12.4°  | Pitch -64.0°     | |
| | Ctrl : Crouch (1.30 m Lintel)          |         | Anim     : Walk (phase 0.42 | 1.00x)      | |
| | Space: Jump                            |         | Runtime  : 60 FPS | v1.0.0+1000           | |
| | Esc  : Pause / Rig / Mouse / Display   |         +-------------------------------------------+ |
| | F1   : Hide Guide   F3 : Telemetry     |                                                       |
| +----------------------------------------+                                                       |
|                                                                                                  |
|                                                |_   (32x32 UiCrosshair at optical center)        |
|                                                                                                  |
+--------------------------------------------------------------------------------------------------+
```

When `Escape` is pressed (or OS focus is lost via `Alt-Tab`), `UiCrosshair` and `UiShowcaseOverlay` hide while `ScrPauseMenu` (`PauseModalView.PauseRoot`) presents centered controls:
- **`Resume`** (`Escape` / `Enter`)
- **`Character: Female...`** -> opens two-column `760x480 px` **`ScrCharacterSelect`** (`PauseModalView.CharacterSelect`) with live `300x340 px` `OwnWorld3D` 360° 3D `Idle` turntable preview (`CHR-SEL-4..5`)
- **`Display: Windowed (1280x720)`** <-> **`Display: Fullscreen`** (`F11`)
- **`Mouse Sensitivity: 1.00x`** (`[-]` / slider / `[+]`) & **`Invert Y-Axis: Off`**
- **`Reset Position`** (returns `EntPlayer` to `(0.0, 0.0, 3.5)` facing `-Z`)
- **`Quit`**
- Footer: `BodyFPS v1.0.0+1000 • Godot 4.7.2 (.NET 10)`

### 3. Phased Execution Roadmap to `v1.0.0` Public Launch

| Phase | Milestone Focus | Key Deliverables | Exit Verification Gate |
|---|---|---|---|
| **Phase 1** | **Runtime Hardening, `ISettingsService` & `ScrCharacterSelect` 3D Preview** | Close `[CRIT-01..03]`, `[MAJ-01..06]`, `[MIN-01..03]`; implement `CHR-SEL-1..8` (`CharacterCatalog`, `ScrCharacterSelect` live 3D turntable) + `ISettingsService` (`PlayerSettingsModel`) | `dotnet build -warnaserror` (`0` warnings), `dotnet test` (`100%` pass), `check_r3_godot.py` `0` texture leaks, focus-loss & 3D preview E2E verification |
| **Phase 2** | **In-Game Showcase UX (`F1`/`F3` & Pause Ergonomics)** | `ShowcaseOverlayState`, `UiShowcaseOverlay` (first-launch expanded `F1` Guide + persisted dismissal + `F3` Telemetry), `F11` Fullscreen, Sensitivity, Invert-Y, Reset Position, Version footer | `check_r3_godot.py` confirms `0` unauthorized textures/shaders; `MSTest` + E2E Tier 1–4 pass |
| **Phase 3** | **Lifecycle Freeze, MIT Licensing & Sanitized Public Export** | Move `6` deferred `review/` specs to `FuturePotential/`; add MIT `LICENSE`, `THIRD_PARTY_NOTICES.md`, & `CONTRIBUTING.md`; prune `.20161205`/`.20261206.blend`; add `export_public_tree.py` & `verify_public_hygiene.py` | `verify_public_hygiene.py --strict-release` reports `0` LAN/Vault/path leaks and `0` unlicensed `img/` leaks; `check_r1_concept.py` reports `0` broken links |
| **Phase 4** | **Showcase Media, `README.md` & Static GitHub Pages Site** | Run `capture_showcase_media.py` -> `doc/media/`; upgrade `README.md`; author static `doc/site/index.html` + `style.css` | Visual review of `1280x720` captures (including `ScrCharacterSelect` turntable); `check_r1_concept.py` validates every link |
| **Phase 5** | **Portable Packaging, GitHub CI/Pages & `v1.0.0` Tag Launch** | Harden `export_presets.cfg` (`win-x64` + `linux-x64`, `export_console_script=0`); add `package_release.py` + `.github/workflows/{ci,release,pages}.yml`; push `v1.0.0` | Clean-folder extraction smoke test of `BodyFPS_v1.0.0_win-x64.zip`; green GitHub Actions CI + live GitHub Release & `https://<owner>.github.io/BodyFPS/` |

### 4. Finalized `v1.0.0` Disposition Matrix for Sibling In-Review Specifications (`doc/features/review/`)

| Existing `doc/features/review/` Document | Finalized `v1.0.0` Disposition | Action at `v1.0.0` Freeze (`PUB-4`) |
|---|---|---|
| [`2026-12-08_GeneralArchitecture_CodeReviewResults.md`](./2026-12-08_GeneralArchitecture_CodeReviewResults.md) | **Included in `v1.0.0` (`PUB-1` + `CHR-SEL-3/6`)** | Close all `[CRIT]`, `[MAJ]`, `[MIN]` findings and archive under `doc/features/implemented/` |
| [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) | **Included in `v1.0.0` (`PUB-1` / Phase 1)** | Implement `CHR-SEL-1..8` (`CharacterCatalog` + `ScrCharacterSelect` live 3D turntable) and move to `doc/features/implemented/` |
| [`2026-12-08_PauseMenuBackgroundBlurAndDarken.md`](../FuturePotential/2026-12-08_PauseMenuBackgroundBlurAndDarken.md) | **Deferred to `v1.1+`** | Move to `doc/features/FuturePotential/` (avoids 2D `ShaderMaterial` exception for `v1.0.0`) |
| [`2026-12-09_CharacterResourceDefinition.md`](../FuturePotential/2026-12-09_CharacterResourceDefinition.md) | **Deferred to `v1.1+`** | Move to `doc/features/FuturePotential/` (`CharacterCatalog` string `ProfileId`s remain forward-compatible) |
| [`2026-12-08_CornerCharacterPortraitHud.md`](../FuturePotential/2026-12-08_CornerCharacterPortraitHud.md) | **Deferred to `v1.1+`** | Move to `doc/features/FuturePotential/` |
| [`2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md`](../FuturePotential/2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md) | **Deferred to `v1.1+`** | Move to `doc/features/FuturePotential/` |
| [`2026-12-09_FirstPersonImmersionActions.md`](../FuturePotential/2026-12-09_FirstPersonImmersionActions.md) | **Deferred to `v1.1+`** | Move to `doc/features/FuturePotential/` |
| [`2026-12-05_FirstPersonStagedWeapons.md`](../FuturePotential/2026-12-05_FirstPersonStagedWeapons.md) | **Deferred to `v1.2+`** | Move to `doc/features/FuturePotential/` |

## 💻 Technical Details

### 1. Pure C# Settings & Showcase Overlay Domain Models (`src/Runtime/Scripts/Core/`)
Add two zero-Godot domain modules under `src/Runtime/Scripts/Core/` (`namespace Scripts.Core`, linked into `src/Runtime.Tests/Runtime.Tests.csproj` via `<Compile Include=... />`):

- **`PlayerSettingsModel.cs`:**
  - Constants: `DefaultMouseSensitivity = 1.00f`, `MinMouseSensitivity = 0.20f`, `MaxMouseSensitivity = 3.00f`, `MouseSensitivityStep = 0.05f`.
  - Pure sanitizers: `ClampMouseSensitivity(float rawMultiplier)` (guarding `float.IsFinite`), `ComputeEffectiveRadiansPerPixel(float baseRadiansPerPixel, float multiplier)`, `ApplyPitchInversion(float mouseDeltaY, bool invertY)`, and `IsAutomationCommandLine(IReadOnlyList<string>? args)` matching explicit flags (`--e2e`, `--no-persist`, `--headless`) rather than arbitrary user arguments.
- **`ShowcaseOverlayState.cs`:**
  - Immutable `ShowcaseTelemetrySnapshot` value struct (`VariantDisplayName`, `CrownHeightMeters`, `PolygonCount`, `IsHeadShadowsOnly`, `EyeX`, `EyeY`, `EyeZ`, `NearClipMeters`, `FovDegrees`, `CapsuleRadiusMeters`, `CapsuleHeightMeters`, `IsOnFloor`, `HasCeilingObstruction`, `PlanarSpeedMetersPerSecond`, `VerticalSpeedMetersPerSecond`, `YawDegrees`, `PitchDegrees`, `ActiveAnimationName`, `NormalizedAnimationPhase`, `FramesPerSecond`, `FullVersion`).
  - State controller tracking `IsHelpVisible` (`F1`), `IsTelemetryVisible` (`F3`), `IsPaused`, and `IsOverlayFeatureEnabled`, plus deterministic `FormatTelemetryText(in ShowcaseTelemetrySnapshot snapshot)` returning allocation-bounded display lines tested headlessly under `MSTest`.

```csharp
#nullable enable
using System;

namespace Scripts.Core
{
    /// <summary>
    /// Pure C# sanitizer and evaluator for persisted desktop player showcase settings.
    /// </summary>
    public sealed class PlayerSettingsModel
    {
        #region Properties

        /// <summary>
        /// Default mouse sensitivity multiplier.
        /// </summary>
        public const float DefaultMouseSensitivity = 1.00f;

        /// <summary>
        /// Minimum allowed mouse sensitivity multiplier.
        /// </summary>
        public const float MinMouseSensitivity = 0.20f;

        /// <summary>
        /// Maximum allowed mouse sensitivity multiplier.
        /// </summary>
        public const float MaxMouseSensitivity = 3.00f;

        /// <summary>
        /// Gets the clamped mouse sensitivity multiplier in <c>[0.20, 3.00]</c>.
        /// </summary>
        public float MouseSensitivityMultiplier { get; private set; }

        /// <summary>
        /// Gets a value indicating whether vertical mouse look pitch is inverted.
        /// </summary>
        public bool InvertYAxis { get; private set; }

        /// <summary>
        /// Gets a value indicating whether fullscreen window mode is active.
        /// </summary>
        public bool IsFullscreen { get; private set; }

        #endregion Properties

        #region Construction

        #region PlayerSettingsModel
        /// <summary>
        /// Initializes a new instance of the <see cref="PlayerSettingsModel"/> class.
        /// </summary>
        /// <param name="mouseSensitivityMultiplier">Initial mouse sensitivity multiplier.</param>
        /// <param name="invertYAxis">Whether vertical pitch input is inverted.</param>
        /// <param name="isFullscreen">Whether fullscreen display mode is enabled.</param>
        public PlayerSettingsModel(
            float mouseSensitivityMultiplier = PlayerSettingsModel.DefaultMouseSensitivity,
            bool invertYAxis = false,
            bool isFullscreen = false)
        {
            this.MouseSensitivityMultiplier = PlayerSettingsModel.ClampMouseSensitivity(mouseSensitivityMultiplier);
            this.InvertYAxis = invertYAxis;
            this.IsFullscreen = isFullscreen;
        }
        #endregion PlayerSettingsModel

        #endregion Construction

        #region Methods

        #region ClampMouseSensitivity
        /// <summary>
        /// Clamps a candidate mouse sensitivity multiplier to <c>[0.20, 3.00]</c>, falling back to <c>1.00</c> for non-finite values.
        /// </summary>
        /// <param name="candidate">Candidate multiplier value.</param>
        /// <returns>A finite sensitivity multiplier within valid bounds.</returns>
        public static float ClampMouseSensitivity(float candidate)
        {
            float result = PlayerSettingsModel.DefaultMouseSensitivity;

            if (float.IsFinite(candidate))
            {
                result = Math.Clamp(
                    candidate,
                    PlayerSettingsModel.MinMouseSensitivity,
                    PlayerSettingsModel.MaxMouseSensitivity);
            }
            else
            {
                //Do nothing
            }

            return result;
        }
        #endregion ClampMouseSensitivity

        #endregion Methods
    }
}
```

### 2. Scene Hierarchy & DI Service Integration (`src/Runtime/`)
- **DI Composition (`src/Runtime/Core/Services/GameBootstrapper.cs`):**
  - Register `ISettingsService` -> `SettingsService` as a singleton injected into `FeatureService`, `CharacterSelectionService`, `EntPlayerController`, `ScrPauseMenuController`, and `SysMainGameWindow`.
- **Composite Root Scene (`src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`):**
  ```text
  SysMainGameWindow (Node3D — SysMainGameWindow.cs, ProcessMode = Always)
  ├── Lvl01Showcase (Node3D — process_mode = Pausable)
  │   └── EntPlayer (CharacterBody3D — EntPlayerController.cs)
  └── UILayer (CanvasLayer — layer = 10, process_mode = Always)
      ├── UiCrosshair (Control — event-driven visibility via IPauseService)
      ├── UiShowcaseOverlay (Control — F1 Controls Card + F3 Technical Proof HUD, MouseFilter = Ignore)
      ├── ScrPauseMenu (Control — Resume, Character..., Window Mode, Sensitivity, Invert-Y, Reset Pos, Quit, v1.0.0 footer)
      └── ScrCharacterSelect (Control — 760x480 N-Model Roster + 300x340 OwnWorld3D 3D Turntable Preview)
  ```
- **Centralized Input Actions (`src/Runtime/Core/InputActions.cs` & `src/Runtime/project.godot`):**
  - `UiShowcaseHelpToggle` (`"ui_showcase_help_toggle"`, `Key.F1`)
  - `UiShowcaseTelemetryToggle` (`"ui_showcase_telemetry_toggle"`, `Key.F3`)
  - `UiFullscreenToggle` (`"ui_fullscreen_toggle"`, `Key.F11` and `Alt + Key.Enter`)

### 3. Public Hygiene Scanner, Media Generator & Release Packager (`helpers/release/`)
Isolate all public release automation under `helpers/release/` using Python 3 standard library modules (`pathlib`, `re`, `hashlib`, `zipfile`, `tarfile`, `subprocess`, `json`) so both local Windows workstations and CI runners execute identical logic:
- **`helpers/release/export_public_tree.py` & `helpers/release/verify_public_hygiene.py`:**
  1. `export_public_tree.py` stages a clean public export directory from `HEAD` omitting internal Obsidian Vault/CI artifacts (`AGENTS.md`, `.agents/`, `.ai-domains`, `.ai-skills`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`) and the `8` unlicensed non-Eliber `./img/` reference files while ensuring `CONTRIBUTING.md`, `LICENSE` (MIT), and `THIRD_PARTY_NOTICES.md` are present at root.
  2. `verify_public_hygiene.py` scans the public tree against regex denylists for private LAN FQDNs, RFC-1918 LAN IPv4 addresses, hardcoded local workstation vault paths, credential tokens, internal Vault filenames (`AGENTS.md`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`), and backup extensions (`.blend1`, `.pyc`, `.tmp`).
  3. Verifies root `LICENSE`, `THIRD_PARTY_NOTICES.md`, `CONTRIBUTING.md`, and `README.md` exist and are non-empty, confirms `THIRD_PARTY_NOTICES.md` includes `CC-BY 3.0` and `Eliber`, and asserts `doc/features/ongoing/` and `doc/features/review/` are empty when invoked with `--strict-release`.
- **`helpers/release/capture_showcase_media.py`:**
  - Launches `fgvm godot` with `--windowed --resolution 1280x720 --fixed-fps 60` and a dedicated showcase camera/pose capture script writing PNG stills and an animated WebP sequence into `doc/media/`, asserting non-blank pixel variance (`stddev >= 5.0`) and `0` Godot console errors.
- **`helpers/release/package_release.py`:**
  - Reads `src/.fgvm-version` (`4.7.2-stable-mono`) and `config/version` from `src/Runtime/project.godot`.
  - Compiles `dotnet build src/Runtime.sln -c ExportRelease`, exports `"Windows Desktop"` and `"Linux"` presets, executes the 5-frame headless binary boot probe on the host platform, removes any accidental `.pdb` or `.console.exe` artifacts, bundles `README.md`, `LICENSE`, and `THIRD_PARTY_NOTICES.md` at the archive root, and writes `SHA256SUMS.txt`.

### 4. Dual-Host GitLab -> GitHub Synchronization & GitHub Workflows (`.github/workflows/`)
- **Source-of-Truth Topology:** Preserves the repository's established dual-hosting standard (`gitlab2` internal primary remote -> one-way `github-sync` promotion to `https://github.com/<owner>/BodyFPS.git` on green `main` and `v*` tags) while ensuring the pushed GitHub tree is 100% self-contained for public GitHub Actions:
  - `.github/workflows/ci.yml`: Runs `verify_public_hygiene.py`, `dotnet build src/Runtime.sln -c Debug -warnaserror`, and `dotnet test src/Runtime.sln -c Release` on `windows-latest` and `ubuntu-latest`.
  - `.github/workflows/release.yml`: On `v*.*.*` tag push (or manual `workflow_dispatch`), packages/attaches `BodyFPS_v<SemVer>_win-x64.zip`, `BodyFPS_v<SemVer>_linux-x64.tar.gz`, and `SHA256SUMS.txt` to **GitHub Releases**.
  - `.github/workflows/pages.yml`: Publishes `doc/site/` + `doc/media/` automatically on `main` pushes to **GitHub Pages** (`https://<owner>.github.io/BodyFPS/`).

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - Add `PlayerSettingsModelTests.cs` verifying sensitivity clamping (`[0.20f, 3.00f]`), `NaN`/`±Infinity` fallback to `1.00f`, Y-axis pitch inversion parity, and `--e2e` / `--no-persist` CLI flag detection (confirming unrelated user args no longer disable persistence).
  - Add `ShowcaseOverlayStateTests.cs` verifying `F1` / `F3` independent toggling, automatic suppression during modal pause (`IsPaused == true`) and disabled `IFeatureService.IsShowcaseOverlayEnabled`, and deterministic formatting of `ShowcaseTelemetrySnapshot` across `Female` (`1.70 m`) and `Male` (`1.85 m`) profiles.
  - Extend `CoreServicesTests.cs` and `PauseMenuTests.cs` (`[DoNotParallelize]`) with regression tests for:
    - `[CRIT-02]` rejected `Female -> Male` swap validator ordering (confirming `0` stale `Male` events fire when headroom validator returns `false`).
    - `[MAJ-05]` `ISettingsService` round-trip INI section preservation across `[character]`, `[controls]`, `[display]`, and `[debug]`.
    - `[MAJ-06]` concurrent `Log4NetLogService` / `GodotAppender` `O(1)` circular ring-buffer wraparound past `64` entries.
- **Public Hygiene, License & Documentation Integrity Gate:**
  - Execute `python helpers/release/verify_public_hygiene.py --strict-release` and verify `0` private LAN/hostname/path matches, valid `LICENSE` & `THIRD_PARTY_NOTICES.md`, and `0` tracked `.blend1` or dated `.blend` backup files.
  - Execute `helpers/e2e/checks/check_r1_concept.py` and `helpers/e2e/checks/check_r3_godot.py` confirming `0` broken Markdown links across `README.md` and `doc/**/*.md`, `0` texture files added under `src/Runtime/`, and `0` forbidden `ShaderMaterial` / texture references.
- **Portable Binary Clean-Extraction Smoke Test & 4-Tier E2E Suite:**
  - Run `python helpers/release/package_release.py`, extract `BodyFPS_v1.0.0_win-x64.zip` into an isolated temporary folder outside the Git workspace, verify `BodyFPS.exe`, `BodyFPS.pck`, `data_Runtime_windows_x86_64/`, `README.md`, `LICENSE`, and `THIRD_PARTY_NOTICES.md` exist at root (with `0` `BodyFPS.console.exe` files), and run `BodyFPS.exe --headless --quit-after 5` asserting exit code `0`.
  - Run the full 4-tier E2E harness (`python -m helpers.e2e.run_e2e --mode full --tier all --out-dir bin/e2e_out`) including new probe assertions for `NotificationApplicationFocusOut` auto-pause, `ScrCharacterSelect` live 3D `OwnWorld3D` turntable preview & commit/cancel flow (`CharacterSelectionPreviewTests.cs`), `Reset Position` teleportation to `(0.0, 0.0, 3.5)`, and `F1`/`F3` overlay toggling.

## ✅ Resolved Architectural Decisions (2026-12-10)
1. **MIT Open-Source License + `THIRD_PARTY_NOTICES.md`:** **Approved.** Publish original `BodyFPS` code, scenes, resources, tooling, and documentation under the **MIT License** (`LICENSE`), paired with root `THIRD_PARTY_NOTICES.md` preserving **CC-BY 3.0** attribution to **Eliber** (`Lowpolymesh_Eliber.blend`, BlendSwap #78150) alongside Godot Engine `4.7.2-stable-mono` (`MIT`), `.NET 10` (`MIT`), `Apache log4net 3.4.0` (`Apache-2.0`), and `Microsoft.Extensions.DependencyInjection 10.0.10` (`MIT`).
2. **`v1.0.0` Scope Incorporates `Multi-Model Character Selection & Live 3D Full-Body Preview` (`CHR-SEL-1..8`):** **Approved.** `v1.0.0` ships the hardened full-body locomotion baseline (`PUB-1..10` + `[CRIT/MAJ/MIN]` closure from `2026-12-08_GeneralArchitecture_CodeReviewResults.md`) **together with** [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) (`CharacterCatalog` + `ScrCharacterSelect` live `OwnWorld3D` 360° 3D turntable preview), while moving the remaining `6` unimplemented feature proposals (`PauseMenuBackgroundBlurAndDarken`, `CharacterResourceDefinition`, `CornerCharacterPortraitHud`, `NaturalMeshAnimationsAndHandAugmentation`, `FirstPersonImmersionActions`, `FirstPersonStagedWeapons`) to `doc/features/FuturePotential/` for `v1.1+`.
3. **Sanitized Public GitHub Export Tree (`export_public_tree.py` + `verify_public_hygiene.py`):** **Approved.** Retain full Obsidian Vault context (`AGENTS.md`, `.agents/`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`) and the complete `./img/` archive on internal GitLab, while stripping internal Vault/LAN files and the `8` unlicensed non-Eliber `./img/` reference boards during automated `github-sync` export to `github.com` (replacing `AGENTS.md` on the public branch with a clean, LAN-free `CONTRIBUTING.md`).
4. **Dual Public Presence — GitHub Repository/Releases + Static GitHub Pages Microsite:** **Approved.** Publish both the overhauled `README.md` + **GitHub Releases** (`win-x64` & `linux-x64` portable archives) and the zero-dependency static **GitHub Pages** showcase site (`doc/site/index.html` + `doc/site/style.css` + `doc/media/*`) deployed via `.github/workflows/pages.yml` to `https://<owner>.github.io/BodyFPS/`.
5. **First-Launch Expanded `F1` Showcase Guide With Persisted Dismissal:** **Approved.** `UiShowcaseOverlay`'s `F1` Controls & Showcase Thesis card starts **expanded** on first interactive desktop launch (`ShowControlsHintOnStartup = true`), collapses to a subtle single-line top-left hint pill (`"BodyFPS v1.0.0 — Press F1 for Controls • F3 for Telemetry"`) and persists `ShowControlsHintOnStartup = false` in `user://settings.cfg` once dismissed via `F1`, and remains completely hidden under `--e2e`.

## 🔗 Related Resources
- [Repository Root README (`README.md`)](../../../README.md)
- Internal GitLab CI/CD Pipeline (`.gitlab-ci.yml`, omitted from sanitized public GitHub export)
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — `.NET 10` Solution Topology & Pure C# Boundary](../../20%20Technical%20Concept.md)
- [21 Godot Plugins — Zero-Addon Policy & NuGet Dependency Inventory](../../21%20Godot%20Plugins.md)
- [30 Asset Pipeline — Two-Tier Blender 5.3 & UI Asset Isolation](../../30%20Asset%20Pipeline.md)
- [42 Game Services — `ServiceLocator`, `GameBootstrapper`, `ILogService` & `IFeatureService`](../../42%20Game%20Services.md)
- [43 Game Objects — `EntPlayer` Camera, Capsule & `Lvl01Showcase` Obstacles](../../43%20Game%20Objects.md)
- [50 Art Style — Zero-Texture Matte Architectural Clay Aesthetic](../../50%20Art%20Style.md)
- [57 Key Bindings — Centralized `InputActions` Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — `SysMainGameWindow` Hierarchy & Near-Plane Clearance](../../71%20Game%20Scene%20Setup.md)
- [90 Development Flows — Local Build, 4-Tier E2E Harness & CI/CD](../../90%20Development%20Flows.md)
- [91 Feature Toggles — `FeatureConfig.tres` & `user://settings.cfg`](../../91%20Feature%20Toggles.md)
- [92 Release & Dual-Host CI/CD Pipeline (GitLab -> GitHub)](../../92%20Release%20and%20GitHub%20Sync%20Pipeline.md)
- [93 Resource Naming — Mandatory PascalCase Role Prefixes](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Baseline Specification: Full-Body First-Person Showcase](../implemented/2026-12-04_FullBodyFpsShowcase.md)
- [Implemented HUD Specification: Center-Screen Crosshair](../implemented/2026-12-04_CenterScreenCrosshair.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](../implemented/2026-12-05_JumpingAndCrouching.md)
- [Implemented UI Specification: Modal Escape Pause Menu](../implemented/2026-12-06_EscapePauseMenu.md)
- [Implemented Character Variant Specification: Runtime Character Model Selection](../implemented/2026-12-07_CharacterModelSelection.md)
- [Implemented Locomotion Specification: First-Person Sprinting](../implemented/2026-12-08_FirstPersonSprinting.md)
- [Runtime & Core Services Architectural Code Review (`[CRIT-01..03]`, `[MAJ-01..06]`)](./2026-12-08_GeneralArchitecture_CodeReviewResults.md)
- [Proposed UI Specification: Pause Menu Frosted Background Blur & Darkening](../FuturePotential/2026-12-08_PauseMenuBackgroundBlurAndDarken.md)
- [Approved Companion UI Specification (`v1.0.0` Included): Multi-Model Character Selection & Live 3D Preview](./2026-12-09_CharacterSelectionWithPreview.md)
- [Proposed Data Specification: Data-Driven Character Resource Class](../FuturePotential/2026-12-09_CharacterResourceDefinition.md)
- [Proposed HUD Specification: Corner Character Portrait HUD](../FuturePotential/2026-12-08_CornerCharacterPortraitHud.md)
- [Proposed Animation Specification: Natural Mesh Animations and Hand Augmentation](../FuturePotential/2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md)
- [Proposed Immersion Specification: First-Person Embodied Immersion Actions](../FuturePotential/2026-12-09_FirstPersonImmersionActions.md)
- [Proposed Equipment Specification: First-Person Held Weapons & Staged Readiness Hold](../FuturePotential/2026-12-05_FirstPersonStagedWeapons.md)
