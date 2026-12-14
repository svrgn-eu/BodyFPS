# 50 Art Style & Visual Direction — BodyFPS

* **3D Aesthetic:** Untextured Architectural Clay & Matte Blockout
* **2D UI Aesthetic:** Procedural Studio Slate (`src/Runtime/UI/Themes/Default.tres`)
* **Renderer:** Godot `4.7.2` `Forward Plus` (`1280x720`, `canvas_items` / `expand`)
* **Related Decisions:** [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)

---

## 1. Visual Philosophy & Zero-Texture 3D Mandate

`BodyFPS` deliberately eliminates surface textures to focus visual evaluation on **spatial scale, full-body first-person limb framing, silhouette readability, real-time shadow continuity, and physical collision response**:

* **Strictly Untextured 3D World & Character Rigs:** Zero image maps, procedural noise textures, normal maps, roughness maps, `ShaderMaterial` nodes, or HDRI skyboxes are permitted on any 3D mesh, `StandardMaterial3D`, or `WorldEnvironment`.
* **Matte Architectural Value Hierarchy:** Surfaces are differentiated purely through calibrated luminance contrast and high roughness (`0.85–0.90`), preventing specular glare while keeping wall boundaries, floor contact shadows, obstacle heights, and warm/cool clay character limbs immediately legible.

---

## 2. Calibrated 3D Color & Material Swatch Table

| Surface / Resource | Scene / Generator Source | Albedo / Color `(R, G, B, A)` | Roughness | Visual Role |
|---|---|---|---|---|
| **Sky / Clear Background** | `Environment_Showcase` (`Lvl01Showcase.tscn`) | `(0.76, 0.80, 0.85, 1.0)` | — | Soft cool overcast backdrop (`background_mode = 1`) |
| **Ambient Fill Light** | `Environment_Showcase` / `Environment_Preview` | `(0.85, 0.87, 0.90, 1.0)` | — | Cool sky-tinted bounce fill (`energy = 0.45` world / `0.50` preview) |
| **Perimeter Walls** | `StandardMaterial3D_Wall` (`Lvl01Showcase.tscn`) | `(0.78, 0.79, 0.81, 1.0)` | `0.90` | Bright neutral perimeter enclosure framing interior silhouettes |
| **Female Clay (`MatFemaleClay`)** | `MdlFemaleBase.glb` (`helpers/blender/build_character_models.py`) | `(0.72, 0.70, 0.69, 1.0)` | `0.85` | Warm sculptural clay (`1.70 m` rig) separating limbs from cool grey floor |
| **Male Clay (`MatMaleClay`)** | `MdlMaleBase.glb` (`helpers/blender/build_character_models.py`) | `(0.68, 0.70, 0.72, 1.0)` | `0.85` | Cool sculptural clay (`1.85 m` rig) contrasting cleanly with warm sandstone |
| **Sandstone Blocks** | `StandardMaterial3D_BlockSandstone` (`Lvl01Showcase.tscn`) | `(0.68, 0.63, 0.56, 1.0)` | `0.85` | Warm mid-tone accent (`BlockWaistCube`, `BlockTallPillarLeft`, `BlockCrouchPostLeft/Right`) |
| **Room Floor** | `StandardMaterial3D_Floor` (`Lvl01Showcase.tscn`) | `(0.62, 0.64, 0.67, 1.0)` | `0.90` | Neutral mid-grey ground plane (`Y = 0.00 m`) maximizing cast-shadow legibility |
| **Slate Blocks** | `StandardMaterial3D_BlockSlate` (`Lvl01Showcase.tscn`) | `(0.45, 0.48, 0.53, 1.0)` | `0.85` | Cool medium-dark slate (`BlockLowStep`, `BlockTallPillarRight`, `BlockCrouchLintel`) |
| **Charcoal Blocks** | `StandardMaterial3D_BlockCharcoal` (`Lvl01Showcase.tscn`) | `(0.34, 0.36, 0.40, 1.0)` | `0.85` | Deep anchor value (`BlockChestPlatform`, `BlockRearAnchor`) |
| **Turntable Pedestal** | `StandardMaterial3D_Pedestal` (`ScrCharacterSelect.tscn`) | `(0.24, 0.27, 0.31, 1.0)` | `0.85` | Dark architectural plinth grounding `Y = 0.00 m` soles in the 3D character preview |

---

## 3. Lighting & Real-Time Shadow Composition

