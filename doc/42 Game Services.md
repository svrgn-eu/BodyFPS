# 42 Game Services & Dependency Injection — BodyFPS

* **DI Container:** `Microsoft.Extensions.DependencyInjection` (`10.0.10`)
* **Structured Logger:** `log4net` (`3.4.0`)
* **Source Location:** `src/Runtime/Core/Services/`

---

## 1. Split `ServiceLocator` + `GameBootstrapper` Architecture

`BodyFPS` decouples cross-cutting runtime services (logging, version metadata, persisted settings, feature flags, pause coordination, and N-model character selection) from Godot scene hierarchies using the Split Autoload Bootstrapper pattern:

```mermaid
flowchart TD
    ProjectGodot["project.godot [autoload]"] --> SL["ServiceLocator (_EnterTree / EnsureFallbackProvider)"]
    SL --> IA["InputActions.EnsureRegistered()"]
    SL --> GB["GameBootstrapper.RegisterServices(ServiceCollection, SceneTree)"]
    GB --> LogSvc["ILogService -> Log4NetLogService"]
    GB --> VerSvc["IGameVersionService -> GameVersionService"]
    GB --> SetSvc["ISettingsService -> SettingsService"]
    GB --> FeatSvc["IFeatureService -> FeatureService"]
    GB --> PauseSvc["IPauseService -> PauseService"]
    GB --> CharSvc["ICharacterSelectionService -> CharacterSelectionService"]
    LogSvc --> Appenders["GodotAppender (O(1) 64-entry ring buffer) + RollingFileAppender"]
    SetSvc --> Cfg["user://settings.cfg (thread-safe ConfigFile sync)"]
    FeatSvc --> Tres["res://FeatureConfig.tres"]
    FeatSvc --> SetSvc
    CharSvc --> SetSvc
```

1. **`ServiceLocator` (`src/Runtime/Core/Services/ServiceLocator.cs`):**
   * Registered in `src/Runtime/project.godot` under `[autoload]` as `*res://Core/Services/ServiceLocator.cs`.
   * Builds `ServiceLocator.Provider` (`IServiceProvider`) inside `_EnterTree()` when `!Engine.IsEditorHint()`, guaranteeing every scene node can resolve services inside `_Ready()`.
   * Exposes `EnsureFallbackProvider(object owner, SceneTree? sceneTree)` and `ReleaseFallbackProvider(object owner)` (called by `SysMainGameWindow`) so standalone scene executions without autoloads still receive a shared DI container.
   * Disposes `ServiceLocator.Provider` cleanly in `_ExitTree()` on shutdown.
2. **`GameBootstrapper` (`src/Runtime/Core/Services/GameBootstrapper.cs`):**
   * Static composition root (`RegisterServices(IServiceCollection services, SceneTree? sceneTree = null)`) shared identically between `ServiceLocator` at runtime and `CoreServicesTests` (`src/Runtime.Tests/CoreServicesTests.cs`) during headless unit testing.

---

## 2. Core Service Catalog

| Contract (`Core.Services.Contracts`) | Implementation (`Core.Services.Implementations`) | Lifetime | Responsibility |
|---|---|---|---|
| `ILogService` | `Log4NetLogService` | Singleton | Thread-safe structured `Debug`, `Info`, `Warn`, `Error`, and `Fatal` logging with generic caller-type tags (`Info<T>(...)`) and one-time synchronized `ILoggerRepository` initialization |
| `IGameVersionService` | `GameVersionService` | Singleton | Reads `application/config/version` and `application/config/build_number` (`DefaultVersion = "1.0.0"`, `DefaultBuildNumber = "1000"`) to expose SemVer 2.0 `FullVersion` (`v1.0.0+1000`) |
| `ISettingsService` | `SettingsService` | Singleton | Owns thread-safe `ConfigFile` load/save synchronization for `user://settings.cfg` backed by pure-C# `PlayerSettingsModel`, exposing `ActiveCharacterProfileId`, `MouseSensitivityMultiplier` (`[0.20, 3.00]`), `InvertYAxis`, `IsFullscreen`, `ShowControlsHintOnStartup`, `IsDebugToolsOverrideEnabled`, `IsInteractivePersistenceEnabled`, `IsE2EInvocation`, and `SettingsChanged` |
| `IFeatureService` | `FeatureService` | Singleton | Loads `res://FeatureConfig.tres` flags once into cached boolean properties, evaluates release debug overrides via `ISettingsService.IsDebugToolsOverrideEnabled`, and exposes `IsFeatureEnabled(string)` |
| `IPauseService` | `PauseService` | Singleton | Coordinates `SceneTree.Paused` (`IsSystemPaused`), tactical pause (`IsTacticalPaused` gated by `IFeatureService.IsCombatPauseEnabled`), modal coordinator ownership (`RegisterModalCoordinator` / `HasModalCoordinator`), OS mouse cursor capture/release, `GameplayTimeScale`, and `PauseStateChanged` notifications |
| `ICharacterSelectionService` | `CharacterSelectionService` | Singleton | Manages N-model `AvailableProfiles` (`CharacterCatalog`), `CurrentIndex`, `CurrentProfile`, backward-compatible `CurrentVariant`, pre-mutation transition validation (`CanSelectProfile` / `RegisterTransitionValidator` resolving `[CRIT-02]`), idempotent `ProfileChanged` / `VariantChanged` events, and interactive persistence via `ISettingsService` |
| *(Static Helper)* | `GodotEngineHelper` | Static | Detects whether native Godot `Engine` / `ProjectSettings` calls are safe (`IsEngineInitialized()`), enabling dual compilation in `Runtime.Tests` |
| *(log4net Appender)* | `GodotAppender` | Singleton Appender | Routes formatted `log4net` events to `GD.Print` / `GD.PrintErr` (or `Console.Out` / `Console.Error` in headless tests) and maintains a thread-safe `O(1)` 64-entry circular ring buffer (`GetRecentLogs`) |

