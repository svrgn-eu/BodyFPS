# 20 Technical Concept — BodyFPS

* **Target Engine:** Godot `4.7.2-stable-mono` (`Forward Plus` clustered 3D renderer)
* **Runtime & SDK:** `.NET 10` (`net10.0`, `Godot.NET.Sdk/4.7.2`, `#nullable enable`)
* **Related Decisions:** [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)

---

## 1. Engine, SDK & Two-Tier Solution Topology

`BodyFPS` enforces a strict Two-Tier repository layout separating offline authoring pipelines and documentation at the repository root from the Godot `.NET 10` workspace under `src/`:

* **Pinned Engine Binary (`src/.fgvm-version`):** `4.7.2-stable-mono` managed via `fgvm` for deterministic local workstation, internal GitLab runner, and GitHub Actions release builds.
* **Unified Solution (`src/Runtime.sln`):** Declares four build configurations (`Debug`, `ExportDebug`, `ExportRelease`, `Release`) across two sibling projects:
  * **Main Godot Runtime (`src/Runtime/Runtime.csproj`):** `Godot.NET.Sdk/4.7.2`, `TargetFramework = net10.0`, `Version = 1.0.0`, `Nullable = enable`, `GenerateDocumentationFile = True`. `src/Runtime/project.godot` configures `[dotnet] project/solution_directory="../"` so Godot Editor builds and CLI `dotnet build` invocations share the exact same `.sln`.
  * **Headless Unit Test Suite (`src/Runtime.Tests/Runtime.Tests.csproj`):** Standalone `Microsoft.NET.Sdk` (`net10.0`, `MSTest` `4.0.2`, `Moq` `4.20.72`) executing in `< 1 s` via `dotnet test` with **zero Godot binary dependency**. Pure domain files under `src/Runtime/Scripts/Core/` and `#if GODOT`-guarded services under `src/Runtime/Core/Services/` compile directly into `Runtime.Tests` via `<Compile Include="..\Runtime\..." Link="Shared\..." />`.

```mermaid
flowchart LR
    subgraph Tier1["Tier 1: Authoring, Release & Governance (<repo>/)"]
        Docs["doc/ (10..93 Docs, ADRs, Specs, media/, site/)"]
        Sources["res/models/source/*.blend + res/models/*BaseMesh.blend + res/ui/IcnCrosshair.png"]
        Helpers["helpers/ (build.bat, blender/, ui/, e2e/, release/)"]
        Workflows[".github/workflows/ (ci.yml, pages.yml, release.yml)"]
    end

    subgraph Tier2["Tier 2: .NET 10 & Godot 4.7.2 Workspace (src/)"]
        Sln["src/Runtime.sln + src/.fgvm-version + src/nuget.config"]
        Runtime["src/Runtime/ (res://, Godot.NET.Sdk/4.7.2)"]
        Tests["src/Runtime.Tests/ (Microsoft.NET.Sdk, 69 MSTest Unit Tests)"]
    end

    Sources --> Helpers
    Helpers -->|"Exports Mdl*.glb & IcnCrosshair.png"| Runtime
    Sln --> Runtime
    Sln --> Tests
    Runtime -.->|"Linked Scripts.Core & #if GODOT Services"| Tests
```

---

## 2. Display, Viewport & Project Configuration

Per [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), `BodyFPS` renders at native window resolution rather than inside a low-resolution pixel-art `SubViewport`:

| Project Setting (`src/Runtime/project.godot`) | Value | Architectural Purpose |
|---|---|---|
| `application/config/name` | `"BodyFPS"` | Application window title and desktop binary identity |
| `application/config/version` | `"1.0.0"` | Canonical SemVer 2.0 version read by `GameVersionService` |
| `application/config/build_number` | `"1000"` | Build metadata combined into `v1.0.0+1000` |
| `application/run/main_scene` | `"res://Core/MainWindow/SysMainGameWindow.tscn"` | Root composite host scene (`Lvl01Showcase` + `UILayer`) |
| `application/config/features` | `PackedStringArray("4.7", "C#", "Forward Plus")` | Enables Godot 4.7 Forward+ clustered 3D lighting & MSAA |
| `application/boot_splash/show_image` | `false` | Clean zero-texture startup directly into the showcase |
| `autoload/ServiceLocator` | `"*res://Core/Services/ServiceLocator.cs"` | Builds global DI container in `_EnterTree()` prior to scene `_Ready()` |
| `display/window/size/viewport_width` | `1280` | Baseline `16:9` horizontal viewport resolution |
| `display/window/size/viewport_height` | `720` | Baseline `16:9` vertical viewport resolution |
| `display/window/stretch/mode` | `"canvas_items"` | Renders 3D world at native window resolution with crisp 2D UI scaling |
| `display/window/stretch/aspect` | `"expand"` | Preserves aspect ratio across arbitrary window resizes and fullscreen |
| `gui/theme/custom` | `"res://UI/Themes/Default.tres"` | Global zero-texture Studio Slate `StyleBoxFlat` UI theme |

