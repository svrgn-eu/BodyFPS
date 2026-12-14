# ADR-0002: Scoped 2D HUD `IcnCrosshair.png` Exception to Untextured 3D Showcase Constraint

* **Status:** accepted
* **Date:** 2026-12-04
* **Authors:** BodyFPS Architecture

## Context and Problem Statement

`ADR-0001` and `doc/10 Concept.md` establish that all 3D world geometry (`Lvl01Showcase.tscn`), environment lighting (`WorldEnvironment`), and rigged character surfaces (`MdlFemaleBase.glb`) in `BodyFPS` use strictly untextured matte `StandardMaterial3D` materials. Feature `2026-12-04_CenterScreenCrosshair.md` introduces a `32x32` pixel `.png` center-screen HUD reticle (`res://assets/ui/IcnCrosshair.png`) displaying only the bottom-to-center and right-to-center lines inside a 2D `CanvasLayer` (`UILayer/UiCrosshair`).

How should `BodyFPS` integrate a `32x32` `.png` 2D HUD crosshair icon without weakening the zero-texture guarantee on 3D meshes, materials, and environment skyboxes?

## Decision Drivers

* Deliver a crisp, pixel-exact `32x32` RGBA `.png` crosshair (`IcnCrosshair.png`) with `Nearest` filtering centered on the viewport in Godot `4.7.2-stable-mono` (`C#` / `.NET 10`).
* Preserve the strict untextured matte aesthetic across 100% of 3D room geometry, obstacle blocks, sky/environment nodes, and the rigged female character mesh.
* Maintain Two-Tier asset hygiene (`res/ui/IcnCrosshair.png` Tier-1 master vs. `src/Runtime/assets/ui/IcnCrosshair.png` Tier-2 runtime import) and keep `./img/` untouched.

## Considered Options

* **Option 1 (Chosen):** Scope a narrow 2D HUD `Icn*` exception permitting `res://assets/ui/IcnCrosshair.png` (`32x32` RGBA PNG generated deterministically into `res/ui/IcnCrosshair.png` and `src/Runtime/assets/ui/IcnCrosshair.png`) bound to `UILayer/UiCrosshair` (`TextureRect`), while continuing to prohibit all texture files outside `res://assets/ui/IcnCrosshair.png` and all `BaseMaterial3D`, `ShaderMaterial`, and `Sky` textures across 3D scenes and scripts.
* **Option 2:** Draw the crosshair procedurally in `Control._Draw()` and reject `.png` HUD assets entirely.
* **Option 3:** Remove all repository texture audit checks globally across both 2D and 3D assets.

## Decision Outcome

Chosen option: **"Option 1"**, because the product specification explicitly requires a `32x32` pixel `.png` crosshair containing only the bottom-to-center and right-to-center lines, and scoping the audit whitelist strictly to `src/Runtime/assets/ui/IcnCrosshair.png` and `UiCrosshair.tscn` preserves complete enforcement against 3D surface or environment textures.

### Positive Consequences

* Exact `32x32` pixel art control (`Nearest` filter, `KeepSize`, `KeepCentered`) with deterministic headless generation via `helpers/ui/generate_crosshair_png.py` and binary `MSTest` verification.
* Zero regression to the untextured 3D matte aesthetic on `Lvl01Showcase.tscn` and `MdlFemaleBase.glb`.
* Clean `CanvasLayer` separation (`SysMainGameWindow` -> `UILayer` -> `UiCrosshair`) with zero changes to `Lvl01Showcase.tscn` or `EntPlayer.tscn`.

### Negative Consequences

* Static E2E runtime structure checks (`helpers/e2e/checks/check_r3_godot.py`) must explicitly distinguish the whitelisted 2D HUD icon (`src/Runtime/assets/ui/IcnCrosshair.png` in `UiCrosshair.tscn`) from forbidden 3D/material textures.

### v1.0.0 Implementation Alignment

* **Zero Additional Runtime `.png` Files in `v1.0.0`:** All `v1.0.0` UI additions—`UiShowcaseOverlay` (`F1` controls guide / hint pill and `F3` live telemetry card), `ScrPauseMenu`, and `ScrCharacterSelect` (live `OwnWorld3D` 3D turntable)—are styled strictly via procedural `StyleBoxFlat` / `StyleBoxLine` variations in `src/Runtime/UI/Themes/Default.tres`. `src/Runtime/assets/ui/IcnCrosshair.png` remains the **sole** image file anywhere inside `src/Runtime/`.
* **Documentation Media Isolation (`doc/media/`):** All `README.md` and GitHub Pages (`doc/site/`) screenshots and animated `.webp` reels reside exclusively under `doc/media/` outside `src/Runtime/` and `img/`.