---

## 3. Centralized Persistence Schema (`user://settings.cfg`)

All user preferences are read and written exclusively through `SettingsService` (`src/Runtime/Core/Services/Implementations/SettingsService.cs`) behind a static lock:

| INI Section | INI Key | Value Type & Bounds | Default | Consumer(s) |
|---|---|---|---|---|
| `[character]` | `variant` | `string` (`ProfileId`, e.g., `"Female"`, `"Male"`) | `"Female"` | `CharacterSelectionService`, `EntPlayerController`, `ScrPauseMenuController`, `ScrCharacterSelectController` |
| `[controls]` | `mouse_sensitivity` | `float` clamped to `[0.20, 3.00]` (`0.05` step) | `1.00` | `EntPlayerController`, `ScrPauseMenuController` |
| `[controls]` | `invert_y` | `bool` | `false` | `EntPlayerController`, `ScrPauseMenuController` |
| `[display]` | `fullscreen` | `bool` (`false` = `1280x720` windowed) | `false` | `SysMainGameWindow`, `ScrPauseMenuController` |
| `[onboarding]` | `show_controls_hint` | `bool` (`false` once `F1` collapses the startup guide) | `true` | `UiShowcaseOverlay` |
| `[debug]` | `enable_debug_tools` | `bool` (enables debug tools in `ExportRelease`) | `false` | `FeatureService` |

**Automation Isolation:** `PlayerSettingsModel.IsAutomationCommandLine(...)` suppresses interactive disk writes only when explicit automation CLI flags are present (`--e2e`, `--no-persist`, `--headless`, `--script`, `-s`, `--import`, `--editor`, `--export-release`, `--export-debug`) or when `DisplayServer.GetName() == "headless"`, ensuring custom desktop shortcut flags never break user settings persistence.

---

## 4. Logging Pipeline (`Log4NetLogService` & `src/Runtime/log4net.config`)

`src/Runtime/log4net.config` configures the root logger at `DEBUG` level with two simultaneous appenders:

1. **`GodotAppender` (`Core.Services.Implementations.GodotAppender, Runtime`):**
   * Pattern: `%date{HH:mm:ss} [%level] %logger - %message%newline`
   * Routes `WARN`, `ERROR`, and `FATAL` events to error output (`GD.PrintErr` in Godot; `Console.Error` in `dotnet test`) and `DEBUG`/`INFO` to standard output.
   * Stores the latest `64` formatted lines in an `O(1)` circular array via `GodotAppender.GetRecentLogs(int maxCount = 10)`.
2. **`RollingFileAppender`:**
   * Writes persistent session logs to `%property{LogFilePath}` (inside `user://logs/` under Godot or local temp/app data in headless tests), rolling at `5MB` up to `10` archive files.

---

## 5. Dual-Target Headless Unit Testing (`#if GODOT` + `GodotEngineHelper`)

All six service contracts and implementations (`Log4NetLogService`, `GameVersionService`, `SettingsService`, `FeatureService`, `PauseService`, `CharacterSelectionService`, plus `GodotAppender` and `GodotEngineHelper`) guard Godot-specific APIs (`ProjectSettings`, `ResourceLoader`, `ConfigFile`, `DisplayServer`, `OS`, `FileAccess`, `GD`) behind `#if GODOT` and `GodotEngineHelper.IsEngineInitialized()`. This allows `src/Runtime.Tests/` (`CoreServicesTests.cs`, `PauseMenuTests.cs`, `CharacterSelectionPreviewTests.cs`, `PlayerSettingsModelTests.cs`) to exercise the real production service classes directly under `.NET 10` (`dotnet test`).
