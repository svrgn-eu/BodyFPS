# Corner Character Portrait HUD (Live `3D` `SubViewport` Alpha-Cutout Bust & Styled Backdrop)

* **Status:** Future Potential (Deferred Post-v1.0.0 Roadmap)
* **Created:** 2026-12-08
* **Updated:** 2026-12-11
* **Requirements:** HUD-2.1 through HUD-2.8 (Live `128x128` `SubViewportContainer` + `OwnWorld3D` Alpha-Cutout 3D Render, Dual Model Feed across Facially Rigged Portrait Bust & In-Game Player Rig, `Head`-Tracked Framing, `Default.tres` Layered Slate Backdrop, Live `ICharacterSelectionService` Sync & Headless `MSTest` / E2E Verification)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)
* **v1.0.0 Baseline Alignment:** `v1.0.0` validates the zero-texture `SubViewportContainer` + `OwnWorld3D` (`TransparentBg = true`, `Msaa4X`) live 3D rendering pattern in `ScrCharacterSelect.tscn`, upgrades `ICharacterSelectionService` to string-keyed `ProfileChanged` events (`CharacterCatalog`), and places `UiShowcaseOverlay` in `TopLeft` (`F1`) and `TopRight` (`F3`)—leaving `HudCorner.BottomLeft` completely clear for `UiCharacterPortrait`.

## 📖 Overview
Add a corner HUD character portrait widget (`UiCharacterPortrait`) mounted inside `UILayer` (`CanvasLayer`, `layer = 10`) on `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn` that displays a **live real-time 3D render of the character's head-and-shoulders bust** cut out via a transparent-background `SubViewportContainer` + `SubViewport` (`OwnWorld3D = true`, `TransparentBg = true`, `128x128 px`, `4x` 3D MSAA) and composited directly over a **procedural geometric UI background card** (`StyleBoxFlat` variations in `src/Runtime/UI/Themes/Default.tres`) anchored in the **Bottom-Left** corner.

