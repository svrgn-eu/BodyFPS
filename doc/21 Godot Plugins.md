# 21 Godot Plugins & Package Inventory — BodyFPS

* **Target Engine:** Godot `4.7.2-stable-mono` (`.NET 10` / `net10.0`)
* **Related Decisions:** [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)

---

## 1. Zero Third-Party Godot Addon Policy (`src/Runtime/addons/`)

Per [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), `BodyFPS` installs **zero third-party Godot editor plugins or GDExtension addons** (`src/Runtime/addons/` is intentionally absent):

* **No `PhantomCamera` addon:** Both the first-person eye camera (`EntPlayer/CameraPivot/Camera3D`, `Near = 0.04 m`) and the isolated character preview camera (`ScrCharacterSelect` `OwnWorld3D` `PreviewCamera3D`, `Fov = 32.0°`) use native Godot `Camera3D` nodes with deterministic pure-C# framing math (`FirstPersonKinematics` and `CharacterSelectionState`), avoiding external camera plugin overhead.
* **No `YATI` or `AutoBakeMap` workflow:** Because `BodyFPS` is a pure 3D `StaticBody3D` architectural room (`Lvl01Showcase.tscn`) with zero 2D tilemaps, no `YATI` Tiled importer and no `AutoBakeMap` post-processor are installed.
* **No `LimboAI` GDExtension:** The showcase contains zero NPC enemies or AI behavior trees, eliminating native GDExtension binary maintenance across Windows and Linux builds.

If a future milestone introduces multi-camera cinematic tweening, 2D Tiled map layers, or autonomous AI agents, an explicit superseding ADR under `doc/adr/` is required before adding plugins under `src/Runtime/addons/`.

---

## 2. Runtime NuGet Dependencies (`src/Runtime/Runtime.csproj`)

| Package / SDK | Pinned Version | License | Architectural Role |
|---|---|---|---|
| `Godot.NET.Sdk` (MSBuild SDK) | `4.7.2` | MIT | Compiles C# `partial` node/resource scripts and Godot source generators against `4.7.2-stable-mono` |
| `Microsoft.Extensions.DependencyInjection` | `10.0.10` | MIT | Builds the global singleton `IServiceProvider` container in `ServiceLocator` via `GameBootstrapper` |
| `log4net` | `3.4.0` | Apache-2.0 | Thread-safe structured logging engine backing `ILogService` / `Log4NetLogService`, `GodotAppender`, and rolling file logs |

---

## 3. Unit Test NuGet Dependencies (`src/Runtime.Tests/Runtime.Tests.csproj`)

| Package / SDK | Pinned Version | License | Architectural Role |
|---|---|---|---|
| `Microsoft.NET.Sdk` (MSBuild SDK) | `.NET 10` (`net10.0`) | MIT | Compiles `Runtime.Tests` headlessly with zero Godot binary dependency |
| `MSTest` | `4.0.2` | MIT | Mandatory unit test runner and assertion framework (`[TestClass]`, `[TestMethod]`, `[DataRow]`, `[DoNotParallelize]`) |
| `Moq` | `4.20.72` | BSD-3-Clause | Interface mocking library for isolated service contract tests (`Mock<I*Service>`) |
| `log4net` | `3.4.0` | Apache-2.0 | Compiles linked `Log4NetLogService.cs` and `GodotAppender.cs` directly inside the headless test host |
| `coverlet.collector` | `6.0.4` | MIT | Cross-platform Cobertura code coverage collector (`--collect:"XPlat Code Coverage"`) |
| `JunitXml.TestLogger` | `6.1.0` | MIT | Emits JUnit XML reports (`TestResults/junit.xml`) consumed by CI merge request widgets |

---

## 4. Package Feed Configuration (`src/nuget.config`)

`src/nuget.config` clears inherited machine-specific package sources (`<clear />`) and pins `https://api.nuget.org/v3/index.json` exclusively so developer workstations, internal Windows CI runners, and public GitHub Actions (`ubuntu-latest` / `windows-latest`) restore identical dependency graphs deterministically.
