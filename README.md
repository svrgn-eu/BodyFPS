# BodyFPS

[![CI](https://github.com/svrgn-eu/BodyFPS/actions/workflows/ci.yml/badge.svg)](https://github.com/svrgn-eu/BodyFPS/actions/workflows/ci.yml)
[![GitHub Pages](https://img.shields.io/badge/GitHub%20Pages-Live%20Showcase-4d9de0)](https://svrgn-eu.github.io/BodyFPS/)
[![Release](https://img.shields.io/github/v/release/svrgn-eu/BodyFPS?label=Release)](https://github.com/svrgn-eu/BodyFPS/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Engine: Godot 4.7.2-mono](https://img.shields.io/badge/Godot-4.7.2--stable--mono-478cbf)
![Runtime: .NET 10](https://img.shields.io/badge/.NET-10.0%20C%23-512bd4)

## What I Wanted to Achieve With This Demo

Most first-person games fake player presence using disembodied floating viewmodel arms—or hide the player character altogether—so looking straight down reveals empty air, missing legs, or a disconnected shadow. Yet naively mounting a camera at eye height inside a full 3D character head causes severe near-plane clipping through the inner skull, jaw, collar, chest, and nearby walls.

I built the **BodyFPS** demo as a focused **Godot 4.7.2 Mono + .NET 10 C#** technical capability showcase to solve and demonstrate **true, unclipped full-body first-person embodiment** from first principles:

1. **Inhabit One Continuous Full-Body Rig With Zero Camera Clipping:** Looking straight ahead (`0°`) gives an unobstructed eye-level horizon (`1.57 m` / `1.72 m`), while pitching down to `-85°` reveals your actual chest, shoulders, swinging arms, 5-finger hands, hips, legs, and grounded feet. A watertight Blender 5.3 neck-collar split configures `HeadMesh` to `ShadowCastingSetting.ShadowsOnly` while keeping `BodyMesh` visible and advancing `CameraPivot` (`Near = 0.04 m`) inside a `0.30 m`-radius physics capsule (`0.12 m–0.16 m` physical wall margin)—eliminating skull, collar, and wall clipping while still casting an unbroken **head-and-body shadow** onto the floor.
2. **Strip Away Visual Noise to Focus Purely on Spatial Presence & Scale:** By enforcing **zero 3D surface textures, zero shaders, and a single `20 m x 20 m` matte clay blockout room (`Lvl01Showcase`)** (`ADR-0001`, `ADR-0002`), every proportion, cast shadow, limb trajectory, and collision boundary can be judged honestly without texture or post-processing distractions.
3. **Synchronize Full-Body Stance Kinematics & Live Multi-Model Switching:** Couple directional walking (`4.0 m/s`), pure-forward sprinting (`6.5 m/s`, `80° -> 84°` FOV), dynamic crouching (`2.0 m/s`) beneath a `1.30 m` lintel with `ShapeCast3D` overhead stand-up locking, and grounded jumping (`4.2 m/s`) across 9 clearance-verified animations on a shared **51-bone** humanoid armature—and let evaluators switch live at runtime between `Female` (`1.70 m`, `4864` quads) and `Male` (`1.85 m`, `4552` quads) bodies via an isolated `OwnWorld3D` 360° 3D turntable (`ScrCharacterSelect`) that validates ceiling headroom before snapping eye height and capsule geometry on the exact same frame.
4. **Prove Clean, Headless-Testable C# Architecture in Godot 4:** Isolate 100% of simulation kinematics, N-model catalog math, user-settings clamping, modal navigation, and `F1`/`F3` telemetry formatting in a pure C# domain (`Scripts.Core`, zero `using Godot;` dependency) verified in `< 1 s` by `73` `MSTest` unit tests alongside a `Microsoft.Extensions.DependencyInjection` + `log4net` service container and a 4-tier automated Blender 5.3 + Godot 4.7 E2E suite.

---

## Live Preview & Portable Downloads

![BodyFPS Full-Body First-Person Showcase Loop](doc/media/showcase_hero_loop.webp)

* **Interactive Showcase Microsite:** [`https://svrgn-eu.github.io/BodyFPS/`](https://svrgn-eu.github.io/BodyFPS/)
* **Portable Desktop Releases (No `.NET 10` SDK Required):**
  * [Download Windows x64 (`BodyFPS_v1.0.0_win-x64.zip`)](https://github.com/svrgn-eu/BodyFPS/releases/latest)
  * [Download Linux x64 (`BodyFPS_v1.0.0_linux-x64.tar.gz`)](https://github.com/svrgn-eu/BodyFPS/releases/latest)
* **Browser / WebAssembly Note:** In-browser HTML5/WebAssembly execution is **not supported** by Godot `4.7.2-stable-mono` (`.NET 10` C#). Download the portable `Windows x64` or `Linux x64` builds above, or build from source.

---

## Capability Gallery

| Downward Full-Body Framing                                             | Real-Time Shadows Head & Body Grounding                                                   |
| ---------------------------------------------------------------------- | ----------------------------------------------------------------------------------------- |
| ![Downward Full-Body Framing](doc/media/shot_01_downward_fullbody.png) | ![Real-Time ShadowsOnly Grounding](doc/media/shot_02_shadow_grounding.png)                |
| **Crouch & Forward Sprint**                                            | **3D Turntable & `F3` Telemetry**                                                         |
| ![Crouch and Sprint](doc/media/shot_03_crouch_and_sprint.png)          | ![Character Preview and Telemetry](doc/media/shot_04_character_preview_and_telemetry.png) |

---

## Engineering Architecture

### Unclipped Full-Body Rig, DI Services & Pure C# Domain Boundary

```mermaid
flowchart LR
    subgraph PureCS["Scripts.Core (12 Pure C# Modules, Zero Godot Dependency)"]
        KIN["FirstPersonKinematics, LookAngles & HorizontalVelocity\nYaw/Pitch Clamp, Stance, Sprint & 9-Clip Selection"]
        CAT["CharacterCatalog, RigProfile & SelectionState\nN-Model Roster, 360° Turntable & Fixed Frustum"]
        UI_STATE["PlayerSettingsModel, PauseMenuState & ShowcaseOverlayState\nClamped Settings, 2-Level Modal Stack & F1/F3 Formatting"]
    end

    subgraph GodotRuntime["Godot 4.7.2 Scene & DI Layer (src/Runtime/)"]
        BOOT["ServiceLocator + GameBootstrapper (MS.Extensions.DI + log4net)\nILogService, IGameVersionService, ISettingsService,\nIFeatureService, IPauseService, ICharacterSelectionService"]
        PLAYER["EntPlayer (CharacterBody3D, Per-Instance Capsule R=0.30 m)\nCeilingCheck ShapeCast3D | CameraPivot Near=0.04 m"]
        RIG["MdlFemaleBase (1.70 m) / MdlMaleBase (1.85 m)\n51-Bone Skeleton3D | HeadMesh: ShadowsOnly | BodyMesh: On"]
        UI["UILayer (Default.tres Studio Slate, Zero UI Textures)\nUiCrosshair | UiShowcaseOverlay | ScrPauseMenu | ScrCharacterSelect"]
    end

    PureCS --> GodotRuntime
    BOOT --> PLAYER
    PLAYER --> RIG
    BOOT --> UI
```

### Camera-to-Capsule Spatial Clearance Contract

| Stance / Mode            | `CapsuleShape3D` `(R, H)`   | `CameraPivot` `(X, Y, Z)` (`Female` / `Male`) | Near Plane Front `Z` | Wall Safety Margin (`R - \|Z_near\|`) | `Camera3D.Fov`   | Active Clip(s)                                                 |
| ------------------------ | --------------------------- | --------------------------------------------- | -------------------- | ------------------------------------- | ---------------- | -------------------------------------------------------------- |
| **Standing Idle / Walk** | `(0.30 m, 1.70 / 1.85 m)`   | `(0.00, 1.570 / 1.720, -0.10)`                | `-0.14 m`            | `0.16 m`                              | `80.0°`          | `Idle`, `Walk`, `WalkBack`, `StrafeLeft/Right` (`4.0 m/s`)     |
| **Pure-Forward Sprint**  | `(0.30 m, 1.70 / 1.85 m)`   | `(0.00, 1.555 / 1.705, -0.12)`                | `-0.16 m`            | `0.14 m`                              | `84.0°`          | `Run` (`6.5 m/s`, `-8.5°` lean cleared)                        |
| **Crouched Idle / Walk** | `(0.30 m, 1.15 / 1.22 m)`   | `(0.00, 1.020 / 1.140, -0.14)`                | `-0.18 m`            | `0.12 m`                              | `80.0°`          | `CrouchIdle`, `CrouchWalk` (`2.0 m/s`, clears `1.30 m` lintel) |
| **Airborne Jump**        | Active stance `(0.30 m, H)` | Active stance `(0.00, Y, Z)`                  | `-0.14 .. -0.18 m`   | `>= 0.12 m`                           | `80.0° .. 84.0°` | `Jump` (`4.2 m/s` vertical impulse)                            |

* **Live 3D Character Selection (`ScrCharacterSelect`):** Opens a two-column `760x480` modal from `ScrPauseMenu` with an isolated `OwnWorld3D` (`TransparentBg`, `Msaa4X`, `WhenVisible`) 360° 3D turntable comparing `Female` (`1.70 m`) and `Male` (`1.85 m`) rigs at true relative scale (`PreviewCamera3D` fixed to `Y in [-0.05 m, 2.05 m]`, `HeadMesh` and `BodyMesh` both visible in `"Idle"`), validating overhead headroom via `ICharacterSelectionService.CanSelectProfile` before committing.
* **In-Game Onboarding & Telemetry (`UiShowcaseOverlay`):** Presents a first-launch expanded `F1` controls & thesis guide (collapsing to a single-line hint pill once dismissed via `ISettingsService`) and an `F3` live engineering telemetry readout (`Rig`, `HeadMesh: ShadowsOnly`, `Eye/FOV`, `Near/Cap`, `Velocity`, `Look`, `Anim`, `FPS`, `v1.0.0+1000`).
* **Strict Zero-3D-Texture & Zero-Addon Discipline (`ADR-0001`, `ADR-0002`):** Zero third-party Godot addons (`src/Runtime/addons/` is absent; no `PhantomCamera`, no `YATI`, and no `AutoBakeMap`), zero `ShaderMaterial` nodes, and zero 3D textures; `src/Runtime/assets/ui/IcnCrosshair.png` (`32x32`) is the sole `.png` inside `src/Runtime/`.

---

## Controls & Desktop Settings

| Action (`Core.InputActions`)           | Default Binding               | Behavior                                                                                                  |
| -------------------------------------- | ----------------------------- | --------------------------------------------------------------------------------------------------------- |
| `game_move_forward` / `game_move_back` | `W` / `S` or `Up` / `Down`    | Walk forward/backward (`4.0 m/s`, `Walk` / `WalkBack`) along horizontal look basis                        |
| `game_move_left` / `game_move_right`   | `A` / `D` or `Left` / `Right` | Strafe left/right (`4.0 m/s`, `StrafeLeft` / `StrafeRight`)                                               |
| `game_sprint`                          | `Shift`                       | Hold-to-sprint pure forward (`6.5 m/s`, `Run`, `80° -> 84°` FOV)                                          |
| `game_crouch`                          | `Ctrl` or `C`                 | Hold-to-crouch (`2.0 m/s`, `1.15 / 1.22 m` capsule, clears `1.30 m` lintel with overhead stand-up lock)   |
| `game_jump`                            | `Space`                       | Grounded jump (`4.2 m/s`, blocked when overhead standing clearance is obstructed)                         |
| Mouse Motion                           | Relative Mouse Delta          | Yaw (`[-π, π)`) and pitch (`[-85°, +85°]`), scaled by `0.20x–3.00x` Sensitivity & Invert-Y                |
| `ui_pause_menu_toggle`                 | `Escape`                      | Open/pop two-level modal stack (`Hidden <-> ScrPauseMenu <- ScrCharacterSelect`); auto-opens on `Alt-Tab` |
| `ui_showcase_help_toggle`              | `F1`                          | Expand/collapse `UiShowcaseOverlay` Controls Guide & Hint Pill                                            |
| `ui_showcase_telemetry_toggle`         | `F3`                          | Toggle `UiShowcaseOverlay` Live Technical Proof Telemetry Card                                            |
| `ui_fullscreen_toggle`                 | `F11` or `Alt+Enter`          | Toggle Windowed (`1280x720`) <-> Fullscreen (`user://settings.cfg` persistence)                           |

Inside **`ScrPauseMenu` (`Escape`)**, players can also adjust **Mouse Sensitivity (`0.20x–3.00x`)**, toggle **Invert Y-Axis**, switch **Windowed / Fullscreen**, open **`ScrCharacterSelect`**, **Reset Position** to `(0.0, 0.0, 3.5)`, or **Quit**.

---

## Quick Start (Build, Test & Package From Source)

### Prerequisites

* [.NET 10 SDK](https://dotnet.microsoft.com/) (`net10.0`)
* [`fgvm`](https://github.com/godotengine) with Godot `4.7.2-stable-mono` installed (required for running or exporting the Godot project)
* Python `3.11+` (required for E2E verification, public-hygiene audit, and release packaging scripts)
* Blender `5.3` (optional; required only when regenerating Tier-1 `.blend` masters and `.glb` character exports)

### Headless Build, Unit Tests & Static Audits (Cross-Platform)

```bash
# Clone the repository
git clone https://github.com/svrgn-eu/BodyFPS.git
cd BodyFPS

# Run all 73 headless MSTest unit tests (zero Godot runtime required)
dotnet test src/Runtime.sln -c Release --verbosity normal

# Build Debug (warnings treated as errors) and ExportRelease
dotnet build src/Runtime.sln -c Debug -warnaserror
dotnet build src/Runtime.sln -c ExportRelease

# Run public repository hygiene scan and Tier-2 static E2E verification
python helpers/release/verify_public_hygiene.py --strict-release
python -m helpers.e2e.run_e2e --mode full --tier 2 --public-ci --skip-renders --out-dir bin/e2e_public_ci
```

### Full Local Pipeline, E2E Suite & Portable Release Packaging

```powershell
# 5-step local Windows verification + binary export (bin/CI_Build/BodyFPS.exe)
.\helpers\build.bat

# Full 4-tier E2E suite (Blender 5.3 geometry/deformation + Godot 4.7.2 runtime physics & renders)
python -m helpers.e2e.run_e2e --mode full --tier all --out-dir bin/e2e_out

# Package portable Windows x64 (.zip) & Linux x64 (.tar.gz) archives + SHA256SUMS.txt
python helpers/release/package_release.py
```

---

## Repository Layout

* `src/` — Tier-2 Godot `4.7.2-stable-mono` + `.NET 10` workspace (`src/Runtime/`, parallel `src/Runtime.Tests/`, `src/Runtime.sln`, `src/.fgvm-version`, `src/nuget.config`)
* `res/` — Tier-1 authoring sources (`res/models/source/*.blend`, `res/models/FemaleBaseMesh.blend`, `res/models/MaleBaseMesh.blend`, `res/ui/IcnCrosshair.png`)
* `img/` — Read-only provenance archive (`img/Rigged Base Mesh/` Eliber **CC-BY 3.0** reference files)
* `helpers/` — Local build wrapper (`helpers/build.bat`), Blender 5.3 character builder (`helpers/blender/`), crosshair generator (`helpers/ui/`), 4-tier E2E suite (`helpers/e2e/`), and release/hygiene tools (`helpers/release/`)
* `doc/` — Numbered architecture docs (`10`–`93`), ADRs (`doc/adr/`), feature lifecycle specs (`doc/features/`), showcase media (`doc/media/`), and static GitHub Pages microsite (`doc/site/`)
* `.github/workflows/` — Public GitHub Actions pipelines (`ci.yml`, `pages.yml`, `release.yml`)

---

## Documentation Index (`doc/`)

### Architecture & Engineering Reference (`10` – `93`)

| Document                                                                                             | Scope                                                                                                                                                                |
| ---------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [`doc/10 Concept.md`](doc/10%20Concept.md)                                                           | Showcase goals, camera-to-body clipping elimination, room collision mechanics, and dual-rig integration                                                              |
| [`doc/20 Technical Concept.md`](doc/20%20Technical%20Concept.md)                                     | `.NET 10` / `Godot.NET.Sdk/4.7.2` solution topology, viewport configuration, coordinate contract, and 12-module `Scripts.Core` boundary                              |
| [`doc/21 Godot Plugins.md`](doc/21%20Godot%20Plugins.md)                                             | Zero-addon `src/Runtime/addons/` policy and pinned runtime/test NuGet dependency inventory                                                                           |
| [`doc/30 Asset Pipeline.md`](doc/30%20Asset%20Pipeline.md)                                           | Two-Tier asset isolation (`img/` vs. `res/` vs. `doc/media/` vs. `src/Runtime/assets/`), Blender 5.3 51-bone builder, and `.glb` export                              |
| [`doc/42 Game Services.md`](doc/42%20Game%20Services.md)                                             | `ServiceLocator`, `GameBootstrapper`, `ILogService`, `IGameVersionService`, `ISettingsService`, `IFeatureService`, `IPauseService`, and `ICharacterSelectionService` |
| [`doc/43 Game Objects.md`](doc/43%20Game%20Objects.md)                                               | `EntPlayer` rig/collider, `UiCrosshair`, `UiShowcaseOverlay`, `ScrPauseMenu`, `ScrCharacterSelect`, and `Lvl01Showcase` obstacles                                    |
| [`doc/50 Art Style.md`](doc/50%20Art%20Style.md)                                                     | Zero-texture 3D matte clay swatches (`MatFemaleClay`, `MatMaleClay`), shadow grounding, 3-point preview lighting, and `Default.tres` Studio Slate UI                 |
| [`doc/57 Key Bindings.md`](doc/57%20Key%20Bindings.md)                                               | All 11 centralized `InputActions` bindings, two-level `Escape` modal stack, focus-out auto-pause, and HUD input pass-through                                         |
| [`doc/71 Game Scene Setup.md`](doc/71%20Game%20Scene%20Setup.md)                                     | Composite `SysMainGameWindow` runtime scene tree, deterministic `_EnterTree`/`_Ready` sequence, and camera-vs-capsule clearance math                                 |
| [`doc/90 Development Flows.md`](doc/90%20Development%20Flows.md)                                     | Local build/test/packaging commands, asset & media regeneration, C# coding standards gate, and 4-tier E2E suite                                                      |
| [`doc/91 Feature Toggles.md`](doc/91%20Feature%20Toggles.md)                                         | All 12 `FeatureConfig.tres` / `IFeatureService` flags and `ISettingsService` release debug-tool gating                                                               |
| [`doc/92 Release and GitHub Sync Pipeline.md`](doc/92%20Release%20and%20GitHub%20Sync%20Pipeline.md) | Sequential dual-host CI/CD promotion (`GitLab -> Sanitized Public GitHub`), `export_public_tree.py` boundary, and GitHub Actions workflows                           |
| [`doc/93 Resource Naming.md`](doc/93%20Resource%20Naming.md)                                         | Feature-based colocation rules, C# namespace mapping, PascalCase role prefixes (`Sys`, `Lvl`, `Ent`, `Ui`, `Scr`, `Mdl`, `Icn`), and `doc/` conventions              |

### ADRs, Implemented `v1.0.0` Specifications & Post-`v1.0.0` Roadmap

* **Architecture Decision Records (`doc/adr/`):**
  * [`ADR-0001`](doc/adr/ADR-0001-3d-showcase-viewport-and-camera.md) — `1280x720` 3D viewport, native `Camera3D` eye-pivot rig (`ShadowsOnly` head), and Tier-1 Blender asset isolation
  * [`ADR-0002`](doc/adr/ADR-0002-2d-hud-crosshair-png-exception.md) — Scoped 2D HUD `IcnCrosshair.png` (`32x32`) exception preserving zero-texture 3D geometry
* **Implemented `v1.0.0` Specifications (`doc/features/implemented/`):**
  * [`2026-12-04_FullBodyFpsShowcase.md`](doc/features/implemented/2026-12-04_FullBodyFpsShowcase.md) — Baseline full-body FPS showcase (`R1`, `R2`, `R3`)
  * [`2026-12-04_CenterScreenCrosshair.md`](doc/features/implemented/2026-12-04_CenterScreenCrosshair.md) — Center-screen `32x32` half-crosshair HUD (`UiCrosshair`)
  * [`2026-12-05_JumpingAndCrouching.md`](doc/features/implemented/2026-12-05_JumpingAndCrouching.md) — First-person jumping, crouching, and dynamic `1.30 m` lintel clearance
  * [`2026-12-06_EscapePauseMenu.md`](doc/features/implemented/2026-12-06_EscapePauseMenu.md) — Escape modal Pause Menu (`ScrPauseMenu` & `IPauseService`)
  * [`2026-12-07_CharacterModelSelection.md`](doc/features/implemented/2026-12-07_CharacterModelSelection.md) — Runtime character model selection (`Female` & `Male` 51-bone rigs)
  * [`2026-12-08_FirstPersonSprinting.md`](doc/features/implemented/2026-12-08_FirstPersonSprinting.md) — Pure-forward sprinting (`6.5 m/s`, `84°` FOV, `Run`)
  * [`2026-12-08_GeneralArchitecture_CodeReviewResults.md`](doc/features/implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md) — Full runtime & services architectural review (`[CRIT/MAJ/MIN]` closed in `v1.0.0`)
  * [`2026-12-09_CharacterSelectionWithPreview.md`](doc/features/implemented/2026-12-09_CharacterSelectionWithPreview.md) — Data-driven N-model `CharacterCatalog` & live `OwnWorld3D` 3D preview turntable (`ScrCharacterSelect`)
  * [`2026-12-10_GitHubShowcaseReadiness.md`](doc/features/implemented/2026-12-10_GitHubShowcaseReadiness.md) — `v1.0.0` showcase readiness, `ISettingsService`, `F1`/`F3` onboarding & telemetry HUD, MIT licensing, and release automation
  * [`2026-12-10_FinalizeGitHubOwnerPlaceholder.md`](doc/features/implemented/2026-12-10_FinalizeGitHubOwnerPlaceholder.md) — Public `svrgn-eu/BodyFPS` GitHub repository & Pages coordinate finalization
* **Future Potential Roadmap (`doc/features/FuturePotential/` — Deferred `v1.1+` Proposals):**
  * [`2026-12-05_FirstPersonStagedWeapons.md`](doc/features/FuturePotential/2026-12-05_FirstPersonStagedWeapons.md) — Untextured full-body held weapons & multi-stage readiness postures
  * [`2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md`](doc/features/FuturePotential/2026-12-06_NaturalMeshAnimationsAndHandAugmentation.md) — Stationary turn-in-place stepping, spine-pitch coupling, and `TwoBoneIK3D` tactile hand bracing
  * [`2026-12-08_CornerCharacterPortraitHud.md`](doc/features/FuturePotential/2026-12-08_CornerCharacterPortraitHud.md) — Bottom-left live `OwnWorld3D` 3D alpha-cutout character portrait HUD
  * [`2026-12-08_PauseMenuBackgroundBlurAndDarken.md`](doc/features/FuturePotential/2026-12-08_PauseMenuBackgroundBlurAndDarken.md) — 2D screen-space frosted background blur & Studio Slate darkening while paused
  * [`2026-12-09_CharacterResourceDefinition.md`](doc/features/FuturePotential/2026-12-09_CharacterResourceDefinition.md) — Inspector-editable `.tres` `Character` resource schema & runtime vitals state
  * [`2026-12-09_FirstPersonImmersionActions.md`](doc/features/FuturePotential/2026-12-09_FirstPersonImmersionActions.md) — Upper-torso corner lean (`Q`/`E`), head free-look (`Alt`), obstacle mantling, and procedural 3D foley
* **Static GitHub Pages Microsite (`doc/site/`):**
  * [`doc/site/index.html`](doc/site/index.html) & [`doc/site/style.css`](doc/site/style.css) — Zero-dependency Studio Slate showcase landing page

---

## Contributing & Licensing

* **Contributing:** See [`CONTRIBUTING.md`](CONTRIBUTING.md) for architectural constraints, C# coding standards, and verification commands.
* **License:** Original source code, Godot scenes, tooling, and documentation are licensed under the **MIT License** — see [`LICENSE`](LICENSE).
* **Third-Party Attributions:** Character mesh adaptation provenance (**CC-BY 3.0**, **Eliber** — *Rigged Base Mesh*, BlendSwap #78150), Godot Engine (`4.7.2-stable-mono`), `.NET 10`, `Apache log4net`, and `Microsoft.Extensions.DependencyInjection` notices are documented in [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md).