To support rich facial animation without bloating the first-person physics rig—while also working out of the box with the active gameplay character rigs—`UiCharacterPortrait` implements a **switchable dual-source 3D model feed (`PortraitModelSourceMode`)**:
1. **Dedicated Facially Rigged Portrait Bust (`MdlPortraitFemale.glb` / `MdlPortraitMale.glb` from `res/models/portraits/`):** Supports bone-driven facial rigs (Blender Rigify `faces.super_face` deform bones) and/or glTF morph-target Shape Keys (`blink`, `jaw`, `brow`, `effort`) with live micro-expressions, eye blinks, and exertion reactions.
2. **In-Game Player Model Feed / Automatic Fallback (`MdlFemaleBase.glb` / `MdlMaleBase.glb`):** Can switch directly to (or automatically fall back to when no dedicated bust `.glb` is staged) a visual-only instance of the active in-game player model with **both `HeadMesh` and `BodyMesh` visible** (`ShadowCastingSetting.On`, overriding the main world's `ShadowsOnly` FPV head suppression), live locomotion/idle breathing sync, and `Head`-bone-tracked camera framing so crouching (`CrouchIdle` / `CrouchWalk`) never drops the character out of the portrait frame.

Because Godot's `SubViewportContainer` composites its child `SubViewport` natively without `ViewportTexture` or `.png` files and all 3D bust meshes use untextured matte clay (`MatFemaleClay` / `MatMaleClay`), this architecture preserves **100% compliance with `ADR-0001`, `ADR-0002`, and `check_r3_godot.py`** with zero new texture exceptions.

## 🎯 Goals & Use Cases
- **Goal 1 (Live 3D Alpha-Cutout Portrait via Isolated `OwnWorld3D` `SubViewport`):** Render a real-time `128x128 px` 3/4 head-and-shoulders 3D bust (`~22°` yaw, `35°` portrait lens, calibrated 3-point studio rim lighting) inside a private `World3D` (`OwnWorld3D = true`, `TransparentBg = true`, `Msaa3D = Msaa4X`) so 100% of pixels outside the character silhouette composite with `Alpha == 0` over the UI background card—completely isolated from `Lvl01Showcase` walls, room shadows, and main-camera `HeadMesh` `ShadowsOnly` hiding.
- **Goal 2 (Flexible Model Source — Dedicated Facially Rigged Bust or In-Game Player Model):** Support feeding the live portrait either from standalone facially rigged portrait bust assets (`res/models/portraits/PortraitBustFemale.blend` & `PortraitBustMale.blend` -> `res://assets/models/MdlPortraitFemale.glb` & `MdlPortraitMale.glb`) **or** directly from the in-game player rigs (`res://assets/models/MdlFemaleBase.glb` & `MdlMaleBase.glb`) via `[Export] PortraitModelSourceMode` (`AutoDedicatedBustOrPlayerModel` default).
- **Goal 3 (Contrasting Layered UI Background & Zero Texture Leaks):** Frame the live transparent 3D cutout inside a two-layer `StyleBoxFlat` badge defined strictly in `src/Runtime/UI/Themes/Default.tres` (`HudPortraitPanel` outer slate card + `HudPortraitBackdrop` mid-slate stage with `2 px` steel-blue bottom accent border and flush bottom torso alignment), requiring zero `.png` textures, zero `ViewportTexture` resources, and zero inline `theme_override_*` clutter.
- **Goal 4 (Bottom-Left Placement, Live Variant Sync & Pure C# Testability):** Anchor the `136x136 px` card in `HudCorner.BottomLeft` (`20 px` safe margin), keep it visible beneath `ScrPauseMenu`'s `0.72`-alpha dim overlay (`HideWhenPaused = false`) so toggling `"Character: Female"` <-> `"Character: Male"` swaps the live 3D bust immediately, and isolate all layout, camera-framing, source-resolution, and expression-state math in pure C# (`src/Runtime/Scripts/Core/PortraitHudLayout.cs`).
- **Use Case A (Live First-Person Character & Facial Presence):** While moving, sprinting, crouching, or jumping through `Lvl01Showcase`, the player sees a live, breathing 3D clay bust of their character in the bottom-left corner—displaying idle breathing, periodic blinks/micro-expressions (when facially rigged), and head/shoulder motion while keeping center `UiCrosshair`, upper horizon sightlines, and bottom-right held-weapon space unobstructed.
- **Use Case B (Seamless Switch Between Dedicated Facial Bust & In-Game Player Rig):** During development or via Inspector configuration (`PortraitModelSourceMode`), engineers can run with the in-game `MdlFemaleBase.glb` / `MdlMaleBase.glb` player models immediately, drop in facially rigged `MdlPortraitFemale.glb` / `MdlPortraitMale.glb` busts under `src/Runtime/assets/models/` for automatic promotion, or force `InGamePlayerModel` if facial rigging is later merged directly into the full-body player `.blend` pipeline.
- **Use Case C (Real-Time Pause-Menu Variant Toggle):** Pressing `Escape` opens `ScrPauseMenu`; clicking `"Character: Female"` -> `"Character: Male"` swaps both `EntPlayer` in `Lvl01Showcase` and the live 3D bust inside `UiCharacterPortrait` on the exact same frame (`MatFemaleClay` <-> `MatMaleClay`), visible live in the bottom-left corner before resuming gameplay.

## 👥 Target Audience / User Roles
- **Showcase Players & Evaluators:** Experiencing continuous live 3D character identity, sculptural head/shoulder proportions, clay swatch differentiation, and dynamic facial/postural feedback alongside the first-person viewport.
- **Character Artists & Gameplay/UI Engineers:** Authoring facially rigged untextured clay portrait busts in Blender 5.3 (`res/models/portraits/`) or switching cleanly to the shared 51-bone in-game player rigs without modifying HUD scene wiring.

## ⚙️ Functional Requirements
- [ ] **Requirement 1 (HUD-2.1 — Switchable Dual-Source 3D Model Feed: Dedicated Facial Bust or In-Game Player Rig):** Implement `PortraitModelSourceMode` (`AutoDedicatedBustOrPlayerModel = 0`, `InGamePlayerModel = 1`, `DedicatedPortraitBust = 2`) on `UiCharacterPortrait`:
  - **Dedicated Portrait Bust Path:** Resolves `res://assets/models/MdlPortraitFemale.glb` and `res://assets/models/MdlPortraitMale.glb` (exported with `export_yup=True`, `export_skins=True`, `export_morph=True`, `export_animations=True`, and zero textures from Tier-1 `res/models/portraits/PortraitBustFemale.blend` and `res/models/portraits/PortraitBustMale.blend`), supporting dedicated facial deform bones (Rigify `super_face` / jaw / eye / brow / lid / lip chains) and/or glTF morph-target blendshapes (`MeshInstance3D` blend shapes).
  - **In-Game Player Model Path & Fallback:** Resolves `res://assets/models/MdlFemaleBase.glb` (`1.70 m`, `MatFemaleClay`) and `res://assets/models/MdlMaleBase.glb` (`1.85 m`, `MatMaleClay`) whenever `PortraitModelSourceMode == InGamePlayerModel` or when `AutoDedicatedBustOrPlayerModel` detects that dedicated portrait `.glb` files are not yet staged.
  - **Portrait Mesh Visibility Normalization:** Strip/disable any physics/collision nodes if present on instanced scenes and enforce `GeometryInstance3D.ShadowCastingSetting.On` and `Visible = true` across **all** child `MeshInstance3D` nodes (specifically ensuring `HeadMesh` is fully visible inside the portrait `SubViewport` rather than `ShadowsOnly`).
- [ ] **Requirement 2 (HUD-2.2 — Isolated `OwnWorld3D` + `TransparentBg` Live `SubViewport` Rig):** Build the live 3D cutout stage inside `UiCharacterPortrait.tscn` using `SubViewportContainer` (`128x128 px`, `Stretch = true`) -> `SubViewport` (`Size = Vector2I(128, 128)`, `OwnWorld3D = true`, `TransparentBg = true`, `Msaa3D = Viewport.Msaa.Msaa4X`, `RenderTargetUpdateMode = UpdateMode.WhenVisible`, `HandleInputLocally = false`, `GuiDisableInput = true`):
  - Configure a private untextured `World3D` `Environment` (`BackgroundMode = BgClearColor`, cool sky-fill ambient `Color(0.85, 0.87, 0.90)` at `0.50` energy, zero sky/HDRI textures) and a 3-point studio lighting rig (`KeyLight : DirectionalLight3D`, `FillLight : DirectionalLight3D`, `RimLight : DirectionalLight3D` separating the clay silhouette from the dark slate backdrop).
  - Frame the bust with a dedicated `PortraitCamera3D` (`Fov = 35.0°`, `Near = 0.05 m`, `Far = 5.0 m`, `~22°` 3/4 yaw offset) so the head crown maintains `~10%` top transparent headroom while the upper chest/shoulders intersect the bottom frustum edge (`y = 127`) flush against the inner frame border.
- [ ] **Requirement 3 (HUD-2.3 — `Head`-Bone-Tracked Camera Framing & Live Animation / Facial Driver):**
  - Dynamically track the instanced portrait `Skeleton3D`'s `Head` / `Neck` bone world/local height (via critically damped vertical tracking with `PortraitHudLayout.ComputeTrackedCameraPosition(...)`) so full-body animations that lower the pelvis—such as `CrouchIdle` and `CrouchWalk` (`-0.55 m` drop)—keep the head and shoulders smoothly centered inside the `128x128` frame without ducking out of view.
  - Drive animations and optional facial expressions each tick:
    - When a dedicated facial rig (`PortraitIdle`, `PortraitExertion`, `PortraitAlert` clips, facial bones, or FACS/ARKit blendshapes such as `blink` / `Blink`, `effort` / `Effort`) is present, evaluate pure C# `PortraitExpressionState` (periodic natural blink timer, calm `Neutral` idle, `Moving` poise, `Exertion` during sprint/jump) and apply bone/blendshape weights.
    - When feeding from the in-game player model, synchronize or play the corresponding base animation clip (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`) smoothly on the portrait `AnimationPlayer` (plus any facial tracks/blendshapes if later added to the player rig).
- [ ] **Requirement 4 (HUD-2.4 — Centralized `Default.tres` Layered Background Card):** Extend `src/Runtime/UI/Themes/Default.tres` with zero-texture procedural `StyleBoxFlat` variations (zero inline `theme_override_*` overrides in `.tscn` or `.cs`):
  - `HudPortraitPanel` (`base_type = &"PanelContainer"`): Translucent dark-slate outer frame (`Color(0.129, 0.145, 0.169, 0.86)`), `1 px` architectural border (`Color(0.243, 0.267, 0.318, 0.95)`), `8 px` corner radius, and `4 px` uniform content padding (`136x136 px` outer footprint).
  - `HudPortraitBackdrop` (`base_type = &"PanelContainer"` / `"Panel"`): Contrasting mid-slate inner backdrop stage (`Color(0.188, 0.212, 0.251, 0.92)`), `5 px` corner radius, and a `2 px` steel-blue bottom accent border (`Color(0.302, 0.616, 0.878, 0.80)`) directly behind the transparent `SubViewportContainer`.
- [ ] **Requirement 5 (HUD-2.5 — Corner Anchoring, Strict Input Pass-Through & Pause Coexistence):** Colocate `src/Runtime/UI/CharacterPortrait/UiCharacterPortrait.tscn` and `src/Runtime/UI/CharacterPortrait/UiCharacterPortrait.cs` (`namespace UI.CharacterPortrait`), mounted under `UILayer` in `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn` **ahead of** `ScrPauseMenu`:
  - Default `[Export] public HudCorner Corner { get; set; } = HudCorner.BottomLeft;`, `[Export] public Vector2 SafeMargin { get; set; } = new Vector2(20.0f, 20.0f);`, and `[Export] public bool HideWhenPaused { get; set; } = false;`.
  - Enforce `MouseFilter = Control.MouseFilterEnum.Ignore` across `UiCharacterPortrait`, `BackdropStage`, and `PortraitViewportContainer` (plus `GuiDisableInput = true` on `PortraitViewport`) so 100% of `InputEventMouseMotion` and action events pass straight through to `EntPlayerController` and `SysMainGameWindow`.
- [ ] **Requirement 6 (HUD-2.6 — Dynamic `ICharacterSelectionService` & `IFeatureService` Integration):**
  - Add `[Export] public bool ShowCharacterPortrait { get; set; } = true;` under `[ExportGroup("UI & HUD")]` in `src/Runtime/Core/Services/Implementations/FeatureConfig.cs` and `src/Runtime/FeatureConfig.tres`, exposing `bool IsCharacterPortraitEnabled { get; }` on `IFeatureService` and `FeatureService` (`"ShowCharacterPortrait"` key, `true` default).
  - Set `ProcessMode = Node.ProcessModeEnum.Always` on `UiCharacterPortrait` (or pause/unpause locomotion sync while keeping variant swaps live), subscribe to `ICharacterSelectionService.VariantChanged` in `_Ready()`, always read authoritative `this._characterSelectionService.CurrentVariant` (preventing stale state on rejected low-ceiling swaps), swap the instanced `Female` / `Male` 3D portrait model synchronously, and unsubscribe cleanly in `_ExitTree()`.
- [ ] **Requirement 7 (HUD-2.7 — Pure C# `PortraitHudLayout` in `Scripts.Core` & Unit Tests):** Implement `src/Runtime/Scripts/Core/PortraitHudLayout.cs` (`namespace Scripts.Core`, zero `using Godot;` dependency, linked into `src/Runtime.Tests/Runtime.Tests.csproj`) providing:
  - `HudCorner` (`BottomLeft`, `TopLeft`, `TopRight`, `BottomRight`) and `PortraitModelSourceMode` (`AutoDedicatedBustOrPlayerModel`, `InGamePlayerModel`, `DedicatedPortraitBust`).
  - `ComputeCornerAnchorsAndOffsets(...)` (`136x136 px` default outer box, `20 px` safe margin, `float.IsFinite` sanitized).
  - `ResolvePortraitModelPath(CharacterModelVariant variant, PortraitModelSourceMode mode, bool hasDedicatedBustAsset)` returning the exact `.glb` resource path (`MdlPortrait*.glb` vs. `Mdl*Base.glb`).
  - `ComputePortraitCameraFraming(...)` & `StepTrackedHeadHeight(...)` (calibrated `~22°` 3/4 bust camera coordinates for `1.70 m` Female, `1.85 m` Male, and origin-centered busts, plus damped `Head`-bone vertical tracking during crouch/jump).
  - `StepExpressionState(...)` (deterministic blink envelope `[0, 1]` and locomotion/exertion expression weights) and `ShouldBeVisible(...)`.
- [ ] **Requirement 8 (HUD-2.8 — Architecture Decision Record & Zero-Texture Enforcement):**
  - Record `doc/adr/ADR-0003-live-subviewport-hud-character-portrait.md` documenting the `SubViewportContainer` (`OwnWorld3D = true`, `TransparentBg = true`) cutout architecture, dual model-source contract (`MdlPortrait*.glb` vs. `Mdl*Base.glb`), and zero-texture compliance (`0` new `.png` files, `0` `ViewportTexture` refs, `100%` untextured matte `StandardMaterial3D` clay on all portrait models).
  - **Explicitly Out of Scope:** 3D albedo/normal/roughness image textures or skin shaders (prohibited by `ADR-0001`), audio-driven phoneme lip-sync, health/stamina/ammo bars around the portrait frame, modifications to `./img/`, or edits to `doc/**/_*_Template.md`.

## 🎨 UI/UX Design & Interactions

### 1. Screen-Corner Placement Matrix (`1280x720` Reference)

| `HudCorner` Option | Normalized Anchors `(L, T, R, B)` | Offsets `(Left, Top, Right, Bottom)` (`136x136`, `20 px` Margin) | Pixel Bounds at `1280x720` | Ergonomic Role in `BodyFPS` |
|---|---|---|---|---|
| **`BottomLeft` *(Approved Default)*** | `(0.0, 1.0, 0.0, 1.0)` | `(+20, -156, +156, -20)` | `X: 20..156`, `Y: 564..700` | **Primary:** Classic FPS character corner; `100%` clear of center `UiCrosshair`, upper-left open sightline (`ADR-0002`), center `ScrPauseMenu` (`X: 480..800`), and bottom-right weapon/hand framing (`WPN-3`). |
| **`TopLeft`** | `(0.0, 0.0, 0.0, 0.0)` | `(+20, +20, +156, +156)` | `X: 20..156`, `Y: 20..156` | Inspector-selectable alternative. |
| **`TopRight`** | `(1.0, 0.0, 1.0, 0.0)` | `(-156, +20, -20, +156)` | `X: 1124..1260`, `Y: 20..156` | Inspector-selectable alternative. |
| **`BottomRight`** | `(1.0, 1.0, 1.0, 1.0)` | `(-156, -156, -20, -20)` | `X: 1124..1260`, `Y: 564..700` | Inspector-selectable alternative (reserved when held weapons are active). |

### 2. Live 3D Cutout + Styled Background Composition (`136x136 px` Widget)

```text
Bottom-Left Viewport Corner (20 px Safe Margin from Left & Bottom Edges)
┌──────────────────────────────────────┐  <- Outer Frame: PanelContainer ("HudPortraitPanel", 136x136 px)
│  ┌────────────────────────────────┐  │     fill: RGBA(33, 37, 43, 0.86), 1px border RGBA(62, 68, 81, 0.95), r=8px
│  │  SubViewport (128x128, MSAA4x) │  │  <- Inner Backdrop: PanelContainer ("HudPortraitBackdrop", 128x128 px)
│  │    TransparentBg = true        │  │     fill: RGBA(48, 54, 64, 0.92), r=5px, clip_children = AndDraw
│  │           .------.             │  │
│  │          /  o  o  \            │  │  <- Live 3D Bust / Player Head+Shoulders (OwnWorld3D = true)
│  │         |    ..    |           │  │     Source A: MdlPortraitFemale/Male.glb (facially rigged clay bust)
│  │          \  `--´  /            │  │     Source B: MdlFemaleBase/MaleBase.glb (in-game player rig, Head visible)
│  │           `─┬──┬─´             │  │     3/4 framing (~22° yaw), 3-point rim-lit, live idle/blink/gait motion
│  │        .────┘  └────.          │  │
│  │       /   Shoulders  \         │  │
│  │══════╧════════════════╧════════│  │  <- Flush Bottom Frustum Cut + 2px Accent Bar RGBA(77, 157, 224, 0.80)
│  └────────────────────────────────┘  │
└──────────────────────────────────────┘
```

### 3. Dual-Source Model Resolution & Live `SubViewport` Architecture

```mermaid
flowchart LR
    subgraph "Tier-1 / Tier-2 Untextured 3D Rigs"
        Dedicated["res/models/portraits/PortraitBust*.blend -> res://assets/models/MdlPortraitFemale|Male.glb (Facially Rigged)"]
        InGame["res/models/Female|MaleBaseMesh.blend -> res://assets/models/MdlFemale|MaleBase.glb (51-Bone Player Rig)"]
    end

    subgraph "UiCharacterPortrait (UILayer — Bottom-Left 136x136)"
        Resolver["PortraitHudLayout.ResolvePortraitModelPath (AutoDedicatedBustOrPlayerModel | InGamePlayerModel | DedicatedPortraitBust)"]
        Dedicated --> Resolver
        InGame --> Resolver
        Resolver --> SubVP["SubViewport (128x128, OwnWorld3D=true, TransparentBg=true, MSAA 4x)"]
        CharSvc["ICharacterSelectionService (Female <-> Male)"] -->|"VariantChanged"| SubVP
        PlayerState["EntPlayer Locomotion / Expression State"] -->|"Head-Tracked Framing + Anim/Facial Sync"| SubVP
        Backdrop["Default.tres: HudPortraitPanel + HudPortraitBackdrop"] --> Composite["Alpha-Cutout Live Composite"]
        SubVP --> Composite
    end
```

## 💻 Technical Details

### 1. Dual Model Feed Contract (`DedicatedBust` vs. `InGamePlayerModel`)
- **Tier-1 Authoring & Tier-2 Runtime Paths (`doc/30 Asset Pipeline.md` & `doc/93 Resource Naming.md`):**
  - **Dedicated Facially Rigged Busts (Optional / Staged):**
    - Tier-1 Masters: `res/models/portraits/PortraitBustFemale.blend` and `res/models/portraits/PortraitBustMale.blend` (untextured `MatFemaleClay` `(0.72, 0.70, 0.69)` / `MatMaleClay` `(0.68, 0.70, 0.72)`, `Roughness = 0.85`, `0` image/procedural textures).
    - Tier-2 Runtime Exports: `src/Runtime/assets/models/MdlPortraitFemale.glb` (`res://assets/models/MdlPortraitFemale.glb`) and `src/Runtime/assets/models/MdlPortraitMale.glb` (`res://assets/models/MdlPortraitMale.glb`).
    - Facial Rig Contract: May expose skeletal facial bones childed under `Head` (`Jaw`, `Eye.L/.R`, `LidUpper.L/.R`, `LidLower.L/.R`, `Brow*.L/.R`, `Lip*.L/.R`) and/or glTF morph targets (`blink`, `jawOpen`, `browFurrow`, `effort`) and `AnimationPlayer` clips (`PortraitIdle`, `PortraitEffort`, `PortraitAlert`).
  - **In-Game Player Models (Always Present / Switchable):**
    - Consumes `res://assets/models/MdlFemaleBase.glb` and `res://assets/models/MdlMaleBase.glb` directly.
    - Inside `PortraitViewport`, `UiCharacterPortrait` forces `HeadMesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On` and `HeadMesh.Visible = true` on its private instance—leaving `EntPlayer`'s main-world `HeadMesh` untouched in `ShadowsOnly` mode.
    - If facial bones or shape keys are later added directly to `FemaleBaseMesh.blend` / `MaleBaseMesh.blend`, setting `SourceMode = PortraitModelSourceMode.InGamePlayerModel` drives them automatically with zero code changes.

### 2. Godot 4.7 Scene Tree & Private `World3D` Setup (`src/Runtime/UI/CharacterPortrait/`)
```text
SysMainGameWindow (Node3D)
├── Lvl01Showcase (Node3D — Pausable, main World3D)
└── UILayer (CanvasLayer — Always, layer=10)
    ├── UiCrosshair (TextureRect — 32x32 centered reticle)
    ├── UiCharacterPortrait (PanelContainer — theme=Default.tres, variation=&"HudPortraitPanel", Ignore mouse)
    │   └── BackdropStage (PanelContainer — variation=&"HudPortraitBackdrop", min_size=(128, 128), clip_children=2, Ignore mouse)
    │       └── PortraitViewportContainer (SubViewportContainer — stretch=true, min_size=(128, 128), Ignore mouse)
    │           └── PortraitViewport (SubViewport — size=(128, 128), own_world_3d=true, transparent_bg=true, msaa_3d=2, gui_disable_input=true, update_mode=WhenVisible)
    │               └── PortraitStage3D (Node3D)
    │                   ├── PortraitEnvironment (WorldEnvironment — BG_CLEAR_COLOR, cool ambient fill 0.50, zero textures)
    │                   ├── KeyLight (DirectionalLight3D — (-35°, +38°, 0°), energy=1.10, shadows=false)
    │                   ├── FillLight (DirectionalLight3D — (-15°, -50°, 0°), energy=0.45, shadows=false)
    │                   ├── RimLight (DirectionalLight3D — (+20°, +155°, 0°), energy=0.95, shadows=false)
    │                   ├── ModelPivot (Node3D — rotated +22° yaw for sculptural 3/4 bust presentation)
    │                   │   └── [Active Bust or Player Rig Instance: MdlPortrait* or Mdl*Base]
    │                   └── PortraitCamera3D (Camera3D — current=true, fov=35.0, near=0.05, far=5.0, tracks Head bone Y)
    └── ScrPauseMenu (Control — Always, modal overlay rendered above HUD widgets when open)
```
- **Why `check_r3_godot.py` Passes Cleanly Without Whitelist Hacks:**
  - `SubViewportContainer` renders its direct child `SubViewport` without instantiating `ViewportTexture`, `ImageTexture`, `CompressedTexture2D`, or `ShaderMaterial`, and adds **zero** `.png` files under `src/Runtime/`. All static texture scans in `helpers/e2e/checks/check_r3_godot.py` remain 100% green while continuing to guard against any 3D material texture leaks.

### 3. Pure C# Layout, Camera-Tracking & Expression Solver (`src/Runtime/Scripts/Core/PortraitHudLayout.cs`)
Implemented in `namespace Scripts.Core` with **zero `using Godot;` dependency** and strict C# coding standards (`#nullable enable`, Allman braces, single `result` return variable, explicit `this.`, `#region` wrappers, XML docs, `//Do nothing` branches):
- `HudCorner` (`BottomLeft = 0`, `TopLeft = 1`, `TopRight = 2`, `BottomRight = 3`).
- `PortraitModelSourceMode` (`AutoDedicatedBustOrPlayerModel = 0`, `InGamePlayerModel = 1`, `DedicatedPortraitBust = 2`).
- `PortraitHudLayout.ComputeCornerAnchorsAndOffsets(...)`: Returns exact normalized corner anchors and pixel offsets (`136x136 px` outer card, `128x128 px` inner viewport, `20 px` safe margin) with `float.IsFinite` sanitization.
- `PortraitHudLayout.ResolvePortraitModelPath(CharacterModelVariant variant, PortraitModelSourceMode sourceMode, bool dedicatedBustExists)`: Pure deterministic path selector between `res://assets/models/MdlPortraitFemale.glb` / `MdlPortraitMale.glb` and `res://assets/models/MdlFemaleBase.glb` / `MdlMaleBase.glb`.
- `PortraitHudLayout.ComputePortraitCameraFraming(CharacterModelVariant variant, float trackedHeadCenterY, float fovDegrees)`: Computes exact `Camera3D` `(X, Y, Z)` and pitch so `~0.36 m` vertical head-and-shoulders height fills the `128x128` `35°` frustum with `~10%` crown headroom and flush bottom chest cut across both `Female` (`1.70 m`), `Male` (`1.85 m`), crouched postures, and origin-centered busts.
- `PortraitHudLayout.StepExpressionState(...)`: Pure state stepper advancing natural blink intervals (`~3.8 s` cycle, `0.14 s` close-open curve) and exertion/crouch blend weights `[0.0f, 1.0f]` for optional facial blendshapes or bone modifiers.

## 🧪 Testing Plan
- **Headless C# Unit Tests (`dotnet test src\Runtime.sln -c Release` in `src/Runtime.Tests/`):**
  - `src/Runtime.Tests/PortraitHudLayoutTests.cs`:
    - Verifies `ComputeCornerAnchorsAndOffsets` across all four `HudCorner` values (`BottomLeft` default `(+20, -156, +156, -20)`), custom safe margins, and `NaN` / `±Infinity` / negative input sanitization.
    - Verifies `ResolvePortraitModelPath` across all combinations of `{Female, Male} x {AutoDedicatedBustOrPlayerModel, InGamePlayerModel, DedicatedPortraitBust} x {dedicatedBustExists: true/false}`.
    - Verifies `ComputePortraitCameraFraming` & `StepTrackedHeadHeight` keep head crown below the top frustum plane (`~10%` headroom) and shoulder/chest geometry intersecting the bottom frustum plane across standing (`1.57 m` / `1.72 m`), crouched (`1.02 m` / `1.14 m`), and origin-centered (`0.00 m`) head heights.
    - Verifies `StepExpressionState` blink envelope `[0, 1]`, sprint/jump exertion blending, and `ShouldBeVisible` truth table (`HideWhenPaused = false` default).
  - `src/Runtime.Tests/CoreServicesTests.cs`:
    - Verifies `FeatureService.IsCharacterPortraitEnabled == true` and `FeatureService.IsFeatureEnabled("ShowCharacterPortrait") == true`.
- **Headless Godot Import, Build & Export (`helpers/build.bat`):**
  - `dotnet build src\Runtime.sln -c Debug` and `-c ExportRelease` succeed with `0` warnings and `0` errors.
  - `fgvm godot --headless --editor --quit` validates `UiCharacterPortrait.tscn` and `Default.tres` variations and exports `bin/CI_Build/BodyFPS.exe` cleanly.
- **Automated 4-Tier E2E & Runtime Visual Verification (`helpers/e2e/run_e2e.py`):**
  - Confirm `audit_runtime_structure` (`check_r3_godot.py`) passes with `0` new texture files and `0` forbidden texture references.
  - Extend `helpers/e2e/godot/e2e_probe.gd` to assert:
    1. `UILayer/UiCharacterPortrait` is mounted in `BottomLeft` (`136x136 px` at `(20, 564)` in `1280x720`), `MouseFilter == Ignore`, `PortraitViewport.OwnWorld3D == true`, and `PortraitViewport.TransparentBg == true`.
    2. Instanced portrait model has `HeadMesh.Visible == true` and `HeadMesh.CastShadow != ShadowsOnly` while main-world `EntPlayer` preserves `HeadMesh.CastShadow == ShadowsOnly`.
    3. Captured `PortraitViewport.GetTexture().GetImage()` in the windowed GPU probe confirms **true live alpha cutout** (`Alpha == 0` in top corners, opaque 3D clay pixels at head center and bottom chest row `y == 127`) and live model swap (`Mdl*Female* -> Mdl*Male* -> Mdl*Female*`) when toggling `CharacterButton` in `ScrPauseMenu`, plus framed head retention while crouched (`game_crouch`).

## ✅ Resolved Architectural Decisions (2026-12-09)
1. **Bottom-Left Default Screen Corner (`HudCorner.BottomLeft`):** **Approved.** Anchor `UiCharacterPortrait` in `HudCorner.BottomLeft` at a `20 px` safe-area margin (`[Export] public HudCorner Corner { get; set; } = HudCorner.BottomLeft;`).
2. **`128x128 px` 3/4 Head-and-Shoulders Bust Scale & Flush Bottom Cut:** **Approved.** Render the live 3D bust inside a `128x128 px` `SubViewportContainer` (`136x136 px` outer `4 px`-padded card) framed at `~22°` 3/4 yaw so the shoulders/upper chest cut flush along the bottom inner edge (`y == 127`).
3. **Layered `Default.tres` Slate Backdrop & Steel-Blue Accent Bar:** **Approved.** Style the background behind the transparent 3D `SubViewport` strictly via `src/Runtime/UI/Themes/Default.tres` (`HudPortraitPanel` translucent dark-slate outer frame + `HudPortraitBackdrop` mid-slate inner stage with a `2 px` steel-blue bottom accent border; zero background image textures and zero inline `theme_override_*`).
4. **Live Visibility Behind Pause Overlay (`HideWhenPaused = false`):** **Approved.** Mount `UiCharacterPortrait` ahead of `ScrPauseMenu` in `UILayer` with `[Export] public bool HideWhenPaused { get; set; } = false;` so cycling `"Character: Female"` <-> `"Character: Male"` visibly swaps the live 3D corner bust in real time behind the `0.72`-alpha pause backdrop.
5. **Live 3D `SubViewport` Render with Switchable Facial-Bust / In-Game Player Model Feed:** **Approved.** Use a live `SubViewportContainer` + `SubViewport` (`OwnWorld3D = true`, `TransparentBg = true`, `Msaa4X`) rather than static pre-rendered `.png` images, supporting dedicated facially rigged portrait busts (`res/models/portraits/PortraitBust*.blend` -> `res://assets/models/MdlPortraitFemale|Male.glb`) and seamlessly switching to or falling back to the active in-game player models (`res://assets/models/MdlFemaleBase|MaleBase.glb` with `HeadMesh` visible and `Head`-bone-tracked camera framing).

## 🔗 Related Resources
- [BodyFPS Full-Body First-Person Showcase Concept](../../10%20Concept.md)
- [20 Technical Concept — Viewport Scaling & Pure C# `Scripts.Core` Boundary](../../20%20Technical%20Concept.md)
- [30 Asset Pipeline — Two-Tier Blender 5.3 to Godot `.glb` Workflow](../../30%20Asset%20Pipeline.md)
- [42 Game Services — `ServiceLocator`, `IFeatureService` & `ICharacterSelectionService`](../../42%20Game%20Services.md)
- [50 Art Style — Zero-Texture Matte Clay Swatches](../../50%20Art%20Style.md)
- [71 Game Scene Setup — `SysMainGameWindow` & `UILayer` Hierarchy](../../71%20Game%20Scene%20Setup.md)
- [91 Feature Toggles — `FeatureConfig.tres` & `IFeatureService`](../../91%20Feature%20Toggles.md)
- [93 Resource Naming — Mandatory `Ui` & `Mdl` PascalCase Prefixes](../../93%20Resource%20Naming.md)
- [ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation](../../adr/ADR-0001-3d-showcase-viewport-and-camera.md)
- [ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint](../../adr/ADR-0002-2d-hud-crosshair-png-exception.md)
- [Implemented HUD Specification: Center-Screen Crosshair](../implemented/2026-12-04_CenterScreenCrosshair.md)
- [Implemented Locomotion Specification: First-Person Jumping and Crouching](../implemented/2026-12-05_JumpingAndCrouching.md)
- [Implemented Character Specification: Runtime Character Model Selection (Female & Male Rigs)](../implemented/2026-12-07_CharacterModelSelection.md)
- [Proposed Weapons Specification: First-Person Held Weapons & Staged Readiness Hold](./2026-12-05_FirstPersonStagedWeapons.md)
