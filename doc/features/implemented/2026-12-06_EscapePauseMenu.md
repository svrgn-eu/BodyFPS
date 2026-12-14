# Escape Modal Pause Menu (`Resume` & `Quit`)

* **Status:** Implemented
* **Created:** 2026-12-06
* **Updated:** 2026-12-11
* **Requirements:** UI-PAUSE-1 (`Escape` Modal Pause Menu with `"Resume"` and `"Quit"` Options, `IPauseService`, and Centralized `Default.tres` Theme)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Evolution:** Extended into a two-level modal stack (`PauseRoot <-> CharacterSelect` via [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md)) and equipped with `Alt-Tab` focus-loss auto-pause, Mouse Sensitivity, Invert Y-Axis, Windowed/Fullscreen toggle, Reset Position, and version footer in [`2026-12-10_GitHubShowcaseReadiness.md`](./2026-12-10_GitHubShowcaseReadiness.md).

## 📖 Overview
Implement a modal Pause Menu overlay (`ScrPauseMenu`) mounted inside `SysMainGameWindow/UILayer` that opens and closes when pressing `Escape` (`InputActions.UiPauseMenuToggle` / `ui_pause_menu_toggle`) and presents the options **"Resume"** and **"Quit"**. Opening the menu freezes the 3D showcase sub-scene (`Lvl01Showcase`) via `IPauseService` (`SceneTree.Paused = true`), hides `UiCrosshair`, releases OS cursor capture (`Input.MouseModeEnum.Visible`), and assigns initial focus to `"Resume"`. Selecting `"Resume"` (or pressing `Escape` again) dismisses the modal, unpauses gameplay, and re-captures the mouse cursor; selecting `"Quit"` resets pause state and exits the application cleanly (`SceneTree.Quit(0)`).

## 🎯 Goals & Use Cases
- **Goal 1 (`Escape` Modal Pause & World Freeze):** Pressing `Escape` (`ui_pause_menu_toggle`) toggles `ScrPauseMenu` while freezing `Lvl01Showcase` (`process_mode = 1` / `Pausable`) and keeping `SysMainGameWindow` and `ScrPauseMenu` (`process_mode = 3` / `Always`) responsive.
- **Goal 2 (`"Resume"` and `"Quit"` Interactive Options):** Present centered `"Resume"` and `"Quit"` `Button` controls operable via both mouse clicks (`Input.MouseModeEnum.Visible`) and keyboard focus navigation (`Up`/`Down`/`Enter`).
- **Goal 3 (Zero-Texture & Zero-Override UI Styling):** Style the modal through a centralized `Theme` resource (`src/Runtime/UI/Themes/Default.tres`) using `StyleBoxFlat` and `StyleBoxLine` (`theme_type_variation`), introducing zero inline `theme_override_*` attributes, zero image textures, and zero shaders.

## 👥 Target Audience / User Roles
- **Showcase Players & Evaluators:** Pausing first-person movement/look with `Escape` to either resume exploring `Lvl01Showcase` or quit cleanly without OS window close shortcuts.
- **Gameplay & UI Engineers:** Extending `BodyFPS` modal overlays (`Scr*`) through `IPauseService` and `Default.tres`.

## ⚙️ Functional Requirements
- [x] Requirement 1 (Resource Naming & Colocation): Author `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` paired with `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs` (`namespace UI.Menus.PauseMenu`) and centralized theme `src/Runtime/UI/Themes/Default.tres`.
- [x] Requirement 2 (`Resume` & `Quit` Options): Display `"PAUSED"` header plus `"Resume"` (`ResumeButton`) and `"Quit"` (`QuitButton`) options with cyclic top/bottom focus neighbors and automatic `"Resume"` focus when opened.
- [x] Requirement 3 (`IPauseService` & DI Registration): Implement `src/Runtime/Core/Services/Contracts/IPauseService.cs` and `src/Runtime/Core/Services/Implementations/PauseService.cs` (`#if GODOT` dual-compiled into `Runtime.Tests`), registered in `src/Runtime/Core/Services/GameBootstrapper.cs`.
- [x] Requirement 4 (Composite Scene Process-Mode Isolation): Configure `SysMainGameWindow` (`process_mode = 3`), `Lvl01Showcase` (`process_mode = 1`), and `UILayer/ScrPauseMenu` (`process_mode = 3`, `visible = false`) inside `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`, suppressing `UiCrosshair` while paused and synchronizing `EntPlayerController` mouse capture upon resume.
- [x] Requirement 5 (Pure C# State & Headless Unit Tests): Implement `src/Runtime/Scripts/Core/PauseMenuState.cs` and verify state transitions, `PauseService` idempotency, and `.tscn`/`.tres` contracts in `src/Runtime.Tests/PauseMenuTests.cs`.

## 💻 Technical Details
- **DI Pause Service (`Core.Services`):**
  - `src/Runtime/Core/Services/Contracts/IPauseService.cs` & `src/Runtime/Core/Services/Implementations/PauseService.cs`: Synchronizes `SceneTree.Paused`, enforces `Engine.TimeScale = 1.0`, switches `Input.MouseMode` between `Visible` (paused) and `Captured` (resumed), and emits idempotent `PauseStateChanged` events.
- **Pure C# Modal State (`Scripts.Core`):**
  - `src/Runtime/Scripts/Core/PauseMenuState.cs`: Encapsulates `"PAUSED"`, `"Resume"`, and `"Quit"` labels along with `ToggleEscape()`, `Open()`, `Resume()`, `RequestQuit()`, and `ShouldCaptureMouse(bool)`.
- **UI Scene, Theme & Coordinator:**
  - `src/Runtime/UI/Themes/Default.tres`: Studio Slate `StyleBoxFlat` theme (`PauseModalPanel`, `PauseMenuVBox`, `PauseTitleLabel`, `Button`, `HSeparator`).
  - `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` & `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`: Full-rect scrim (`BackdropOverlay`) and centered modal card emitting `ResumeRequested` and `QuitRequested`.
  - `src/Runtime/Core/MainWindow/SysMainGameWindow.cs`: Consumes `InputActions.UiPauseMenuToggle` in `_UnhandledInput`, toggles `ScrPauseMenu` and `IPauseService`, and invokes `SceneTree.Quit(0)` on `QuitRequested`.

## 🧪 Testing Plan
- **Headless Unit Tests (`dotnet test src\Runtime.sln -c Release`):**
  - `src/Runtime.Tests/PauseMenuTests.cs` verifies `PauseMenuState`, `PauseService`, `Mock<IPauseService>`, and on-disk `ScrPauseMenu.tscn` / `Default.tres` / `SysMainGameWindow.tscn` invariants.
  - `src/Runtime.Tests/CrosshairLayoutTests.cs` verifies `CrosshairLayout.ShouldBeVisibleDuringGameplay(...)` hides the crosshair whenever system pause is active.
- **Build, Headless Import & E2E Verification:**
  - `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` (`0` warnings, `0` errors).
  - `helpers\build.bat` headless import and Windows Desktop export (`bin/CI_Build/BodyFPS.exe`).
  - `helpers/e2e/run_e2e.py` verifying pause/unpause mouse-mode transitions (`2 -> 0 -> 2`), paused input suppression, post-pause WASD/mouse-look recovery, and zero-texture audit compliance.

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [42 Game Services & Dependency Injection](../../42%20Game%20Services.md)
- [57 Key Bindings & Input Architecture](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup](../../71%20Game%20Scene%20Setup.md)
