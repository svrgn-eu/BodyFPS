# 57 Key Bindings & Input Architecture — BodyFPS

* **Input Registry:** `src/Runtime/Core/InputActions.cs` & `src/Runtime/project.godot` (`[input]`)
* **Primary Consumers:** `src/Runtime/Core/MainWindow/SysMainGameWindow.cs`, `src/Runtime/Entities/Player/EntPlayerController.cs`, `src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.cs`

---

## 1. Centralized `InputMap` Governance

Gameplay and UI scripts in `BodyFPS` never poll raw `Godot.Key` constants directly. All keyboard controls route through pre-allocated `static readonly StringName` constants in `Core.InputActions` (`src/Runtime/Core/InputActions.cs`) backed by `src/Runtime/project.godot`:

* **Zero Per-Frame `StringName` Allocations:** `InputActions` allocates each `StringName` once at static type initialization.
* **Idempotent Startup Fallback (`InputActions.EnsureRegistered()`):** Invoked by `ServiceLocator._EnterTree()`, `SysMainGameWindow._Ready()`, and `EntPlayerController._Ready()` to guarantee all `11` required actions (`helpers/e2e/config.py` `REQUIRED_INPUT_ACTIONS`) exist even in standalone scene or headless test harnesses.

---

## 2. Keyboard Action Matrix

| `InputActions` Property | `InputMap` Action Name | Default Physical Keys | Deadzone | Runtime Behavior |
|---|---|---|---|---|
| `InputActions.GameMoveForward` | `game_move_forward` | `W` (`87`), `Up` (`4194320`) | `0.2` | Walk forward (`4.0 m/s`, `Walk`) along horizontal `-Z` facing |
| `InputActions.GameMoveBack` | `game_move_back` | `S` (`83`), `Down` (`4194322`) | `0.2` | Walk backward (`4.0 m/s`, `WalkBack`) along horizontal `+Z` |
| `InputActions.GameMoveLeft` | `game_move_left` | `A` (`65`), `Left` (`4194319`) | `0.2` | Strafe left (`4.0 m/s`, `StrafeLeft`) along horizontal `-X` |
| `InputActions.GameMoveRight` | `game_move_right` | `D` (`68`), `Right` (`4194321`) | `0.2` | Strafe right (`4.0 m/s`, `StrafeRight`) along horizontal `+X` |
| `InputActions.GameJump` | `game_jump` | `Space` (`32`) | `0.2` | Grounded vertical jump (`4.2 m/s`, `Jump`) when `IsJumpingEnabled` and overhead headroom is clear |
| `InputActions.GameCrouch` | `game_crouch` | `Ctrl` (`4194326`), `C` (`67`) | `0.2` | Hold-to-crouch (`ToggleCrouch = false` default) lowering capsule/eye height and speed (`2.0 m/s`, `CrouchIdle` / `CrouchWalk`) |
| `InputActions.GameSprint` | `game_sprint` | `Shift` (`4194325`) | `0.2` | Hold-to-sprint (`ToggleSprint = false` default) accelerating pure-forward standing movement (`W` / `Up`) to `6.5 m/s` (`Run`, `80.0° -> 84.0°` FOV) |
| `InputActions.UiPauseMenuToggle` | `ui_pause_menu_toggle` | `Escape` (`4194305`) | `0.2` | Advance/pop two-level modal stack (`Hidden <-> PauseRoot` or `CharacterSelect -> PauseRoot`) on non-echo press |
| `InputActions.UiShowcaseHelpToggle` | `ui_showcase_help_toggle` | `F1` (`4194332`) | `0.2` | Expand/collapse `UiShowcaseOverlay` Controls Guide & Hint Pill (persists startup preference via `ISettingsService`) |
| `InputActions.UiShowcaseTelemetryToggle` | `ui_showcase_telemetry_toggle` | `F3` (`4194334`) | `0.2` | Toggle `UiShowcaseOverlay` Live Technical Proof Telemetry Card |
| `InputActions.UiFullscreenToggle` | `ui_fullscreen_toggle` | `F11` (`4194342`), `Alt+Enter` (`4194309`) | `0.2` | Toggle Windowed (`1280x720`) <-> Fullscreen and persist via `ISettingsService` |

Diagonal movement combinations (e.g., `W + D`) are vector-normalized via `FirstPersonKinematics.ComputeHorizontalVelocity(...)` so diagonal speed never exceeds `WalkSpeed` (`4.0 m/s`), and sprinting is gated strictly to pure-forward input (`normForward >= 0.95`).

---

## 3. Mouse Look, Modal Stack & Cursor Capture State Machine

| Input / System Event | Active Capture / Modal State | Behavior Across `SysMainGameWindow`, `EntPlayerController` & `UILayer` |
|---|---|---|
| Scene Startup (`_Ready`) | `Captured` / `PauseModalView.Hidden` | Locks cursor for immediate first-person look; shows `UiCrosshair` and `UiShowcaseOverlay` (`F1` expanded on first launch, hidden under `--e2e`) |
| `InputEventMouseMotion` (Gameplay) | `Captured` only | Scales pointer delta by `MouseSensitivity * ISettingsService.MouseSensitivityMultiplier` (`0.0025 rad/px * [0.20..3.00]`) and optional `InvertYAxis`, wrapping body yaw (`[-π, π)`) and clamping `CameraPivot` pitch (`[-85°, +85°]`) |
| `Escape` from Gameplay (`Hidden`) | `Captured -> Visible` / `PauseRoot` | Opens `ScrPauseMenu`, sets `IPauseService.SetSystemPause(true)` (`SceneTree.Paused = true`), hides `UiCrosshair` and `UiShowcaseOverlay`, and focuses `ResumeButton` |
| Activate `CharacterButton` | `Visible` / `CharacterSelect` | Opens `ScrCharacterSelect` live `OwnWorld3D` 3D turntable; mouse drag over `PreviewViewportContainer` orbits the preview rig across `360°` |
| `Escape` from `CharacterSelect` | `Visible` / `CharacterSelect -> PauseRoot` | Pops **one** modal level back to `ScrPauseMenu` (canceling uncommitted preview changes and restoring focus to `CharacterButton` while keeping gameplay paused) |
| `Escape` or `Resume` from `PauseRoot` | `Visible -> Captured` / `Hidden` | Closes `ScrPauseMenu`, unpauses `Lvl01Showcase`, restores `UiCrosshair` / `UiShowcaseOverlay`, and re-captures mouse look |
| `NotificationApplicationFocusOut` (`Alt-Tab`) | `Captured -> Visible` / `PauseRoot` | `SysMainGameWindow` automatically opens `ScrPauseMenu` when focus is lost during unpaused gameplay (preserving `ScrCharacterSelect` if already open); standalone `EntPlayer` scenes support left-click recapture when no modal coordinator is registered |

---

## 4. HUD Input Pass-Through Guarantee

Both `UiCrosshair` (`src/Runtime/UI/Crosshair/UiCrosshair.tscn`) and `UiShowcaseOverlay` (`src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.tscn`) enforce `MouseFilter = Control.MouseFilterEnum.Ignore` (`mouse_filter = 2`) across all non-modal HUD containers and labels, guaranteeing 2D HUD overlays inside `SysMainGameWindow/UILayer` never intercept `InputEventMouseMotion` or keyboard actions during active gameplay.
