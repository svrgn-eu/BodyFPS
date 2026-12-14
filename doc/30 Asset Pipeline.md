# 30 Asset Pipeline — BodyFPS

* **Blender Authoring Tool:** Blender `5.3.0` (`helpers/blender/build_character_models.py`; legacy provenance scripts: `helpers/blender/adapt_eliber_female_base.py`, `helpers/blender/generate_female_base.py`)
* **2D HUD Reticle Generator:** Python `3.11+` (`helpers/ui/generate_crosshair_png.py`)
* **Documentation Media Capturer:** Python `3.11+` + Godot `4.7.2-stable-mono` (`helpers/release/capture_showcase_media.py`)
* **Target Runtime:** Godot `4.7.2-stable-mono` (`src/Runtime/assets/`)
* **Related Decisions:** [`ADR-0001`](./adr/ADR-0001-3d-showcase-viewport-and-camera.md), [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md)

---

## 1. Two-Tier Asset Isolation & Reference Hygiene

`BodyFPS` enforces strict separation between read-only provenance archives, Tier-1 authoring sources/masters, documentation showcase media, and Tier-2 runtime assets imported by Godot:

| Directory | Tier | Contents | Access & Distribution Policy |
|---|---|---|---|
| `img/Rigged Base Mesh/` | Reference Provenance | **Eliber** *Rigged Base Mesh* (`Lowpolymesh_Eliber.blend`, `78150 - Rigged Base Mesh - License.html`, `preview_78150.jpg`, **CC-BY 3.0**) | **Strictly Read-Only** (SHA-256 verified in `helpers/e2e/config.py`; retained in public GitHub exports; additional internal-only proportion boards in `img/` are stripped by `helpers/release/export_public_tree.py`) |
| `res/models/source/` | Tier-1 Source | Staged Rigify-rigged low-poly character `.blend` sources (`res/models/source/BaseMesh_Female_4864_Rigged.blend` and `res/models/source/BaseMesh_Male_4552_Rigged.blend`) | **Staged Authoring Sources** (never scanned by Godot) |
| `res/models/` | Tier-1 Master | Game-ready `res/models/FemaleBaseMesh.blend` (`1.70 m`) and `res/models/MaleBaseMesh.blend` (`1.85 m`) generated deterministically in Blender 5.3 | **Generated Masters** (never scanned by Godot; `.blend1`/`.blend2` backups prohibited by `verify_public_hygiene.py`) |
| `res/ui/` | Tier-1 Master | Lossless `32x32` RGBA `res/ui/IcnCrosshair.png` master | **Procedural Master** (never scanned by Godot) |
| `doc/media/` | Tier-1 Showcase Media | Deterministic `1280x720` captures (`showcase_hero_loop.webp`, `shot_01`..`shot_04.png`) for `README.md` and `doc/site/` | **Documentation-Only Media** (outside `src/Runtime/` and `img/`, zero runtime `.pck` impact) |
| `src/Runtime/assets/models/` | Tier-2 Runtime | Exported `MdlFemaleBase.glb` (`1.70 m` default) and `MdlMaleBase.glb` (`1.85 m` selectable) + `.import` sidecars | **Imported by Godot** (`res://assets/models/MdlFemaleBase.glb`, `res://assets/models/MdlMaleBase.glb`) |
| `src/Runtime/assets/ui/` | Tier-2 Runtime | Exported `IcnCrosshair.png` + `.import` sidecar (`ADR-0002` sole runtime `.png`) | **Imported by Godot** (`res://assets/ui/IcnCrosshair.png`) |

```mermaid
flowchart LR
    SrcF["res/models/source/BaseMesh_Female_4864_Rigged.blend"] --> BuildPy["helpers/blender/build_character_models.py"]
    SrcM["res/models/source/BaseMesh_Male_4552_Rigged.blend"] --> BuildPy
    BuildPy -->|"Uncompressed Masters"| BlendFM["res/models/FemaleBaseMesh.blend\nres/models/MaleBaseMesh.blend"]
    BuildPy -->|"glTF 2.0 (export_yup=True)"| GlbFM["src/Runtime/assets/models/MdlFemaleBase.glb\nsrc/Runtime/assets/models/MdlMaleBase.glb"]
    UiPy["helpers/ui/generate_crosshair_png.py"] --> MasterPng["res/ui/IcnCrosshair.png"]
    UiPy --> RuntimePng["src/Runtime/assets/ui/IcnCrosshair.png"]
    GlbFM --> GodotImport["fgvm godot --headless --editor --quit"]
    RuntimePng --> GodotImport
    GodotImport --> MediaPy["helpers/release/capture_showcase_media.py"]
    MediaPy --> DocMedia["doc/media/ (showcase_hero_loop.webp + shot_01..04.png)"]
```