* **Showcase Room Key Light (`DirectionalLight3D` in `Lvl01Showcase.tscn`):**
  * Positioned at `(0, 6, 0)` with Euler rotation `(-50°, -35°, 0°)` (`(-0.872665, -0.610865, 0)` rad), `light_energy = 1.15`, and `shadow_enabled = true`.
  * Casts crisp diagonal shadows across the `20 m x 20 m` floor and obstacle faces so distance and vertical elevation read effortlessly without floor grid textures.
* **Complete Self & Ground Shadowing (`ShadowsOnly` Head):**
  * On `EntPlayer`, `HeadMesh` uses `ShadowCastingSetting.ShadowsOnly` so the first-person lens never clips the skull while `DirectionalLight3D` still projects a complete head-and-body silhouette onto the floor.
* **Isolated 3-Point Preview Studio (`ScrCharacterSelect.tscn` `OwnWorld3D`):**
  * Renders full-body candidate rigs (`HeadMesh` and `BodyMesh` both visible, `Msaa4X`, `TransparentBg = true`) under calibrated 3-point lighting (`KeyLight` `1.15` with shadows, `FillLight` `0.45`, `RimLight` `0.90`) to separate flat-shaded quad facets cleanly against the dark Studio Slate stage.

---

## 4. Character Sculptural Language

* **Featureless Mannequin Head:** Clean cranial volume, jaw taper, and smooth flat facial plane with **no eyes, nostrils, or lips**, matching traditional anatomical sculpting mannequins.
* **Comparative Stature & First-Person Limb Readability:** Both `Female` (`1.70 m`, `4864` base quads) and `Male` (`1.85 m`, `4552` base quads) feature articulated 5-finger hands and relaxed A-pose shoulders so pitching downward (`-65°` to `-85°`) frames natural clavicle, forearm, hand, thigh, shin, and foot proportions.
* **Base Mesh Provenance (CC-BY 3.0):** Initial character adaptation provenance traces to **Rigged Base Mesh** (`img/Rigged Base Mesh/Lowpolymesh_Eliber.blend`, BlendSwap #78150) by **Eliber** under **Creative Commons Attribution 3.0 (`CC-BY 3.0`)** per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html` and `THIRD_PARTY_NOTICES.md`.

---

## 5. Scoped 2D HUD Reticle (`IcnCrosshair.png`)

Per [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md), `src/Runtime/assets/ui/IcnCrosshair.png` is the sole `.png` asset in `src/Runtime/` (`32x32` lossless RGBA PNG, `Nearest` filter):

* **Open Upper-Left Sightline:** Draws exclusively the **right-to-center** horizontal stroke (`x in [15..29], y in [15..16]`) and **bottom-to-center** vertical stroke (`x in [15..16], y in [15..29]`) meeting at `(16.0, 16.0)`, leaving the upper and left quadrants 100% transparent (`Alpha == 0`).
* **Dual-Surface Contrast:** Off-white matte fill (`RGBA(242, 245, 250, 235)`) framed by a `1 px` charcoal outline (`RGBA(20, 20, 26, 175)`) remains legible over both bright perimeter walls (`0.81` luma) and dark charcoal blocks (`0.36` luma).

---

## 6. Studio Slate Procedural UI Theme (`Default.tres`)

All interactive menus (`ScrPauseMenu`, `ScrCharacterSelect`), in-game cards (`UiShowcaseOverlay`), and the static GitHub Pages microsite (`doc/site/style.css`) share a unified zero-texture **Studio Slate** visual system defined in `src/Runtime/UI/Themes/Default.tres` (`gui/theme/custom`):

* **Zero Inline Overrides & Zero UI Textures:** Every panel, button, slider, separator, and typography variation uses procedural `StyleBoxFlat` / `StyleBoxLine` definitions (`PauseModalPanel`, `CharacterSelectModalPanel`, `CharacterPreviewStagePanel`, `CharacterRosterSelectedButton`, `PauseTitleLabel`, `PauseFooterLabel`, `CharacterMetaTitleLabel`, `CharacterMetaDetailLabel`, `CharacterStatusWarningLabel`) with **zero** `theme_override_*` clutter in `.tscn` scenes.
* **Palette Harmony:** Deep slate card surfaces (`#21252B` / `#2A3039`), subtle `1 px` architectural borders (`#3E4451`), steel-blue focus/selection accents (`#4D9DE0`), and high-contrast off-white typography (`#E6EDF3` primary, `#8B949E` secondary).
