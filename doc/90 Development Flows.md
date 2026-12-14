# 90 Development Flows & CI/CD — BodyFPS

* **Local Build Wrapper:** `helpers/build.bat`
* **E2E Verification Suite:** `helpers/e2e/run_e2e.py` (`helpers/e2e/run_e2e.ps1`)
* **Release & Public Hygiene Tools:** `helpers/release/verify_public_hygiene.py`, `helpers/release/export_public_tree.py`, `helpers/release/package_release.py`, `helpers/release/capture_showcase_media.py`
* **CI/CD Pipelines:** `.gitlab-ci.yml` (self-hosted Windows runners) and `.github/workflows/` (`ci.yml`, `pages.yml`, `release.yml`)

---

## 1. Local Build, Test & Packaging Workflows

### 1.1 Fast Headless Unit Test & C# Compilation Loop

Run all `73` headless `MSTest` unit tests (`SmokeTests`, `FirstPersonKinematicsTests`, `CoreServicesTests`, `CrosshairLayoutTests`, `PauseMenuTests`, `CharacterSelectionPreviewTests`, `PlayerSettingsModelTests`, `ShowcaseOverlayStateTests`, and `ReleasePipelineTests`) without launching Godot:

```powershell
dotnet test src\Runtime.sln -c Release --verbosity normal
```

