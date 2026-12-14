# Center-Screen First-Person Crosshair (`32x32` Bottom/Right Half-Crosshair PNG)

* **Status:** Implemented
* **Created:** 2026-12-04
* **Updated:** 2026-12-11
* **Requirements:** HUD-1 (`32x32 px` Bottom-to-Center & Right-to-Center PNG Reticle, Composite UI Layer & Feature Toggle)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Evolution:** Upgraded in [`2026-12-08_GeneralArchitecture_CodeReviewResults.md`](./2026-12-08_GeneralArchitecture_CodeReviewResults.md) (`[MAJ-02]`) to event-driven `IPauseService.PauseStateChanged` visibility updates; remains the sole `.png` asset in `src/Runtime/` (`ADR-0002`).

## 📖 Overview
Add a center-screen first-person crosshair HUD widget (`UiCrosshair`) mounted in a dedicated `CanvasLayer` inside `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`, backed by a `32x32` pixel RGBA `.png` icon (`res://assets/ui/IcnCrosshair.png`). The `32x32` texture renders **only the bottom-to-center vertical line and the right-to-center horizontal line** meeting at the exact `(16.0, 16.0)` canvas midpoint—leaving the upper and left quadrants completely transparent for an unobstructed forward sightline while keeping all 3D room and character surfaces strictly untextured.

## 🎯 Goals & Use Cases
- **Goal 1 (Exact Center-Screen Sightline Alignment):** Center the `32x32 px` crosshair widget at `(viewportWidth * 0.5f, viewportHeight * 0.5f)` (`topLeft = (viewportWidth * 0.5f - 16.0f, viewportHeight * 0.5f - 16.0f)`, placing `(624.0f, 344.0f)` at default `1280x720` under `canvas_items` / `expand` per `ADR-0001`) so the apex where the bottom and right lines meet aligns with `Camera3D`'s `-Z` optical axis across all window sizes and aspect ratios.
- **Goal 2 (`32x32` Bottom-and-Right Asymmetric Crosshair PNG):** Provide a crisp, pixel-aligned `32x32` RGBA `.png` asset (`IcnCrosshair.png`) containing exclusively the **bottom-to-center** vertical stroke and **right-to-center** horizontal stroke (`Nearest` texture filtering, zero anti-aliased blur), keeping the top-to-center and left-to-center regions 100% transparent.
- **Goal 3 (Composite UI Isolation, Input Pass-Through & Feature Gating):** Host `UiCrosshair` inside a dedicated `UILayer` (`CanvasLayer`, `layer = 10`) on `SysMainGameWindow` (decoupled from `Lvl01Showcase` and `EntPlayer`), enforce `MouseFilterEnum.Ignore` so mouse-look events pass straight through, gate visibility via `IFeatureService.IsCrosshairEnabled` (`FeatureConfig.tres`), and hide the reticle while the OS cursor is visible (`Escape` / focus loss).
- **Use Case A (Unobstructed Horizon & Corner Aiming):** While walking (`WASD`) and rotating with mouse look in `Lvl01Showcase`, the right-to-center and bottom-to-center L-reticle pinpoints the exact eye-level (`Y = 1.57 m`) focal point without drawing top or left crosshair bars across objects at or above the sightline.
- **Use Case B (Full-Body Downward Inspection):** When pitching downward (`-65°` to `-85°`) to view the character's torso, arms, hands, legs, and feet, the compact `32x32` half-crosshair occupies minimal screen area and leaves limb silhouettes and `Idle`/`Walk` motion unobstructed.
- **Use Case C (Pause / Cursor Release & Dynamic Resize):** Pressing `ui_pause_menu_toggle` (`Escape`) releases mouse capture and hides `UiCrosshair` cleanly so it does not overlap the system pointer; re-capturing restores the reticle, and resizing the window maintains exact center placement.

## 👥 Target Audience / User Roles
- **Showcase Players & Evaluators:** Navigating `Lvl01Showcase` in first-person perspective who want a clean, open-quadrant center focal reference aligned with `Camera3D`.
- **Gameplay & UI Engineers:** Extending `BodyFPS` with PascalCase `Ui*` / `Icn*` HUD components, `IFeatureService` toggles, and headless `MSTest` layout/asset checks.

