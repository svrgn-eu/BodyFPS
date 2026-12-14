# 93 Resource Naming & Colocation Standard — BodyFPS

* **Runtime Root (`res://`):** `src/Runtime/`
* **Related Decisions:** [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)

---

## 1. Feature-Based Colocation & Namespace Alignment

`BodyFPS` organizes `src/Runtime/` by **architectural and feature domain** rather than segregating files into global `Scenes/`, `Controllers/`, or `Models/` directories:

* Every scene (`.tscn`) and its C# controller (`.cs`) reside side-by-side inside their feature directory.
* C# namespaces mirror the folder path relative to `src/Runtime/`:
  * `src/Runtime/Core/` -> `namespace Core`
  * `src/Runtime/Core/MainWindow/` -> `namespace Core.MainWindow`
  * `src/Runtime/Core/Services/` -> `namespace Core.Services` (`Core.Services.Contracts`, `Core.Services.Implementations`)
  * `src/Runtime/Entities/Player/` -> `namespace Entities.Player`
  * `src/Runtime/UI/Crosshair/` -> `namespace UI.Crosshair`
  * `src/Runtime/UI/ShowcaseOverlay/` -> `namespace UI.ShowcaseOverlay`
  * `src/Runtime/UI/Menus/PauseMenu/` -> `namespace UI.Menus.PauseMenu`
  * `src/Runtime/UI/Menus/CharacterSelect/` -> `namespace UI.Menus.CharacterSelect`
  * `src/Runtime/Scripts/Core/` -> `namespace Scripts.Core` (pure C# zero-Godot domain types linked into `src/Runtime.Tests/`)

---

## 2. Mandatory PascalCase Role Prefix Matrix

Every scene, attached C# node controller, and imported media asset under `src/Runtime/` uses **PascalCase** starting with a role prefix that identifies its architectural layer at a glance:

| Prefix | Architectural Category | Extensions | Colocation & Pairing Rule | Active `BodyFPS` Files / Canonical Pattern |
|---|---|---|---|---|
| **`Sys`** | System Shells & Root Coordinators | `.tscn`, `.cs` | Colocated in `src/Runtime/Core/MainWindow/` | `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`, `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` |
| **`Lvl`** | Playable Showcase / Level Sub-Scenes | `.tscn` | Placed in `src/Runtime/Levels/Lvl<NN><Name>/` | `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn` (sole level in `v1.0.0`) |
| **`Ent`** | 3D World Entities & Actors | `.tscn`, `.cs` | Colocated in `src/Runtime/Entities/<Name>/` | `src/Runtime/Entities/Player/EntPlayer.tscn`, `src/Runtime/Entities/Player/EntPlayerController.cs` |
| **`Ui`** | Modular HUDs & Non-Modal Overlay Widgets | `.tscn`, `.cs` | Colocated in `src/Runtime/UI/<WidgetName>/` | `src/Runtime/UI/Crosshair/UiCrosshair.tscn` + `src/Runtime/UI/Crosshair/UiCrosshair.cs`, `src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.tscn` + `src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.cs` |
| **`Scr`** | Full-Screen Menus & Modal Sub-Screens | `.tscn`, `.cs` | `Scr<Name>.tscn` + `Scr<Name>Controller.cs` under `src/Runtime/UI/Menus/<Name>/` | `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn` + `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs`, `src/Runtime/UI/Menus/CharacterSelect/ScrCharacterSelect.tscn` + `src/Runtime/UI/Menus/CharacterSelect/ScrCharacterSelectController.cs` |
| **`Mdl`** | Imported 3D Runtime Models & Rigs | `.glb` | Exported from Tier-1 `res/models/` into `src/Runtime/assets/models/` | `src/Runtime/assets/models/MdlFemaleBase.glb`, `src/Runtime/assets/models/MdlMaleBase.glb` |
| **`Icn`** | 2D UI, Reticle & Application Icons | `.png`, `.svg` | Exported from Tier-1 `res/ui/` into `src/Runtime/assets/ui/` | `src/Runtime/assets/ui/IcnCrosshair.png` (`ADR-0002` sole runtime `.png` exception) |
| **`Spr` / `Tex` / `Bg`** | 2D Spritesheets, Surface Textures & Backgrounds | `.png`, `.tres` | **Not used on 3D geometry** in `BodyFPS` per `ADR-0001` & `ADR-0002` | *(Prohibited on 3D meshes/materials in untextured showcase)* |
| **`Sfx` / `Bgm` / `Amb`** | Positional Mono SFX, Stereo UI SFX, Music & Ambience | `.wav`, `.mp3`, `.ogg` | `Sfx*.wav` Mono (spatial) vs. `SfxUi*.wav` Stereo (UI) | *(Reserved for post-`v1.0.0` immersion audio milestones)* |
| *(Unprefixed)* | Custom Godot Resources, Pure C# Domain & DI Services | `.tres`, `.cs` | PascalCase descriptive nouns & `I*Service` contracts (1 public type per file) | `src/Runtime/FeatureConfig.tres`, `src/Runtime/UI/Themes/Default.tres`, `src/Runtime/Scripts/Core/FirstPersonKinematics.cs`, `src/Runtime/Scripts/Core/CharacterCatalog.cs`, `src/Runtime/Scripts/Core/CharacterRigProfile.cs`, `src/Runtime/Scripts/Core/CharacterSelectionState.cs`, `src/Runtime/Scripts/Core/CrosshairLayout.cs`, `src/Runtime/Scripts/Core/PauseMenuState.cs`, `src/Runtime/Scripts/Core/PlayerSettingsModel.cs`, `src/Runtime/Scripts/Core/ShowcaseOverlayState.cs` |

---

## 3. Documentation, Showcase Media & Ticket Naming Conventions (`doc/`)

* **Numbered Design Documents (`doc/`):** Two-digit category number + space + title (`10 Concept.md`, `20 Technical Concept.md`, `21 Godot Plugins.md`, `30 Asset Pipeline.md`, `42 Game Services.md`, `43 Game Objects.md`, `50 Art Style.md`, `57 Key Bindings.md`, `71 Game Scene Setup.md`, `90 Development Flows.md`, `91 Feature Toggles.md`, `92 Release and GitHub Sync Pipeline.md`, `93 Resource Naming.md`).
* **Architecture Decision Records (`doc/adr/`):** `ADR-NNNN-<kebab-case-title>.md` (`doc/adr/ADR-0001-3d-showcase-viewport-and-camera.md`, `doc/adr/ADR-0002-2d-hud-crosshair-png-exception.md`). Never edit `doc/adr/_ADR_Template.md` in place.
* **Feature Specifications (`doc/features/`):** Big-Endian ISO date prefix `YYYY-MM-DD_<PascalCaseFeature>.md` routed through `FuturePotential/`, `ongoing/`, `review/`, `reviewed/`, `implemented/`, or `discarded/`. Never edit `doc/features/_Feature_Template.md` in place.
* **Bug Reports (`doc/bugs/`):** Big-Endian ISO date prefix `YYYY-MM-DD_<BugTitle>.md`, moved to `doc/bugs/solved/` once verified with an `MSTest` regression test. Never edit `doc/bugs/_Bug_Template.md` in place.
* **Documentation Showcase Media (`doc/media/`):** Deterministic `1280x720` visual proofs (`doc/media/showcase_hero_loop.webp`, `doc/media/shot_01_downward_fullbody.png`..`doc/media/shot_04_character_preview_and_telemetry.png`) kept strictly outside `src/Runtime/` and `img/`.
* **Static GitHub Pages Microsite (`doc/site/`):** Zero-dependency HTML5/CSS3 showcase front door (`doc/site/index.html`, `doc/site/style.css`) deployed via `.github/workflows/pages.yml`.