Compile Debug (treating all C# and XML-doc warnings as errors) and `ExportRelease` assemblies:

```powershell
dotnet build src\Runtime.sln -c Debug -warnaserror
dotnet build src\Runtime.sln -c ExportRelease
```

### 1.2 Full 5-Step Local Verification & Windows Desktop Export (`helpers/build.bat`)

Execute `helpers/build.bat` from the repository root to run the complete local Windows pipeline:

```powershell
.\helpers\build.bat
```

`helpers/build.bat` executes sequentially:
1. Reads `src/.fgvm-version` (`4.7.2-stable-mono`).
2. Runs `dotnet test "src\Runtime.sln" -c Release --verbosity normal`.
3. Activates the pinned Godot Mono toolchain via `fgvm set`.
4. Runs a headless editor asset import pass (`--headless --editor --quit`) inside `src/Runtime/`.
5. Compiles `ExportRelease` and exports `bin/CI_Build/BodyFPS.exe` using `src/Runtime/export_presets.cfg`.

### 1.3 Public Hygiene Audit & Portable Multi-Platform Release Packaging (`helpers/release/`)

Verify public repository hygiene and build portable `Windows x64` (`.zip`) + `Linux x64` (`.tar.gz`) release archives with SHA-256 checksums:

```powershell
# Verify zero private LAN/path leaks, zero backup .blend1/.blend2 files, and v1.0.0 feature-lifecycle closure
python helpers/release/verify_public_hygiene.py --strict-release

# Export sanitized public GitHub tree into bin/public_tree and verify it
python helpers/release/export_public_tree.py --out-dir bin/public_tree
python helpers/release/verify_public_hygiene.py --root bin/public_tree --strict-release

# Build, headless-smoke-test (5 frames), and package win-x64 + linux-x64 archives + SHA256SUMS.txt
python helpers/release/package_release.py
```

---

## 2. Regenerating Tier-1 & Tier-2 Assets

### 2.1 Rigged Female & Male Character Base Meshes (`FemaleBaseMesh.blend`, `MaleBaseMesh.blend`, `Mdl*.glb`)

`res/models/FemaleBaseMesh.blend` (`1.70 m`) and `res/models/MaleBaseMesh.blend` (`1.85 m`) are compiled deterministically from `res/models/source/BaseMesh_Female_4864_Rigged.blend` and `res/models/source/BaseMesh_Male_4552_Rigged.blend`:

1. Edit `helpers/blender/build_character_models.py` (never modify files inside `img/`).
2. Run Blender 5.3 in background mode from the repository root:
   ```powershell
   & "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python helpers/blender/build_character_models.py
   ```
3. Run the headless Godot import pass so `src/Runtime/assets/models/MdlFemaleBase.glb.import` and `src/Runtime/assets/models/MdlMaleBase.glb.import` refresh cleanly.

### 2.2 Center-Screen `32x32` Crosshair PNG (`IcnCrosshair.png`)

1. Edit `helpers/ui/generate_crosshair_png.py`.
2. Regenerate `res/ui/IcnCrosshair.png` and `src/Runtime/assets/ui/IcnCrosshair.png`:
   ```powershell
   python helpers/ui/generate_crosshair_png.py
   ```
3. Re-import in headless Godot and run `dotnet test src\Runtime.sln -c Release`.

### 2.3 Documentation Showcase Captures (`doc/media/`)

Regenerate `doc/media/showcase_hero_loop.webp` and `doc/media/shot_01_downward_fullbody.png` through `doc/media/shot_04_character_preview_and_telemetry.png`:

```powershell
python helpers/release/capture_showcase_media.py
```

---

## 3. Mandatory C# Coding Standards Gate

All C# files under `src/Runtime/` and `src/Runtime.Tests/` must adhere to the repository coding standard:
* `#nullable enable` on line 1 of every `.cs` file (`<Nullable>enable</Nullable>` active in both `.csproj` files).
* **Allman braces** on every namespace, type, method, constructor, property, and control block.
* **Single `result` return variable** initialized at the top of every non-`void` method (zero early `return` statements).
* **Explicit `this.` qualifiers** on all instance fields, properties, and methods.
* **`#region` wrappers** (`Events`, `Properties`, `Construction` with inner `#region <ClassName>`, `Methods` with inner `#region <MethodName>`) plus complete XML documentation comments (`/// <summary>`).
* **`//Do nothing` comments** inside intentionally empty `else` or `catch` branches.

---

## 4. Automated 4-Tier E2E Verification Suite (`helpers/e2e/`)

`helpers/e2e/run_e2e.py` performs opaque-box end-to-end verification across documentation, Blender 5.3 geometry/rigging/renders, C# unit tests, and live Godot `4.7.2` runtime physics, UI modals, and rendered screenshots:

```powershell
# Full 4-tier workstation E2E run (requires Blender 5.3 + Godot 4.7.2-stable-mono)
.\helpers\e2e\run_e2e.ps1
python -m helpers.e2e.run_e2e --mode full --tier all --out-dir bin/e2e_out

# Headless public CI static & build verification (no GPU / Blender / Godot binary required)
python -m helpers.e2e.run_e2e --mode full --tier 2 --public-ci --skip-renders --out-dir bin/e2e_public_ci
```

* **Tier 1 (`helpers/e2e/tiers/tier1_features.py`):** Verifies R1 concept/ADR/link integrity (`check_r1_concept.py`), R2 Blender dual-rig (`1.70 m` Female & `1.85 m` Male) zero textures, 51-bone normalized weights, 9-clip clearance, deformation & multi-angle renders (`check_r2_blender.py`), and R3 Godot build, import, locomotion, 3D character selection preview, `F1`/`F3` showcase overlay, and collision (`check_r3_godot.py`).
* **Tier 2 (`helpers/e2e/tiers/tier2_boundaries.py`):** Tests `±85°` pitch clamping, opposing-input cancellation, `img/` SHA-256 immutability, zero-texture runtime audit, `1.30 m` `BlockCrouchLintel` overhead stand-up lock, pure-forward sprint directional gating, and perimeter wall containment.
* **Tier 3 (`helpers/e2e/tiers/tier3_combinations.py`):** Tests simultaneous diagonal strafe + mouse pitch/yaw + oblique obstacle sliding, sprint-jump momentum conservation, and character rig swaps with gait-phase transfer.
* **Tier 4 (`helpers/e2e/tiers/tier4_scenarios.py`):** Executes multi-waypoint room traversal scenarios and emits `bin/e2e_out/e2e_report.json` and `bin/e2e_out/e2e_report.md`.

---

## 5. Dual-Host CI/CD Pipelines (`.gitlab-ci.yml` & `.github/workflows/`)

See [`doc/92 Release and GitHub Sync Pipeline.md`](./92%20Release%20and%20GitHub%20Sync%20Pipeline.md) for the complete sequential promotion topology (`Workstation -> Internal GitLab -> Sanitized Public GitHub`):

1. **Internal GitLab Stages (`.gitlab-ci.yml`):**
   * `test` (`run-unit-tests`): Runs `dotnet test` in `Release` mode with TRX, JUnit XML, and Cobertura coverage (`expire_in: 2 weeks`).
   * `build` (`build-windows`): Provisions `src/.fgvm-version`, runs headless Godot asset import, compiles `ExportRelease`, and flattens `BodyFPS.exe` to the zip root (`expire_in: 2 weeks`).
   * `release` (`release-tag`): Retains tagged Windows archives permanently (`expire_in: never`).
   * `github-sync` (`github-sync`): Exports the sanitized tree via `export_public_tree.py`, runs `verify_public_hygiene.py --strict-release`, and pushes `main` / `v*.*.*` tags to GitHub.
2. **Public GitHub Actions Workflows (`.github/workflows/`):**
   * `ci.yml`: Runs on `ubuntu-latest` and `windows-latest` (`verify_public_hygiene.py --strict-release`, `check_r1_concept` + `check_r3_godot` static audits, `dotnet build -c Debug -warnaserror`, `dotnet test -c Release`, and Tier-2 `--public-ci --skip-renders`).
   * `pages.yml`: Deploys `doc/site/` + `doc/media/` to **GitHub Pages**.
   * `release.yml`: Packages `BodyFPS_v<SemVer>_win-x64.zip`, `BodyFPS_v<SemVer>_linux-x64.tar.gz`, and `SHA256SUMS.txt` via `package_release.py` and publishes them to **GitHub Releases** on `v*.*.*` tags.