## ⚙️ Functional Requirements
- [x] Requirement 1 (`32x32` PNG Asset & Naming Standard): Author a `32x32` pixel 32-bit RGBA `.png` crosshair master at `res/ui/IcnCrosshair.png` via `helpers/ui/generate_crosshair_png.py` and export the runtime icon to `src/Runtime/assets/ui/IcnCrosshair.png` (`res://assets/ui/IcnCrosshair.png`) following the mandatory `Icn` PascalCase role prefix.
- [x] Requirement 2 (Bottom-to-Center & Right-to-Center Geometry Only): Within the `32x32` pixel grid (`x, y in [0..31]`, `(0, 0)` top-left, midpoint `(16.0, 16.0)`):
  - Render **only** the vertical line from bottom toward center (`x in [15..16]`, `y in [15..29]`) and the horizontal line from right toward center (`x in [15..29]`, `y in [15..16]`), meeting cleanly at the `2x2` center apex (`x in [15..16]`, `y in [15..16]`) with a `1 px` high-contrast dark border (`x/y` neighbor pixels within `[14..30]`) and a `1 px` transparent outer margin (`0` and `31`) to prevent edge clamping artifacts.
  - Keep the entire top-left quadrant (`x in [0..13]`, `y in [0..13]`), top-to-center axis (`y < 14`), and left-to-center axis (`x < 14`) strictly transparent (`Alpha == 0`).
