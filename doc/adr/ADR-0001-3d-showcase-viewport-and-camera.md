# ADR-0001: 3D Showcase Viewport, Native Camera3D Rig, and Tier-1 Blender Asset Isolation

* **Status:** accepted
* **Date:** 2026-12-04
* **Authors:** BodyFPS Architecture

## Context and Problem Statement

Repository-wide Godot 4.7 standards in `AGENTS.md` define a `640x360` integer-scaled 2D pixel-art `SubViewport`, mandatory `YATI` Tiled 2D map pre-baking (`AutoBakeMap.cs`), and `PhantomCamera` as defaults for 2D/isometric pixel-art games. `BodyFPS` is a 3D untextured full-body first-person capability showcase (`Godot 4.7.2-stable-mono`, `.NET 10`) with no `PhantomCamera` or `YATI` addons installed in `src/Runtime/addons/`. In addition, `./img/` contains read-only reference images and third-party `.blend` sources (including `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend`, BlendSwap #78150 by **Eliber**, licensed under **CC-BY 3.0** per `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`) that must remain strictly unmodified while the adapted low-poly female base mesh is produced outside `./img/` and imported into Godot 4.7.

How should `BodyFPS` configure its display viewport, first-person camera rig, showcase scene authoring, and Blender-to-Godot asset pipeline?

## Decision Drivers

* Deliver smooth, alias-free 3D first-person look (`[-85°, +85°]` pitch) and full-body visibility (torso, shoulders, arms, hands, legs, and feet) without head or torso camera clipping.
* Keep the showcase strictly untextured with a single flat block room (zero levels, zero textures) and minimal addon/dependency bloat.
* Keep `./img/` strictly untouched and legally/technically isolated while adhering to the Two-Tier repository layout (`res/` Tier-1 authoring masters vs. `src/Runtime/assets/` Tier-2 runtime imports).

## Considered Options

* **Option 1 (Chosen):** Configure a native `1280x720` 3D viewport (`window/stretch/mode="canvas_items"`, `window/stretch/aspect="expand"`), a native Godot `Camera3D` eye-pivot rig (`near = 0.04m`, eye height `~1.57m`, separate `Head` surface set to `ShadowCastingSetting.ShadowsOnly`), direct `Lvl01Showcase.tscn` 3D `StaticBody3D` room/block geometry, and Tier-1 Blender 5.3 authoring at `res/models/FemaleBaseMesh.blend` exporting `.glb` to `src/Runtime/assets/models/MdlFemaleBase.glb`.
* **Option 2:** Enforce the 2D default `640x360` `SubViewport` integer-scaled pixel viewport alongside `PhantomCamera3D` and `YATI` Tiled map baking.
* **Option 3:** Edit the `.blend` files inside `./img/` directly in place or import raw `.blend` files directly inside `src/Runtime/`.

## Decision Outcome

Chosen option: **"Option 1"**, because a `1280x720` `canvas_items`/`expand` viewport renders crisp 3D full-body proportions and untextured block silhouettes without `640x360` pixel-snap aliasing, native `Camera3D` on an eye pivot with `Head` `ShadowCastingSetting.ShadowsOnly` avoids unnecessary `PhantomCamera`/`YATI` addon dependencies for a single-camera 3D room, and isolating the Blender 5.3 adapted master in `res/models/FemaleBaseMesh.blend` (generated via `helpers/blender/adapt_eliber_female_base.py` from `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` with **CC-BY 3.0** attribution to **Eliber**) with `.glb` export to `src/Runtime/assets/models/MdlFemaleBase.glb` guarantees `./img/` remains untouched while working cleanly in headless Godot CI without requiring `blender` in `PATH`.

### Positive Consequences

* Zero third-party Godot addon maintenance or GDExtension binary overhead (`src/Runtime/addons/` stays clean).
* Smooth `16:9` 3D rendering where looking downward cleanly displays chest, shoulders, arms, hands, legs, and feet with cast shadows and zero head clipping.
* `./img/` remains 100% unmodified while **CC-BY 3.0** attribution to **Eliber** (`img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`) is preserved across project documentation.
* Deterministic `.glb` import pipeline in both local Windows builds and headless `fgvm godot --headless --editor --quit` passes.

### Negative Consequences

* If future milestones introduce multi-camera cinematic transitions or 2D Tiled levels, `PhantomCamera` and `YATI` will need to be installed and configured at that time.
* Head clipping prevention depends on maintaining the `Head` vs. `Body` mesh/surface separation contract inside `res/models/FemaleBaseMesh.blend` and `src/Runtime/assets/models/MdlFemaleBase.glb`.

### v1.0.0 Implementation Alignment

* **Shared 51-Bone Dual-Rig Extension:** `helpers/blender/build_character_models.py` extends the watertight `HeadMesh` / `BodyMesh` neck-collar contract across both `res/models/FemaleBaseMesh.blend` (`1.70 m` -> `src/Runtime/assets/models/MdlFemaleBase.glb`) and `res/models/MaleBaseMesh.blend` (`1.85 m` -> `src/Runtime/assets/models/MdlMaleBase.glb`) with `0` textures and `9` clearance-verified locomotion clips.
* **Isolated `OwnWorld3D` Character Preview (`ScrCharacterSelect`):** The `v1.0.0` character selection modal renders candidate rigs inside a native `SubViewportContainer` + `SubViewport` (`own_world_3d = true`, `transparent_bg = true`, `HeadMesh` and `BodyMesh` both visible) using a native `Camera3D` (`fov = 32.0°`), requiring zero third-party camera addons, zero `ViewportTexture` resources, and zero `.png` thumbnails.