> **Platform Capability Note:** In-browser HTML5 / WebAssembly export is **not supported** by Godot `4.7.2-stable-mono` (`.NET 10` C#). Official Mono export templates target native desktop/mobile platforms; `src/Runtime/export_presets.cfg` defines hardened `"Windows Desktop"` (`x86_64`) and `"Linux"` (`x86_64`) release presets (`debug/export_console_script=0`).

---

## 3. Coordinate System & Metric Units Contract

All physics colliders, camera offsets, obstacle dimensions, and imported `.glb` rigs use real-world **metric units (`1.0 unit = 1.0 meter`)**:

| Coordinate Space | Right | Up | Forward | Ground Plane |
|---|---|---|---|---|
| **Blender 5.3 (`res/models/FemaleBaseMesh.blend`, `MaleBaseMesh.blend`)** | `+X` | `+Z` | `+Y` | `Z = 0.00 m` (soles flush) |
| **Godot 4.7 (`src/Runtime/`)** | `+X` | `+Y` | `-Z` | `Y = 0.00 m` (`Floor` top surface) |

Exporting `src/Runtime/assets/models/MdlFemaleBase.glb` and `src/Runtime/assets/models/MdlMaleBase.glb` with `export_yup=True` maps Blender's `+Y` forward / `+Z` up convention directly onto Godot's `-Z` forward / `+Y` up convention with zero runtime corrective rotations.

---

## 4. Pure C# Simulation & UI State Boundary (`Scripts.Core`)

All mathematical solvers, N-model catalog structures, settings sanitizers, and modal/overlay state machines reside in `src/Runtime/Scripts/Core/` (`namespace Scripts.Core`) with **zero `using Godot;` dependencies**:

| File (`src/Runtime/Scripts/Core/`) | Types | Responsibility |
|---|---|---|
| `LookAngles.cs` | `readonly struct LookAngles` | Immutable `(YawRadians, PitchRadians)` look orientation value pair |
| `HorizontalVelocity.cs` | `readonly struct HorizontalVelocity` | Immutable `(X, Z)` world-space planar velocity vector in `m/s` |
| `FirstPersonKinematics.cs` | `FirstPersonKinematics`, `StanceState`, `SprintState` | Yaw wrapping (`[-π, π)`), pitch clamping (`[-85°, +85°]` + Y-invert), overflow-safe `-Z` velocity normalization, smooth crouch stance blending (`1.70/1.85 m <-> 1.15/1.22 m`, `4.0 <-> 2.0 m/s`), pure-forward sprint blending (`6.5 m/s`, `80° -> 84°` FOV, `-0.015 m` dip), vertical jump/gravity (`4.2 m/s`, `9.8 m/s²`), 9-clip animation resolution, and normalized gait phase transfer |
| `CharacterModelVariant.cs` | `enum CharacterModelVariant` | Legacy rig family discriminator (`Female = 0`, `Male = 1`) retained for backward compatibility |
| `CharacterRigProfile.cs` | `readonly struct CharacterRigProfile` | Complete anatomical & asset metadata (`ProfileId`, `DisplayName`, `ModelResourcePath`, `NodeName`, crown/eye/capsule heights, radius, matte clay RGB, and quad count) |
| `CharacterCatalog.cs` | `static class CharacterCatalog` | Data-driven N-model registry (`FemaleProfile` `1.70 m`, `MaleProfile` `1.85 m`, extensible `3..N`), modulo `StepCatalogIndex`, case-insensitive `TryResolveProfileById`, `FilterAvailableProfiles`, and `FormatClearanceWarning` |
| `CharacterSelectionState.cs` | `CharacterSelectionState`, `PreviewStageCameraFraming` | Decoupled `PreviewProfile` vs. `CommittedProfile` modal state, `12.0°/s` idle auto-turntable, manual `360°` yaw drag/stepping, `+22°` view reset, and fixed `[-0.05 m, 2.05 m]` stage camera framing (`FOV 32°`, `Z = 4.10 m`) |
| `CrosshairBounds.cs` | `readonly struct CrosshairBounds` | Computed viewport midpoint and top-left pixel offsets for `UiCrosshair` |
| `CrosshairLayout.cs` | `static class CrosshairLayout` | `32x32` optical center placement (`ComputeCenteredBounds`) and pause/capture visibility predicates (`ShouldBeVisibleDuringGameplay`) |
| `PauseMenuState.cs` | `PauseMenuState`, `enum PauseModalView` | Two-level modal stack (`Hidden -> PauseRoot -> CharacterSelect`), single-level `Escape` pop semantics, and `"Character: <Name>..."` button formatting |
| `PlayerSettingsModel.cs` | `sealed class PlayerSettingsModel` | Clamped mouse sensitivity (`[0.20, 3.00]`, step `0.05`), `InvertYAxis`, `IsFullscreen`, `ShowControlsHintOnStartup`, `ActiveCharacterProfileId`, and explicit CLI automation detection (`--e2e`, `--no-persist`, `--headless`, `--editor`, `--import`, `--export-*`) |
| `ShowcaseOverlayState.cs` | `ShowcaseOverlayState`, `ShowcaseTelemetrySnapshot` | `F1` guide / collapsed hint pill / `F3` telemetry visibility state machine (with pause and `--e2e` suppression) and `CultureInfo.InvariantCulture` telemetry formatting |

---

## 5. Runtime Execution & Frame Lifecycle

1. **Autoload & Fallback DI Bootstrap (`_EnterTree`):**
   * `ServiceLocator._EnterTree()` registers fallback `InputActions` and invokes `GameBootstrapper.RegisterServices(...)` to construct the singleton `IServiceProvider` (`ILogService`, `IGameVersionService`, `ISettingsService`, `IFeatureService`, `IPauseService`, `ICharacterSelectionService`).
   * `SysMainGameWindow._EnterTree()` calls `ServiceLocator.EnsureFallbackProvider(this, this.GetTree())` so standalone scene launches without autoloads remain self-sufficient.
2. **Bottom-Up Scene Initialization (`_Ready`):**
   * `EntPlayerController._Ready()` duplicates its `CapsuleShape3D` per instance, registers its `HasExpansionHeadroom` clearance validator on `ICharacterSelectionService`, applies the startup `CharacterRigProfile` (with deterministic fallback to `Female` if obstructed), sets `HeadMesh` to `ShadowCastingSetting.ShadowsOnly`, caches `static readonly StringName` animation clip identifiers, and captures the mouse cursor.
   * `UiCrosshair._Ready()` and `UiShowcaseOverlay._Ready()` bind `IFeatureService`, `IPauseService`, and `ISettingsService` while enforcing `MouseFilterEnum.Ignore`.
   * `ScrPauseMenuController._Ready()` and `ScrCharacterSelectController._Ready()` wire `[Export]` control bindings under `ProcessModeEnum.Always`.
   * `SysMainGameWindow._Ready()` registers as the modal coordinator on `IPauseService`, applies persisted fullscreen mode, synchronizes modal visibility (`Hidden` at startup), and logs `SysMainGameWindow ready (v1.0.0+1000).`.
3. **Modal Stack, Focus-Loss Guard & Global Hotkeys (`_UnhandledInput` & `_Notification`):**
   * `SysMainGameWindow._UnhandledInput` handles `Escape` (`ui_pause_menu_toggle`, advancing or popping `Hidden <-> PauseRoot <- CharacterSelect`), `F1` (`ui_showcase_help_toggle`), `F3` (`ui_showcase_telemetry_toggle`), and `F11` / `Alt+Enter` (`ui_fullscreen_toggle`) even while `SceneTree.Paused == true`.
   * `SysMainGameWindow._Notification(NotificationApplicationFocusOut)` automatically opens `ScrPauseMenu` (`PauseModalView.PauseRoot`) on `Alt-Tab` during active gameplay, preventing unpaused cursor-release soft-locks.
   * `EntPlayerController._UnhandledInput` processes `InputEventMouseMotion` while captured, scaling deltas by `ISettingsService.MouseSensitivityMultiplier` and `InvertYAxis` (and supports primary left-click recapture when `EntPlayer` runs standalone outside `SysMainGameWindow`).
4. **Fixed-Timestep Physics & Telemetry (`_PhysicsProcess` & `_Process`):**
   * While `Lvl01Showcase` (`process_mode = 1` / `Pausable`) is unpaused, `EntPlayerController._PhysicsProcess` evaluates `CeilingCheck` overhead obstruction, steps `FirstPersonKinematics.UpdateStance(...)` and `UpdateSprint(...)`, updates `CapsuleShape3D`, `CameraPivot`, and `Camera3D.Fov`, computes XZ and vertical Y velocities, executes `MoveAndSlide()`, and transitions across the 9 cached `StringName` skeletal animations (`0.15 s` crossfade) with zero per-tick managed interop allocations.
   * Whenever the `F3` telemetry card is toggled visible, `SysMainGameWindow._Process` pulls an immutable `ShowcaseTelemetrySnapshot` from `EntPlayerController` and refreshes `UiShowcaseOverlay`.