- [x] Requirement 3 (Composite `UILayer` & `UiCrosshair` Scene): Add a `UILayer` (`CanvasLayer`, `layer = 10`) child to `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn` (sibling to `Lvl01Showcase`) instantiating `src/Runtime/UI/Crosshair/UiCrosshair.tscn` paired with `src/Runtime/UI/Crosshair/UiCrosshair.cs`.
- [x] Requirement 4 (Exact `1:1` Center Placement & `Nearest` Filtering): Configure `UiCrosshair` (`TextureRect`) with `TextureFilter = CanvasItem.TextureFilterEnum.Nearest` (`texture_filter = 1`), `ExpandMode = TextureRect.ExpandModeEnum.KeepSize` (`32x32` native size), `StretchMode = TextureRect.StretchModeEnum.KeepCentered`, and centered anchors (`anchor_left = 0.5`, `anchor_top = 0.5`, `anchor_right = 0.5`, `anchor_bottom = 0.5`, `offset_left = -16.0`, `offset_top = -16.0`, `offset_right = 16.0`, `offset_bottom = 16.0`) so pixel midpoint `(16.0, 16.0)` locks to `(viewportWidth * 0.5f, viewportHeight * 0.5f)` across all window sizes.
- [x] Requirement 5 (Strict Input Pass-Through): Set `MouseFilter = Control.MouseFilterEnum.Ignore` (`mouse_filter = 2`) on `UiCrosshair` so `EntPlayerController._UnhandledInput` receives 100% of `InputEventMouseMotion` and `ui_pause_menu_toggle` events.
- [x] Requirement 6 (`IFeatureService` & Mouse-Capture Visibility): Add `[ExportGroup("UI & HUD")] [Export] public bool ShowCrosshair { get; set; } = true;` to `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` and `src/Runtime/FeatureConfig.tres`, expose `bool IsCrosshairEnabled { get; }` on `src/Runtime/Core/Services/Contracts/IFeatureService.cs` and `src/Runtime/Core/Services/Implementations/FeatureService.cs`, and hide `UiCrosshair` automatically when `HideWhenMouseVisible` is `true` and `Input.MouseMode != Input.MouseModeEnum.Captured`.
- [x] Requirement 7 (Pure C# Layout & PNG Mask Validator): Implement pure C# `src/Runtime/Scripts/Core/CrosshairLayout.cs` (`namespace Scripts.Core`, zero `Godot` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj`) computing centered `32x32` bounds `(CenterX - 16.0f, CenterY - 16.0f, 32.0f, 32.0f)` and visibility state, accompanied by `src/Runtime.Tests/CrosshairLayoutTests.cs` verifying both layout math and `IcnCrosshair.png` binary dimensions (`32x32`) plus quadrant alpha rules.
- [x] Requirement 8 (3D Untextured Preservation & Scoped 2D UI Exception): Keep 100% of 3D world geometry, `WorldEnvironment`, and `MdlFemaleBase.glb` materials completely untextured; record `doc/adr/ADR-0002-2d-hud-crosshair-png-exception.md` documenting the scoped 2D HUD `IcnCrosshair.png` exception to `ADR-0001` / `doc/10 Concept.md`, and update `audit_runtime_structure` in `helpers/e2e/checks/check_r3_godot.py` to whitelist `src/Runtime/assets/ui/IcnCrosshair.png` while continuing to forbid any 3D/material/shader textures; keep `./img/` and `doc/features/_Feature_Template.md` untouched.

## 🎨 UI/UX Design & Interactions
- **Pixel Topology (`32x32` RGBA `IcnCrosshair.png`):**
  - Canvas size: `32 x 32` pixels (`x in [0..31]`, `y in [0..31]`), lossless RGBA `.png`.
  - Exact geometric center `(16.0, 16.0)` sits at the center of the `2x2` apex (`x in [15..16]`, `y in [15..16]`):
    - **Right-to-Center Line:** `x in [15..29]`, `y in [15..16]` (`15 px` length, `2 px` thickness, matte off-white fill `RGBA(242, 245, 250, 235)`).
    - **Bottom-to-Center Line:** `x in [15..16]`, `y in [15..29]` (`15 px` length, `2 px` thickness, matte off-white fill `RGBA(242, 245, 250, 235)`).
    - **Contrast Outline:** `1 px` dark charcoal border (`RGBA(20, 20, 26, 175)`) along adjacent outer pixels (`x/y in [14..30]`) for legibility over both bright lit floors/walls and dark shadowed blocks.
    - **Transparent Quadrants:** All pixels with `x < 14` or `y < 14` (plus outer `1 px` safety ring `x == 0`, `y == 0`, `x == 31`, `y == 31`) have `RGBA(0, 0, 0, 0)`.

```text
32x32 Pixel Layout Schematic ('.' = Transparent, '#' = Fill, '+' = 1px Outline):

y=00..13 : ................................   (Top half completely open)
y=14     : ..............+++++++++++++++++.   (1px top outline along right arm)
y=15     : ..............+###############+.   (Center apex x=15..16 -> Right arm x=15..29)
y=16     : ..............+###############+.   (Exact midpoint (16.0, 16.0) inside x=15..16, y=15..16)
y=17..29 : ..............+##++++++++++++++.   (Bottom arm x=15..16 going down to y=29)
y=30     : ..............++++..............   (1px bottom cap outline)
y=31     : ................................   (1px transparent border margin)
```

- **Viewport Anchoring & Interaction States:**
  - Hosted at `SysMainGameWindow` -> `UILayer` (`CanvasLayer`, `layer = 10`) -> `UiCrosshair`.
  - **Captured First-Person Mode (`Input.MouseModeEnum.Captured`):** Visible at exact viewport center at `1:1` `32x32` pixel scale (`Nearest` filter); zero input interception (`MouseFilter = Ignore`).
  - **Visible Cursor Mode (`Input.MouseModeEnum.Visible`):** Hidden automatically when `Escape` (`ui_pause_menu_toggle`) or window focus loss releases the mouse cursor; restored immediately upon recapture.

## 💻 Technical Details
- **Tier-1 to Tier-2 Asset Pipeline:**
  - Tier-1 Generator & Master: `helpers/ui/generate_crosshair_png.py` and `res/ui/IcnCrosshair.png` (`32x32`, 8-bit/channel RGBA PNG).
  - Tier-2 Runtime Import: `src/Runtime/assets/ui/IcnCrosshair.png` (`res://assets/ui/IcnCrosshair.png`) imported by Godot 4.7.
- **Pure C# Layout Helper (`src/Runtime/Scripts/Core/`):**
  - `src/Runtime/Scripts/Core/CrosshairLayout.cs` (`namespace Scripts.Core`, zero `Godot` namespace dependency):
    - Constants `DefaultIconWidth = 32.0f`, `DefaultIconHeight = 32.0f`.
    - `CrosshairLayout.ComputeCenteredBounds(float viewportWidth, float viewportHeight, float iconWidth, float iconHeight)` returning `CrosshairBounds` (`CenterX`, `CenterY`, `OffsetLeft`, `OffsetTop`, `Width`, `Height`) with `float.IsFinite` and non-negative guards.
    - `CrosshairLayout.ShouldBeVisible(bool isFeatureEnabled, bool isMouseCaptured, bool hideWhenMouseVisible)`.
- **Feature Toggle Contracts & Configuration (`src/Runtime/`):**
  - `src/Runtime/Core/Services/Contracts/IFeatureService.cs`: `bool IsCrosshairEnabled { get; }`.
  - `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` & `src/Runtime/FeatureConfig.tres`: `ShowCrosshair = true` under `[ExportGroup("UI & HUD")]`.
  - `src/Runtime/Core/Services/Implementations/FeatureService.cs`: `"ShowCrosshair"` registered (`true` default) and exposed via `IsCrosshairEnabled`.
- **HUD Scene & Controller (`src/Runtime/`):**
  - `src/Runtime/UI/Crosshair/UiCrosshair.tscn` & `src/Runtime/UI/Crosshair/UiCrosshair.cs` (`namespace UI.Crosshair`):
    - `public partial class UiCrosshair : TextureRect` binding `Texture = res://assets/ui/IcnCrosshair.png`, `TextureFilter = TextureFilterEnum.Nearest`, `ExpandMode = ExpandModeEnum.KeepSize`, `StretchMode = StretchModeEnum.KeepCentered`, `MouseFilter = MouseFilterEnum.Ignore`, and centered anchors (`-16, -16` to `+16, +16`).
    - Resolves `IFeatureService` and `ILogService` via `ServiceLocator.Provider` in `_Ready()` (`!Engine.IsEditorHint()`).
    - Updates `this.Visible` in `_Process(double delta)` via `CrosshairLayout.ShouldBeVisible(...)` only when the visibility boolean transitions (zero per-frame allocations).
  - `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`:
    - Mounts `UILayer` (`CanvasLayer`, `layer = 10`) instantiating `res://UI/Crosshair/UiCrosshair.tscn`.
- **ADR & E2E Audit Alignment:**
  - `doc/adr/ADR-0002-2d-hud-crosshair-png-exception.md` documents the single `32x32` 2D HUD `IcnCrosshair.png` exception while preserving `ADR-0001`'s zero-texture rule across all 3D meshes, materials, and environments.
  - `helpers/e2e/checks/check_r3_godot.py` whitelists `src/Runtime/assets/ui/IcnCrosshair.png` and `src/Runtime/UI/Crosshair/UiCrosshair.tscn` while keeping any texture file or `StandardMaterial3D` texture property on 3D scenes/models a hard failure.

## 🧪 Testing Plan
- **Headless C# Unit & PNG Asset Tests (`dotnet test src\Runtime.sln -c Debug` & `Release`):**
  - `src/Runtime.Tests/CrosshairLayoutTests.cs` verifies:
    - Exact `32x32` centered placement at `1280x720` (`Center = (640, 360)`, `TopLeft = (624, 344)`), `1920x1080` (`TopLeft = (944, 524)`), `2560x1080` (`TopLeft = (1264, 524)`), odd dimensions (`1281x721`), and non-finite/negative input sanitization.
    - Full truth-table verification of `CrosshairLayout.ShouldBeVisible(...)`.
    - PNG binary header & RGBA pixel verification on `res/ui/IcnCrosshair.png` and `src/Runtime/assets/ui/IcnCrosshair.png` confirming `32x32` 8-bit RGBA format, opaque pixels along the right-to-center (`x in [15..29], y in [15..16]`) and bottom-to-center (`x in [15..16], y in [15..29]`) arms, and `Alpha == 0` across all top (`y < 14`) and left (`x < 14`) pixels.
  - `src/Runtime.Tests/CoreServicesTests.cs` verifies `FeatureService.IsCrosshairEnabled == true` and `FeatureService.IsFeatureEnabled("ShowCrosshair") == true` (`29/29` total tests passing).
- **Headless Godot Import, Build & Export Verification (`helpers\build.bat`):**
  - `dotnet build src\Runtime.sln -c Debug` and `ExportRelease` pass with `0` warnings and `0` errors.
  - `fgvm godot` headless import generates `src/Runtime/assets/ui/IcnCrosshair.png.import` and `.uid` files cleanly, and exports `bin/CI_Build/BodyFPS.exe` with exit code `0`.
- **Runtime & E2E Verification (`helpers/e2e/run_e2e.py` with `--tier all`):**
  - `67/67` E2E checks pass across Tiers 1–4, and in-game screenshots (`eye_level_straight.png`, `look_down_body.png`) render the `32x32` bottom-and-right crosshair centered on the viewport with unobstructed full-body visibility.

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD IcnCrosshair.png Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Baseline Specification: Full-Body First-Person Showcase](./2026-12-04_FullBodyFpsShowcase.md)
