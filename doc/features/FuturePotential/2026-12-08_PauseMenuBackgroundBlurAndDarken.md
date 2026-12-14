# Pause Menu Frosted Background Blur & Calibrated Darkening

* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)
* **Created:** 2026-12-08
* **Updated:** 2026-12-11
* **Requirements:** UI-PAUSE-BLUR-1 through UI-PAUSE-BLUR-7 (2D `CanvasItem` Frosted-Backdrop Screen-Space Blur & Darkening Shader, `BackBufferCopy` Viewport Capture, Calibrated Studio Slate Dimming Without Ghosting, `IFeatureService` Toggle & Flat-Scrim Fallback, Pure C# `PauseMenuState` Visual Profile Evaluation, Scoped 2D UI Shader ADR & 4-Tier E2E Verification)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Baseline Alignment:** `v1.0.0` expands `ScrPauseMenu` with desktop controls (`Sensitivity`, `Invert-Y`, `WindowMode`, `Reset Position`, `VersionFooter`) and introduces the sibling `ScrCharacterSelect` modal (`PauseModalView.CharacterSelect`), while automatically hiding `UiShowcaseOverlay` whenever paused. When implementing this feature, share or apply the frosted backdrop cleanly across both `PauseModalView.PauseRoot` and `PauseModalView.CharacterSelect`.

## 📖 Overview
Enhance the modal Pause Menu overlay (`src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` and `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`) so that opening the Pause Menu via `Escape` (`InputActions.UiPauseMenuToggle` / `ui_pause_menu_toggle`) **subtly blurs and darkens** the frozen background behind the centered `"PAUSED"` modal card (`ModalPanel`).

Empirical inspection of the current baseline (`v0.1.1+1000`) shows that `ScrPauseMenu` currently dims the viewport using only an unshaded full-rect `ColorRect` (`BackdropOverlay`, `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`, `lines 17–24`) set to flat `Color(0.094, 0.102, 0.122, 0.72)` with **zero spatial blur**:
1. **Unblurred High-Contrast Geometric Edges Behind `ModalPanel`:** In `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`, bright matte perimeter walls (`0.81` luminance), dark charcoal obstacle blocks (`0.36` luminance), and sharp `DirectionalLight3D` cast-shadow boundaries remain razor-sharp directly behind the `320 px` modal card (`PauseModalPanel` in `src/Runtime/UI/Themes/Default.tres`), competing visually with `"PAUSED"`, `"Resume"`, `"Character: Female/Male"`, and `"Quit"`.
2. **Heavy Flat Opacity Compensating for Missing Optical Depth Separation:** Because flat alpha dimming alone must suppress background edge distraction, `BackdropOverlay` currently blocks `72%` of scene light (`alpha = 0.72`), making the showcase room unnecessarily dark while still leaving hard geometric lines unsoftened.

Replacing the flat scrim with a subtle single-pass 2D `CanvasItem` screen-space Gaussian blur (`hint_screen_texture`) paired with calibrated Studio Slate darkening (`~48%` tint mix) establishes natural optical depth separation—keeping `Lvl01Showcase` and live `"Character: Female"` <-> `"Character: Male"` body swaps clearly recognizable behind a soft frosted-slate veil while incurring **`0.00 ms` GPU overhead** during active unpaused gameplay (`ScrPauseMenu.Visible == false`).

## 🎯 Goals & Use Cases
- **Goal 1 (Subtle Frosted Background Blur & Balanced Darkening):** Apply a soft, artifact-free screen-space blur (`DefaultBlurLod = 1.6`, `DefaultBlurRadiusPx = 4.5 px` 9-tap Gaussian kernel at `1280x720` reference resolution) combined with moderate Studio Slate darkening (`Color(0.075, 0.082, 0.102)`, `DefaultBlurDarkenAlpha = 0.48`) whenever `ScrPauseMenu` is open, softening sharp 3D room/shadow edges without smearing the background into an opaque wall.
- **Goal 2 (Zero Active-Gameplay Cost & Complete UI Encapsulation):** Confine the entire blur-and-darken pipeline inside `ScrPauseMenu` (`UILayer`) so `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn` and `src/Runtime/Entities/Player/EntPlayer.tscn` require zero scene or `WorldEnvironment` modifications, and hiding `ScrPauseMenu` on resume skips `BackBufferCopy` and shader execution completely (`0` draw calls while unpaused).
- **Goal 3 (Ghost-Free Single-Pass Compositing & Clean Flat-Scrim Fallback):** Composite darkening directly over the blurred screen sample at output `Alpha = 1.0` to prevent unblurred sharp background pixels from bleeding through (`blend_mix` double-image ghosting), and fall back deterministically to a standard unshaded `ColorRect` dark scrim (`DefaultFallbackDarkenAlpha = 0.62`) whenever `IFeatureService.IsPauseBackgroundBlurEnabled` is `false`.
- **Goal 4 (Strict `ADR-0001` Zero-3D-Texture Preservation & Pure C# Testability):** Keep 100% of 3D world meshes, character `.glb` rigs, `StandardMaterial3D` swatches, and skyboxes completely untextured and shader-free, cache all `StringName` shader parameter identifiers statically (`0` per-toggle interop allocations), and isolate all backdrop parameter clamping/fallback math in pure C# (`src/Runtime/Scripts/Core/PauseMenuState.cs`, zero `using Godot;` dependency) for headless `MSTest` verification.
- **Use Case A (Pausing First-Person Exploration in `Lvl01Showcase`):** While standing in front of `BlockChestPlatform` (`0.36` luma) framed against `WallNorth` (`0.81` luma) and angled floor shadows, the player presses `Escape`. `Lvl01Showcase` freezes immediately, `UiCrosshair` hides, the background behind `ModalPanel` softens slightly and dims by `~48%` toward deep Studio Slate, and `"Resume"` receives keyboard/mouse focus with crisp typographic contrast.
- **Use Case B (Live Character Variant Preview Through the Frosted Backdrop):** With `ScrPauseMenu` open, clicking `"Character: Female"` -> `"Character: Male"` swaps the active 3D player rig (`1.57 m` -> `1.72 m` eye height) in `Lvl01Showcase` (and any underlying HUD widgets such as `UiCharacterPortrait`). Because the blur and darkening are deliberately subtle, the camera eye-height shift and warm-to-cool clay silhouette change remain visibly perceptible behind the modal before the player presses `"Resume"` or `Escape`.
- **Use Case C (Feature-Flag Fallback to Unblurred Dark Scrim):** Setting `EnablePauseBackgroundBlur = false` in `src/Runtime/FeatureConfig.tres` detaches the `ShaderMaterial` from `BackdropOverlay` and renders a clean, zero-shader translucent dark scrim (`Color(0.075, 0.082, 0.102, 0.62)`), supporting performance bisecting and visual A/B comparison without restarting gameplay logic.

## 👥 Target Audience / User Roles
- **Showcase Players & Evaluators:** Experiencing improved modal readability and visual polish when pausing `BodyFPS` or switching character rigs via `Escape`.
- **UI & Rendering Engineers:** Maintaining clean `CanvasLayer` post-processing boundaries, centralized `Default.tres` Studio Slate color harmony, and headless-verifiable C# UI controllers.

## ⚙️ Functional Requirements
- [ ] **Requirement 1 (UI-PAUSE-BLUR-1 — Dedicated 2D `CanvasItem` Frosted-Backdrop Shader):** Author a colocated 2D screen-space post-processing shader `PauseBackdropBlur.gdshader` inside `src/Runtime/UI/Menus/PauseMenu/` (`res://UI/Menus/PauseMenu/PauseBackdropBlur.gdshader`, `shader_type canvas_item;`):
  - Declare `uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear_mipmap;` as its sole sampler uniform (zero external texture assets or procedural noise maps).
  - Expose clamped uniforms `uniform float blur_lod : hint_range(0.0, 4.0) = 1.6;`, `uniform float blur_radius_px : hint_range(0.0, 16.0) = 4.5;`, and `uniform vec4 darken_tint : source_color = vec4(0.075, 0.082, 0.102, 0.48);`.
  - Sample a symmetric 9-tap Gaussian kernel (center weight `0.25`, 4 cardinal taps at `1.0 * radius` weight `0.125` each, 4 diagonal taps at `0.7071 * radius` weight `0.0625` each, scaled by `SCREEN_PIXEL_SIZE * blur_radius_px` and clamped safely inside `[SCREEN_PIXEL_SIZE * 0.5, vec2(1.0) - SCREEN_PIXEL_SIZE * 0.5]` to prevent edge wrap/bleed) using `textureLod(screen_texture, uv, blur_lod)`.
  - Output `COLOR = vec4(mix(blurred_rgb, darken_tint.rgb, clamp(darken_tint.a, 0.0, 1.0)), 1.0);` so darkening is composited cleanly in a single pass with zero sharp-background ghost bleed.
- [ ] **Requirement 2 (UI-PAUSE-BLUR-2 — `BackBufferCopy` & `ScrPauseMenu.tscn` Hierarchy Update):** Update `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` (`process_mode = 3`):
  - Insert a `BackBufferCopy` node (`name="BackdropBufferCopy"`, `copy_mode = 2` / `Viewport`) as the first child of `ScrPauseMenu` immediately ahead of `BackdropOverlay` so `hint_screen_texture` captures both the frozen 3D `Lvl01Showcase` framebuffer and any visible `UILayer` HUD widgets rendered below `ScrPauseMenu` (preventing `BackdropOverlay`'s opaque shader output from erasing underlying `UILayer` controls).
  - Bind a `SubResource("ShaderMaterial_PauseBackdrop")` referencing `res://UI/Menus/PauseMenu/PauseBackdropBlur.gdshader` to `BackdropOverlay` (`ColorRect`, full-rect `anchors_preset = 15`, `mouse_filter = 0` / `Stop` to block stray clicks behind the modal), keeping `CenterContainer/ModalPanel` (`PauseModalPanel` from `src/Runtime/UI/Themes/Default.tres`) rendered sharp and unblurred above `BackdropOverlay`.
  - Maintain **zero** inline `theme_override_*` attributes in `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`.
- [ ] **Requirement 3 (UI-PAUSE-BLUR-3 — `IFeatureService` & `FeatureConfig` Toggle):**
  - Add `[Export] public bool EnablePauseBackgroundBlur { get; set; } = true;` under `[ExportGroup("UI & HUD")]` in `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` and serialize `EnablePauseBackgroundBlur = true` in `src/Runtime/FeatureConfig.tres`.
  - Expose `bool IsPauseBackgroundBlurEnabled { get; }` (plus `"EnablePauseBackgroundBlur"` dictionary key defaulting to `true` in both loaded and headless fallback branches) on `src/Runtime/Core/Services/Contracts/IFeatureService.cs` and `src/Runtime/Core/Services/Implementations/FeatureService.cs`, and update `doc/91 Feature Toggles.md`.
- [ ] **Requirement 4 (UI-PAUSE-BLUR-4 — Pure C# Backdrop Visual Profile in `PauseMenuState`):** Extend `src/Runtime/Scripts/Core/PauseMenuState.cs` (`namespace Scripts.Core`, zero `using Godot;` dependency) with an immutable `readonly struct PauseBackdropVisualProfile` and `PauseMenuState.ResolveBackdropVisualProfile(...)`:
  - Define canonical constants: `DefaultBlurLod = 1.6f` (`[0.0f, 4.0f]`), `DefaultBlurRadiusPx = 4.5f` (`[0.0f, 16.0f]`), `DefaultBackdropTintR = 0.075f`, `DefaultBackdropTintG = 0.082f`, `DefaultBackdropTintB = 0.102f`, `DefaultBlurDarkenAlpha = 0.48f`, and `DefaultFallbackDarkenAlpha = 0.62f` (`[0.0f, 0.95f]`).
  - Sanitize all `NaN` / `±Infinity` / out-of-range inputs deterministically.
  - Return `UseBlurShader = true` with `(EffectiveBlurLod, EffectiveBlurRadiusPx, EffectiveDarkenAlpha)` when `isMenuOpen && isBlurFeatureEnabled && (effectiveLod > 0.0f || effectiveRadius > 0.0f)`, and `UseBlurShader = false` with `EffectiveDarkenAlpha = sanitizedFallbackAlpha` (`EffectiveBlurLod = 0.0f`, `EffectiveBlurRadiusPx = 0.0f`) when `isBlurFeatureEnabled == false` or both blur parameters are `0.0f`.
- [ ] **Requirement 5 (UI-PAUSE-BLUR-5 — `ScrPauseMenuController` Parameter Sync & Zero-Allocation `StringName` Caching):** Extend `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`:
  - Expose `[ExportGroup("Backdrop Visuals")]` tuning properties initialized to `PauseMenuState` defaults: `BlurLod` (`1.6f`), `BlurRadiusPx` (`4.5f`), `BlurDarkenAlpha` (`0.48f`), `FallbackDarkenAlpha` (`0.62f`), and `BackdropTintColor` (`new Color(0.075f, 0.082f, 0.102f, 1.0f)`).
  - Pre-allocate `private static readonly StringName BlurLodParam = new StringName("blur_lod");`, `BlurRadiusPxParam = new StringName("blur_radius_px");`, and `DarkenTintParam = new StringName("darken_tint");` to avoid per-open native `StringName` allocations (`[MAJ-02]`).
  - Synchronize `BackdropBufferCopy.Visible`, `BackdropOverlay.Material`, `ShaderMaterial` uniforms, and fallback `BackdropOverlay.Color` inside `ApplyBackdropVisualState()` during `_Ready()` and `OpenMenu()` so toggling `IFeatureService.IsPauseBackgroundBlurEnabled` or inspector properties switches cleanly between frosted-blur darkening and flat-color darkening without double-multiplying alpha.
- [ ] **Requirement 6 (UI-PAUSE-BLUR-6 — Scoped 2D UI Screen-Blur ADR & Static E2E Audit Alignment):**
  - Author a new sequential ADR under `doc/adr/` (`ADR-*-2d-pause-menu-screen-blur-shader-exception.md`) recording the narrow 2D UI exception to `ADR-0001` / `ADR-0002` for `res://UI/Menus/PauseMenu/PauseBackdropBlur.gdshader` (`hint_screen_texture` only) and `ShaderMaterial` on `ScrPauseMenu.tscn/BackdropOverlay`.
  - Update `audit_runtime_structure` in `helpers/e2e/checks/check_r3_godot.py` (`lines 170–190`) to whitelist `ShaderMaterial` exclusively in `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` (and `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`) and `sampler2D` exclusively when declared with `hint_screen_texture` inside `res://UI/Menus/PauseMenu/PauseBackdropBlur.gdshader`, continuing to fail hard on any external texture file, 3D `ShaderMaterial`, procedural noise texture, or non-screen `sampler2D`.
- [ ] **Requirement 7 (UI-PAUSE-BLUR-7 — Explicit Out-of-Scope Boundaries & Standards Compliance):**
  - **Explicitly Out of Scope:** Blurring `ModalPanel` itself (only the background *behind* `ModalPanel` is blurred), 3D `WorldEnvironment` / `CameraAttributesPractical` Depth-of-Field mutation during active gameplay, animated vignette/chromatic-aberration/grain shaders, audio low-pass filtering while paused, pause-menu slider settings sub-screens, modifications to `./img/`, or edits to `doc/**/_*_Template.md`.
  - **Standards Preservation:** Enforce `#nullable enable`, Allman braces, single `result` return variable, explicit `this.` qualifiers, `#region` wrappers, complete XML docs, and `//Do nothing` empty branches across all modified C# files.

## 🎨 UI/UX Design & Interactions

### 1. Visual Layering & Luminance Contrast Hierarchy (`1280x720` Reference)

```text
SysMainGameWindow (Node3D — Always)
├── Lvl01Showcase (Node3D — Pausable, frozen when ScrPauseMenu is open)
│     3D Untextured Room: Walls (0.79 luma), Clay Character (0.70 luma),
│     Floor (0.64 luma), Slate/Charcoal Obstacles (0.36–0.48 luma)
└── UILayer (CanvasLayer — Always, layer = 10)
    ├── UiCrosshair (Hidden while paused)
    ├── [Optional HUD Widgets — Captured into backbuffer before pause backdrop]
    └── ScrPauseMenu (Control — Full-Rect, Visible only when paused)
        ├── BackdropBufferCopy (BackBufferCopy — copy_mode = Viewport)
        ├── BackdropOverlay (ColorRect — Full-Rect, ShaderMaterial: PauseBackdropBlur.gdshader)
        │     9-tap Gaussian + Mip LOD 1.6 (4.5 px radius)
        │     + 48% Studio Slate Darken Mix -> RGB(0.075, 0.082, 0.102) at Output Alpha = 1.0
        └── CenterContainer (Full-Rect, Ignore mouse)
            └── ModalPanel (PanelContainer — "PauseModalPanel", min 320 px wide, 100% sharp)
                └── ContentLayout ("PauseMenuVBox")
                    ├── TitleLabel ("PAUSED" — 24 pt off-white #E6EDF3)
                    ├── HeaderSeparator (1 px slate rule)
                    ├── ResumeButton ("Resume" — initial focus)
                    ├── CharacterButton ("Character: Female" / "Character: Male")
                    └── QuitButton ("Quit")
```

| Visual Parameter | Previous Baseline (`v0.1.1`) | Proposed Blur + Darken Default | Flat-Scrim Fallback (`Blur Disabled`) | Perceptual Effect on `Lvl01Showcase` |
|---|---|---|---|---|
| **Spatial Blur** | None (`0.0 px`, `LOD 0.0`) | `LOD 1.6` + `4.5 px` 9-tap Gaussian | None (`ShaderMaterial` detached) | Softens hard 3D block/wall/shadow edges into a gentle frosted backdrop while keeping room shapes & character swaps recognizable |
| **Darken Tint RGB** | `(0.094, 0.102, 0.122)` | `(0.075, 0.082, 0.102)` | `(0.075, 0.082, 0.102)` | Deep cool Studio Slate harmonized with `Default.tres` `PauseModalPanel` `(0.129, 0.145, 0.169)` |
| **Darken Strength (`α`)** | `0.72` (flat alpha) | `0.48` (composited over blurred RGB) | `0.62` (standard `ColorRect` alpha) | Reduces bright `0.79`-luma walls to `~0.45` luma (`~43%` darker) without crushing mid-tones into near-black |
| **`ModalPanel` Clarity** | Sharp (`0.96` panel alpha) | **100% Sharp** (drawn above `BackdropOverlay`) | **100% Sharp** | Crisp `> 10:1` button/title text legibility and clear focal elevation above the softened world |
| **Unpaused GPU Cost** | `0.00 ms` (`visible = false`) | **`0.00 ms`** (`visible = false`) | **`0.00 ms`** (`visible = false`) | Zero backbuffer copy and zero fragment shader execution during active FPS gameplay |

### 2. Pause Backdrop Rendering & Fallback Pipeline

```mermaid
flowchart LR
    Esc["Escape (ui_pause_menu_toggle)"] --> Win["SysMainGameWindow.ApplyPauseMenuState(true)"]
    Win --> PauseSvc["IPauseService.SetSystemPause(true) -> SceneTree.Paused = true"]
    Win --> Open["ScrPauseMenuController.OpenMenu()"]
    Open --> Eval["PauseMenuState.ResolveBackdropVisualProfile(...)"]
    Eval -->|"IsPauseBackgroundBlurEnabled == true"| ShaderMode["Enable BackdropBufferCopy + Bind ShaderMaterial (LOD 1.6, 4.5 px, 48% Slate Mix, Alpha 1.0)"]
    Eval -->|"IsPauseBackgroundBlurEnabled == false"| FallbackMode["Disable BackdropBufferCopy + Detach Material + ColorRect(0.075, 0.082, 0.102, 0.62)"]
    ShaderMode --> Modal["Render Crisp ModalPanel (PAUSED / Resume / Character / Quit)"]
    FallbackMode --> Modal
```

## 💻 Technical Details

### 1. Architecture Trade-Off: 2D `CanvasItem` `hint_screen_texture` Shader vs. 3D `CameraAttributesPractical` DOF
Two Godot `4.7.2` (`Forward Plus`) mechanisms were evaluated:
- **Option A (Chosen — Self-Contained 2D `CanvasItem` `hint_screen_texture` Shader on `ScrPauseMenu/BackdropOverlay`):**
  - **Pros:** 100% encapsulated inside `src/Runtime/UI/Menus/PauseMenu/`; zero coupling to `Lvl01Showcase.tscn`, `WorldEnvironment`, or `EntPlayer/Camera3D`; uniformly softens both 3D geometry and the `4.0 m` wall-to-sky horizon boundary (`background_color = Color(0.76, 0.80, 0.85)`) without depth-discontinuity halos; blurs underlying HUD widgets consistently via `BackBufferCopy`; incurs `0.00 ms` overhead when `ScrPauseMenu.Visible == false`.
  - **Cons:** Requires a narrowly path-scoped ADR exception and `check_r3_godot.py` whitelist entry for one UI `.gdshader` using `hint_screen_texture`.
- **Option B (Considered Alternative — 3D `CameraAttributesPractical` Far-DOF Blur + 2D `ColorRect` Darkening):**
  - **Pros:** Uses built-in 3D camera attributes (`dof_blur_far_enabled = true`, `dof_blur_far_distance = 0.01`, `dof_blur_amount = 0.08`) with zero `.gdshader` files.
  - **Cons:** Couples UI pause presentation to 3D `WorldEnvironment` / `Camera3D` lifecycle across scene boundaries, leaves 2D HUD widgets unblurred beneath the dark scrim, and depends on Forward+ / Mobile 3D DOF post-processing settings.

### 2. Single-Pass Ghost-Free Fragment Shader Formulation (`PauseBackdropBlur.gdshader`)
On a Godot 4 `ColorRect`, returning translucent `COLOR.a < 1.0` from a `hint_screen_texture` shader causes standard `blend_mix` compositing to blend the blurred pixel against the *unblurred* framebuffer behind it:
$$C_{\text{ghosted}} = \alpha \cdot \operatorname{mix}(B_{\text{blur}}, T_{\text{rgb}}, \alpha) + (1 - \alpha) \cdot B_{\text{sharp}}$$
which leaks $(1 - \alpha)$ of sharp high-contrast wall/block edges through the blur. To eliminate ghosting completely:
1. Keep `BackdropOverlay.Color = Color(1.0, 1.0, 1.0, 1.0)` whenever `UseBlurShader == true` (and ignore vertex `COLOR` modulation inside `fragment()`).
2. Compute the 9-tap mip-assisted Gaussian blur $B_{\text{blur}}$ from `screen_texture` using UV coordinates clamped to `[0.5 * SCREEN_PIXEL_SIZE, 1.0 - 0.5 * SCREEN_PIXEL_SIZE]`:
   $$B_{\text{blur}} = \frac{1}{4} S(0, 0) + \frac{1}{8}\sum_{k \in \{(\pm r, 0), (0, \pm r)\}} S(k) + \frac{1}{16}\sum_{d \in \{(\pm \frac{r}{\sqrt{2}}, \pm \frac{r}{\sqrt{2}})\}} S(d)$$
   where $S(\Delta) = \operatorname{textureLod}(\text{screen\_texture}, \operatorname{clamp}(\text{SCREEN\_UV} + \Delta \cdot \text{SCREEN\_PIXEL\_SIZE}), \text{blur\_lod}).\text{rgb}$.
3. Apply darkening and output opaque alpha in one pass:
   $$C_{\text{out}} = \operatorname{mix}\bigl(B_{\text{blur}},\, T_{\text{rgb}},\, \alpha_{\text{darken}}\bigr), \quad \text{COLOR} = \operatorname{vec4}(C_{\text{out}},\, 1.0)$$
   Notice that at `blur_lod = 0.0` and `blur_radius_px = 0.0`, $B_{\text{blur}} = B_{\text{sharp}}$, making the formula mathematically identical to standard `ColorRect` alpha darkening while remaining completely ghost-free for all `blur > 0`.

### 3. Pure C# Backdrop Profile Contract (`src/Runtime/Scripts/Core/PauseMenuState.cs`)
- Add `public readonly struct PauseBackdropVisualProfile` in `namespace Scripts.Core` (linked into `src/Runtime.Tests/Runtime.Tests.csproj` with zero `Godot` assembly reference):
  - Properties: `bool IsVisible`, `bool UseBlurShader`, `float EffectiveBlurLod`, `float EffectiveBlurRadiusPx`, `float TintR`, `float TintG`, `float TintB`, `float EffectiveDarkenAlpha`.
  - Static helper `PauseMenuState.ComputeDarkenedLuminance(float sourceLuminance, float tintLuminance, float darkenAlpha)` for deterministic contrast assertions in unit tests.
  - Static resolver `PauseMenuState.ResolveBackdropVisualProfile(bool isMenuOpen, bool isBlurFeatureEnabled, float requestedBlurLod = DefaultBlurLod, float requestedBlurRadiusPx = DefaultBlurRadiusPx, float requestedDarkenAlpha = DefaultBlurDarkenAlpha, float requestedFallbackAlpha = DefaultFallbackDarkenAlpha)` sanitizing non-finite values back to safe defaults and clamping each parameter to its legal domain.

### 4. `ScrPauseMenuController` Lifecycle & Resource Hygiene (`src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`)
- Cache `this._backdropBufferCopy` (`GetNodeOrNull<BackBufferCopy>("BackdropBufferCopy")`), `this._backdropOverlay` (`GetNodeOrNull<ColorRect>("BackdropOverlay")`), and the authored `ShaderMaterial` reference (`this._backdropShaderMaterial`) once in `_Ready()`.
- When `profile.UseBlurShader == true`:
  - Enable `this._backdropBufferCopy.Visible = true`.
  - Restore `this._backdropOverlay.Material = this._backdropShaderMaterial` and `this._backdropOverlay.Color = Colors.White`.
  - Push `EffectiveBlurLod`, `EffectiveBlurRadiusPx`, and `new Color(TintR, TintG, TintB, EffectiveDarkenAlpha)` via cached `static readonly StringName` uniform keys.
- When `profile.UseBlurShader == false`:
  - Set `this._backdropBufferCopy.Visible = false`.
  - Detach `this._backdropOverlay.Material = null` and assign `this._backdropOverlay.Color = new Color(TintR, TintG, TintB, EffectiveDarkenAlpha)`.

## 🧪 Testing Plan
- **Headless C# Unit & Scene Contract Tests (`dotnet test src\Runtime.sln -c Release`):**
  - Extend `src/Runtime.Tests/PauseMenuTests.cs` to verify:
    - `PauseMenuState.ResolveBackdropVisualProfile(...)` returns `UseBlurShader == true`, `EffectiveBlurLod == 1.6f`, `EffectiveBlurRadiusPx == 4.5f`, and `EffectiveDarkenAlpha == 0.48f` by default when open and enabled.
    - Disabling `isBlurFeatureEnabled` switches `UseBlurShader` to `false`, zeroes `EffectiveBlurLod` and `EffectiveBlurRadiusPx`, and selects `EffectiveDarkenAlpha == 0.62f`.
    - Zeroing both `requestedBlurLod` and `requestedBlurRadiusPx` (`0.0f`) cleanly bypasses the shader (`UseBlurShader == false`).
    - Non-finite (`float.NaN`, `float.PositiveInfinity`, `float.NegativeInfinity`) and out-of-range inputs (`< 0.0f`, `> Max`) sanitize and clamp deterministically, and `ComputeDarkenedLuminance(...)` confirms bright `0.79` wall luminance dims into `[0.35, 0.50]` while preserving `ModalPanel` separation.
    - On-disk contract verification of `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` and `PauseBackdropBlur.gdshader`: asserts `BackdropBufferCopy` (`BackBufferCopy`) precedes `BackdropOverlay`, `PauseBackdropBlur.gdshader` uses `shader_type canvas_item;` and `hint_screen_texture` with zero external texture resources, and `ScrPauseMenu.tscn` contains zero `theme_override_*` attributes.
  - Extend `src/Runtime.Tests/CoreServicesTests.cs` to verify `IFeatureService.IsPauseBackgroundBlurEnabled == true` and `IsFeatureEnabled("EnablePauseBackgroundBlur") == true`.
- **Headless Godot Import, Build & Windows Export (`helpers/build.bat`):**
  - Confirm `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` complete with `0` warnings and `0` errors.
  - Run `fgvm godot --headless --editor --quit` and export `bin/CI_Build/BodyFPS.exe` with zero shader compilation warnings or errors.
- **Automated 4-Tier E2E Runtime & Pixel-Variance Verification (`helpers/e2e/run_e2e.py`):**
  - Confirm `audit_runtime_structure` (`helpers/e2e/checks/check_r3_godot.py`) passes with zero unauthorized texture files and zero 3D `ShaderMaterial` leaks.
  - Extend `helpers/e2e/godot/e2e_probe.gd` to capture and compare viewport pixels across an high-contrast 3D wall/block boundary (`WallNorth` vs. `BlockChestPlatform` outside `ModalPanel`'s central bounding box) immediately before pressing `Escape`, while `ScrPauseMenu` is open, and immediately after resuming:
    1. **Darkening Assertion:** Mean outer-region pixel luminance while paused is measurably lower (`~35%–55%` darker) than the unpaused frame at the identical camera pose.
    2. **Spatial Blur Assertion:** Edge gradient / Laplacian variance across the outer 3D block-to-wall boundary while paused is measurably lower (softer spatial transition) than the sharp unpaused edge gradient, while pixels inside `ModalPanel` (`TitleLabel` / `ResumeButton`) retain sharp high-contrast edges.
    3. **Clean Recovery Assertion:** Pressing `Escape` / `"Resume"` restores unpaused luminance, sharp edge gradients, `UiCrosshair` visibility, and `Input.MouseModeEnum.Captured`.

## ❓ Open Design Questions for Review
1. **Blur & Darkening Strength Tuning:** Are the proposed subtle defaults—**`BlurLod = 1.6` + `4.5 px` 9-tap Gaussian radius** (`1280x720` reference) paired with **`48%` Studio Slate darkening (`alpha = 0.48`)**—the right visual balance for *"blur and darken a bit"* (noticeably softer and darker than live gameplay, yet lighter than the current unblurred `0.72`-alpha scrim so character model swaps stay easy to see), or do you prefer a slightly stronger darken (e.g., `0.55–0.60`) or stronger blur (`6.0–8.0 px`)?
2. **Instant Activation vs. Short Fade-In:** Should the blur and darkening engage **instantaneously (`0.0 s`)** on the exact frame `Escape` opens `ScrPauseMenu` (proposed default: zero visual latency, crisp rapid-toggle feel, and deterministic single-frame E2E capture), or animate smoothly from `0 -> target` over an unscaled `0.12 s` tween (`ProcessMode = Always`)?
3. **HUD Layer Blur Scope (`BackBufferCopy` Placement):** Should `ScrPauseMenu`'s blur and darkening cover **everything behind the Pause Menu**—both the 3D `Lvl01Showcase` world and any active gameplay HUD widgets in `UILayer` (such as the proposed corner `UiCharacterPortrait` via `BackdropBufferCopy`, keeping `ModalPanel` as the sole sharp foreground element)—or blur **only the 3D world** while leaving corner HUD widgets unblurred? *(Proposed default: blur and darken everything behind `ScrPauseMenu` via `BackdropBufferCopy`.)*
4. **2D `CanvasItem` Shader (`ADR` Exception) vs. 3D `CameraAttributesPractical` DOF:** Do you approve the self-contained 2D `CanvasItem` `hint_screen_texture` shader on `ScrPauseMenu/BackdropOverlay` (with a narrow path-scoped `doc/adr/` exception matching `ADR-0002`), or would you prefer driving Godot 4.7's built-in 3D `CameraAttributesPractical` Depth-of-Field blur on `WorldEnvironment` so zero `.gdshader` files are added to `src/Runtime/`? *(Proposed default: self-contained 2D `CanvasItem` shader inside `src/Runtime/UI/Menus/PauseMenu/`.)*

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Viewport Scaling & Pure C# `Scripts.Core` Boundary](../../20%20Technical%20Concept.md)
- [42 Game Services — `ServiceLocator`, `IPauseService` & `IFeatureService`](../../42%20Game%20Services.md)
- [50 Art Style — Zero-Texture 3D Matte Swatches & Luminance Hierarchy](../../50%20Art%20Style.md)
- [57 Key Bindings — `ui_pause_menu_toggle` (`Escape`) Governance](../../57%20Key%20Bindings.md)
- [71 Game Scene Setup — `SysMainGameWindow` & `UILayer` Composite Hierarchy](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig.tres` & `IFeatureService` Registry](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Mandatory `Scr` Colocation & `doc/features/` Lifecycle](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented Pause Menu Specification: Escape Modal Pause Menu (`Resume` & `Quit`)](../implemented/2026-12-06_EscapePauseMenu.md)
- [Implemented Character Variant Specification: Runtime Character Model Selection](../implemented/2026-12-07_CharacterModelSelection.md)
- [Reviewed HUD Specification: Corner Character Portrait HUD](./2026-12-08_CornerCharacterPortraitHud.md)
- [Runtime & Core Services Architectural Code Review](../implemented/2026-12-08_GeneralArchitecture_CodeReviewResults.md)