---

## 2. 3D Character & Animation Pipeline (`FemaleBaseMesh.blend` / `MaleBaseMesh.blend` -> `Mdl*.glb`)

### 2.1 Deterministic Character Builder (`helpers/blender/build_character_models.py`)

`helpers/blender/build_character_models.py` compiles both staged Rigify sources (`res/models/source/BaseMesh_Female_4864_Rigged.blend` and `res/models/source/BaseMesh_Male_4552_Rigged.blend`) deterministically in headless Blender 5.3:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python helpers/blender/build_character_models.py
```

Stages executed identically for Female (`4864` base quads, `1.70 m`) and Male (`4552` base quads, `1.85 m`):
1. Applies the `Mirror` modifier with mirrored vertex groups, clears custom split normals for crisp flat-shaded facets, grounds soles to `Z = 0.00 m`, aligns rest facing to `+Y` (`-Z` in Godot), and enforces X-mirror coordinate and weight symmetry.
2. Remaps all Rigify `DEF-*` bone joints and painted weights onto a shared **51-bone humanoid deform `Armature`** (`<= 4` normalized bone influences per vertex, `0` unweighted vertices), purging all Rigify `WGT-*` widget meshes, control rigs, and driver scripts.
3. Splits watertight `HeadMesh` and `BodyMesh` along the 20-vertex closed neck collar loop with recessed symmetric caps and shared `(Head = 0.75, Neck = 0.25)` collar weights (`0.000 m` neck seam gap under extreme poses), unwraps finite `[0, 1]` `UVMap` islands, assigns untextured matte clay materials (`MatFemaleClay` / `MatMaleClay`), synthesizes and clearance-checks 9 grounded NLA animations, saves `res/models/FemaleBaseMesh.blend` and `res/models/MaleBaseMesh.blend` (`compress=False`), and exports `src/Runtime/assets/models/MdlFemaleBase.glb` and `src/Runtime/assets/models/MdlMaleBase.glb`.

### 2.2 Geometry, Topology & Two-Mesh Split Contract

* **Metric Stature:** Soles rest flush on `Z = 0.00 m` (`1.70 m` crown / `1.57 m` standing eye / `1.02 m` crouch eye for Female; `1.85 m` crown / `1.72 m` standing eye / `1.14 m` crouch eye for Male), centered on `X = 0.00 m`, modeled in a natural **A-pose** with articulated 5-finger hands.
* **Manifold Integrity:** Enforces zero wire edges, zero open boundary edges, zero `>2`-face non-manifold edges, zero degenerate faces, outward normals (`signed_volume > 0`), and finite `[0, 1]` `UVMap` coordinates.
* **Flat Featureless Face & Untextured Clay:** Smooth cranial vault, jawline, and flat mannequin facial plane with **zero modeled eyes, eye sockets, eyelids, nostrils, or lips**, shaded exclusively with untextured Principled BSDF materials (`MatFemaleClay` `(0.72, 0.70, 0.69)` and `MatMaleClay` `(0.68, 0.70, 0.72)`, `Roughness = 0.85`, `Metallic = 0.0`, `0` texture nodes).
* **Mandatory Two-Mesh Separation:**
  * `HeadMesh`: Watertight cranium and featureless face (`ShadowCastingSetting.ShadowsOnly` on `EntPlayer`; `Visible = true` inside `ScrCharacterSelect`'s `OwnWorld3D` preview turntable).
  * `BodyMesh`: Watertight lower neck, torso, shoulders, arms, 5-finger hands, hips, legs, and feet (`ShadowCastingSetting.On`).

### 2.3 Shared 51-Bone Humanoid Armature & 9-Clip Animation Library

Every character registered in `Scripts.Core.CharacterCatalog` conforms to the identical **51-bone deform hierarchy**:
* **Axial Chain (`5` bones):** `Hips` -> `Spine` -> `Chest` -> `Neck` -> `Head`
* **Arm & 3-Phalanx Hand Chains (`2 x 19 = 38` bones):** `Chest` -> `Shoulder.L/.R` -> `UpperArm.L/.R` -> `LowerArm.L/.R` -> `Hand.L/.R` -> `{Thumb, Index, Middle, Ring, Pinky}.L/.R` -> `{Thumb2..Pinky2}.L/.R` -> `{Thumb3..Pinky3}.L/.R`
* **Leg & Foot Chains (`2 x 4 = 8` bones):** `Hips` -> `UpperLeg.L/.R` -> `LowerLeg.L/.R` -> `Foot.L/.R` -> `Toe.L/.R`

Embedded NLA actions (`24 FPS`, exported on both `MdlFemaleBase.glb` and `MdlMaleBase.glb` and verified for `min_z >= -0.005 m` ground contact and `cam_dist >= 0.065 m` camera near-plane clearance):
1. **`Idle` (`frames 0..48`):** Sinusoidal breathing, subtle contrapposto balance, relaxed arms slightly forward of the hips for downward FPV visibility, and natural 3-phalanx finger curl (also used on the `ScrCharacterSelect` 3D preview turntable).
2. **`Walk` (`frames 0..24`):** Forward bipedal gait (`4.0 m/s`) with heel-strike, mid-stance knee yield, toe-off push, pelvic sway, spinal counter-rotation, and opposing arm swing.
3. **`WalkBack` (`frames 0..24`):** Grounded backward retro-gait cycle (`S` / `Down`).
4. **`StrafeLeft` & `StrafeRight` (`frames 0..24`):** Outward-abducted lateral sidestep cycles (`A` / `Left` and `D` / `Right`).
5. **`Run` (`frames 0..16`):** Pure-forward `6.5 m/s` athletic run cycle (`Shift + W`) with `-8.5°` thoracic lean, `±32°` arm pump, and flexed forearms verified against `sprint_cam_pt` (`Z = -0.12 m`, `-0.015 m` eye dip).
6. **`CrouchIdle` (`frames 0..48`):** Deep-flexion crouched breathing loop keeping the neck collar safely below the crouched camera near plane (`1.02 m` Female / `1.14 m` Male).
7. **`CrouchWalk` (`frames 0..24`):** Low-pelvis flexed-knee crouch stride (`2.0 m/s`).
8. **`Jump` (`frames 0..24`):** Mid-air `~22°–28°` hip/knee tuck with plantarflexed feet and balanced forearms visible when looking down.

### 2.4 Deterministic `.glb` Export Flags

`bpy.ops.export_scene.gltf` executes with `export_format="GLB"`, `export_yup=True`, `export_apply=True`, `export_def_bones=True`, `export_skins=True`, `export_rest_position_armature=True`, `export_materials="EXPORT"`, `export_animations=True`, `export_animation_mode="ACTIONS"`, `export_anim_single_armature=True`, and `export_anim_slide_to_zero=True`.

---

## 3. 2D HUD Crosshair Pipeline (`IcnCrosshair.png`)

Per [`ADR-0002`](./adr/ADR-0002-2d-hud-crosshair-png-exception.md), `IcnCrosshair.png` is the sole image file inside `src/Runtime/`, generated deterministically by `helpers/ui/generate_crosshair_png.py`:

```powershell
python helpers/ui/generate_crosshair_png.py
```

* Writes bit-identical lossless `32x32` 8-bit RGBA PNG files to `res/ui/IcnCrosshair.png` (Tier-1) and `src/Runtime/assets/ui/IcnCrosshair.png` (Tier-2).
* Renders **only** the right-to-center horizontal arm (`x in [15..29], y in [15..16]`) and bottom-to-center vertical arm (`x in [15..16], y in [15..29]`) with a `1 px` charcoal outline (`[14..30]`), keeping `x < 14` and `y < 14` completely transparent (`Alpha == 0`) as verified by `src/Runtime.Tests/CrosshairLayoutTests.cs`.

---

## 4. Reproducible Showcase Media Pipeline (`doc/media/`)

`helpers/release/capture_showcase_media.py` launches Godot `4.7.2-stable-mono` (`1280x720`, fixed `60 FPS`) to capture `doc/media/showcase_hero_loop.webp` and `doc/media/shot_01_downward_fullbody.png` through `doc/media/shot_04_character_preview_and_telemetry.png`:

```powershell
python helpers/release/capture_showcase_media.py
```

Storing documentation captures strictly under `doc/media/` keeps `src/Runtime/` free of non-HUD image files (`check_r3_godot.py`) and keeps `img/` bit-for-bit immutable (`IMG_BASELINE_MANIFEST`).

---

## 5. Headless Godot Asset Import Pass

After regenerating `.glb` or `.png` runtime assets, refresh `.import` sidecars and `.godot/imported/` caches headlessly:

```powershell
Push-Location src\Runtime
fgvm godot --attached --project --args "--headless --editor --quit"
Pop-Location
```
