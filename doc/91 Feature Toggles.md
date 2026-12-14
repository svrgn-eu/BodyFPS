# 91 Feature Toggles — BodyFPS

* **Resource Class:** `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` (`[Tool] [GlobalClass] FeatureConfig : Resource`)
* **Authored Resource:** `src/Runtime/FeatureConfig.tres` (`res://FeatureConfig.tres`)
* **Service Contract & Implementation:** `src/Runtime/Core/Services/Contracts/IFeatureService.cs` & `src/Runtime/Core/Services/Implementations/FeatureService.cs`

---

## 1. Feature Flag Registry

`FeatureService` loads `res://FeatureConfig.tres` once at startup into cached boolean properties (falling back to deterministic defaults during headless `MSTest` execution) and exposes both strongly typed properties and `IsFeatureEnabled(string featureName)`:

| Inspector Group | `FeatureConfig` Key | `IFeatureService` Property | Default (`.tres`) | Headless Fallback | Runtime Purpose |
|---|---|---|---|---|---|
| `Gameplay Mechanics` | `CombatPause` | `IsCombatPauseEnabled` | `true` | `true` | Gates tactical pause activation (`IPauseService.SetTacticalPause`) |
| `Gameplay Mechanics` | `EnableJumping` | `IsJumpingEnabled` | `true` | `true` | Enables grounded vertical jump impulse (`4.2 m/s`) on `game_jump` (`Space`) |
| `Gameplay Mechanics` | `EnableCrouching` | `IsCrouchingEnabled` | `true` | `true` | Enables crouch stance lowering (`1.15 / 1.22 m` capsule, `1.02 / 1.14 m` eye, `2.0 m/s`) on `game_crouch` (`Ctrl` / `C`) |
| `Gameplay Mechanics` | `EnableSprinting` | `IsSprintingEnabled` | `true` | `true` | Enables pure-forward standing sprinting (`6.5 m/s`, `Run`, `80.0° -> 84.0°` FOV) on `game_sprint` (`Shift`) |
| `Post-Processing` | `ChromaticAberration` | `IsChromaticAberrationEnabled` | `true` | `true` | Baseline template post-processing flag (reserved; no 3D shader active per `ADR-0001`) |
| `Post-Processing` | `GlitchEffect` | `IsGlitchEffectEnabled` | `false` | `false` | Baseline template glitch post-processing toggle (reserved) |
| `Debugging & Bisect` | `EnableDebugTools` | `IsDebugToolsEnabled` | `true` | `true` | Enables developer diagnostics in debug/editor builds |
| `Debugging & Bisect` | `AllowDebugToolsInRelease` | *(gating input)* | `false` | `false` | Permits `EnableDebugTools` to remain active in `ExportRelease` builds |
| `Audio & Music` | `EnableMusic` | `IsMusicEnabled` | `true` | `true` | Global music playback toggle (reserved for future audio milestones) |
| `UI & HUD` | `ShowCrosshair` | `IsCrosshairEnabled` | `true` | `true` | Controls visibility of `SysMainGameWindow/UILayer/UiCrosshair` (`IcnCrosshair.png`) |
| `UI & HUD` | `EnableCharacterSelection` | `IsCharacterSelectionEnabled` | `true` | `true` | Controls `ScrPauseMenu` `CharacterButton` and `ScrCharacterSelect` multi-model 3D preview switching (locks to index-`0` `Female` when `false`) |
| `UI & HUD` | `EnableShowcaseOverlay` | `IsShowcaseOverlayEnabled` | `true` | `true` | Controls visibility of `SysMainGameWindow/UILayer/UiShowcaseOverlay` (`F1` Controls Guide / Hint Pill & `F3` Live Telemetry Card) |

---

## 2. Release-Mode Debug Tooling Gate (`ResolveDebugToolsEnabled`)

To prevent developer diagnostics from leaking unintentionally into shipped `ExportRelease` binaries while preserving field troubleshooting capability, `FeatureService` evaluates `ISettingsService.IsDebugToolsOverrideEnabled`:

* **Debug / Editor / Headless Test Builds (`OS.IsDebugBuild() == true` or headless):** `IsDebugToolsEnabled` equals `FeatureConfig.EnableDebugTools`.
* **Exported Release Builds (`OS.IsDebugBuild() == false`):** `IsDebugToolsEnabled` is `true` **only** when `FeatureConfig.EnableDebugTools == true` **and** either:
  1. `FeatureConfig.AllowDebugToolsInRelease == true` in `res://FeatureConfig.tres`, or
  2. Centralized `SettingsService` (`user://settings.cfg`) detects:
     ```ini
     [debug]
     enable_debug_tools=true
     ```

---

## 3. Adding a New Feature Toggle

1. Add an `[Export]` boolean property under an `[ExportGroup("...")]` in `src/Runtime/Core/Services/Implementations/FeatureConfig.cs`.
2. Serialize its default value in `src/Runtime/FeatureConfig.tres`.
3. Add a read-only boolean property on `src/Runtime/Core/Services/Contracts/IFeatureService.cs`.
4. Populate the cached backing field and `this.FeatureFlags["<PropertyName>"]` in both the `config != null` and headless fallback branches of `FeatureService` (`src/Runtime/Core/Services/Implementations/FeatureService.cs`).
5. Add unit test assertions in `src/Runtime.Tests/CoreServicesTests.cs` and update the registry table above.
