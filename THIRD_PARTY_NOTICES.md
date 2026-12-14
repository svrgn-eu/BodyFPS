# Third-Party Notices & Attributions

This document lists third-party assets, source models, engines, and libraries used or redistributed by **BodyFPS** (`v1.0.0`). While original BodyFPS C# source code, Godot scenes, tooling, and documentation are licensed under the **MIT License** (see [`LICENSE`](./LICENSE)), the components below retain their respective licenses and attributions.

---

## 1. 3D Character Reference & Adapted Base Mesh Assets

### 1.1 Eliber — *Rigged Base Mesh* (BlendSwap #78150)

* **Original Work:** *Rigged Base Mesh* (`http://www.blendswap.com/blends/view/78150`)
* **Author:** **Eliber** (`http://www.blendswap.com/users/view/Eliber`)
* **License:** **Creative Commons Attribution 3.0 Unported (`CC-BY 3.0`)** — `http://creativecommons.org/licenses/by/3.0/`
* **Preserved Provenance Files:**
  * `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend`
  * `img/Rigged Base Mesh/78150 - Rigged Base Mesh - License.html`
  * `img/Rigged Base Mesh/preview_78150.jpg`
* **Documented Adaptations (`helpers/blender/adapt_eliber_female_base.py`):**
  * Metric scaling to `1.70 m` standing crown height with soles grounded at `Z = 0.00 m` and rest facing aligned to `+Y` (`-Z` in Godot).
  * Sculpting of a smooth, featureless mannequin facial plane (no eyes, nostrils, or lips).
  * Watertight collar separation into `HeadMesh` (for `ShadowCastingSetting.ShadowsOnly` first-person camera clearance) and `BodyMesh` (`ShadowCastingSetting.On`) with matched `(Head = 0.75, Neck = 0.25)` collar weights.
  * Normalized humanoid armature weight painting and untextured matte clay material assignment (`Roughness = 0.85`, zero image/procedural textures).

### 1.2 Staged Rigged Character Sources & Exported Runtime Rigs

* **Tier-1 Staged Sources (`res/models/source/`):**
  * `res/models/source/BaseMesh_Female_4864_Rigged.blend` (`4864` base quads, Rigify humanoid source)
  * `res/models/source/BaseMesh_Male_4552_Rigged.blend` (`4552` base quads, Rigify humanoid source)
* **Tier-1 Master Blends & Tier-2 Runtime `.glb` Exports (`helpers/blender/build_character_models.py`):**
  * `res/models/FemaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlFemaleBase.glb` (`1.70 m` standing, `1.57 m` eye height, `MatFemaleClay`)
  * `res/models/MaleBaseMesh.blend` -> `src/Runtime/assets/models/MdlMaleBase.glb` (`1.85 m` standing, `1.72 m` eye height, `MatMaleClay`)
* **Provenance & Redistribution:** Authored and compiled for the BodyFPS project under the repository **MIT License** (`LICENSE`), adhering to the shared 51-bone humanoid deform `Armature`, `HeadMesh`/`BodyMesh` collar split, zero-texture clay material contract, and 9 grounded NLA locomotion clips (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`, `CrouchIdle`, `CrouchWalk`, `Jump`).

---

## 2. Game Engine & .NET Runtime

### 2.1 Godot Engine (`4.7.2-stable-mono`)

* **Component:** Godot Engine & `Godot.NET.Sdk` (`4.7.2`)
* **Website:** `https://godotengine.org/`
* **License:** **MIT License** (`Copyright (c) 2014-present Godot Engine contributors`, `Copyright (c) 2007-2014 Juan Linietsky, Ariel Manzur`)

### 2.2 .NET 10 Runtime & Base Class Libraries

* **Component:** Microsoft .NET `10.0` (`net10.0`)
* **Website:** `https://dotnet.microsoft.com/`
* **License:** **MIT License** (`Copyright (c) .NET Foundation and Contributors`)

---

## 3. Runtime & Test NuGet Libraries

### 3.1 Runtime Dependencies (`src/Runtime/Runtime.csproj`)

| Package | Version | License | Copyright / Attribution |
|---|---|---|---|
| **Apache log4net** | `3.4.0` | **Apache-2.0** (`https://www.apache.org/licenses/LICENSE-2.0`) | Copyright The Apache Software Foundation |
| **Microsoft.Extensions.DependencyInjection** | `10.0.10` | **MIT** | Copyright (c) .NET Foundation and Contributors |

### 3.2 Development & Test Dependencies (`src/Runtime.Tests/Runtime.Tests.csproj`, Source Clones Only)

| Package | Version | License | Notes |
|---|---|---|---|
| **MSTest** | `4.0.2` | **MIT** | Unit testing framework (`src/Runtime.Tests/` only; not shipped in release binaries) |
| **Moq** | `4.20.72` | **BSD-3-Clause** | Interface mocking in headless unit tests |
| **coverlet.collector** | `6.0.4` | **MIT** | Code coverage collector |
| **JunitXml.TestLogger** | `6.1.0` | **MIT** | JUnit XML test report logger |
