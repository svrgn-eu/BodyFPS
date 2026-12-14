# Contributing to BodyFPS

Thank you for your interest in **BodyFPS** (`Godot 4.7.2-stable-mono` + `.NET 10` C#). Before submitting a pull request, please review the architectural constraints, coding standards, and verification gates below.

---

## 1. Core Architectural Constraints

1. **Zero 3D Textures & Zero Shaders (`doc/adr/ADR-0001-3d-showcase-viewport-and-camera.md`, `doc/adr/ADR-0002-2d-hud-crosshair-png-exception.md`):**
   * Do **not** add image textures, procedural textures, skyboxes, or `ShaderMaterial` nodes to 3D world geometry, character `.glb` assets, or UI scenes.
   * `src/Runtime/assets/ui/IcnCrosshair.png` is the sole permitted `.png` inside `src/Runtime/`. UI overlays and modals are styled exclusively via `src/Runtime/UI/Themes/Default.tres`.
   * Showcase screenshots and animated previews for documentation belong strictly in `doc/media/`.
2. **Single Playable Showcase Level:**
   * `src/Runtime/Levels/` must contain only `Lvl01Showcase/Lvl01Showcase.tscn`.
3. **Pure C# Domain Separation (`src/Runtime/Scripts/Core/`):**
   * Simulation kinematics, layout math, settings sanitization, and modal/overlay state live in `src/Runtime/Scripts/Core/` (`namespace Scripts.Core`) with **zero `using Godot;` dependencies**, linked directly into `src/Runtime.Tests/Runtime.Tests.csproj` for fast headless `MSTest` execution.
   * Service implementations linked into `src/Runtime.Tests/` must guard any Godot API usage behind `#if GODOT`.
4. **Two-Tier Asset & Naming Discipline (`doc/30 Asset Pipeline.md`, `doc/93 Resource Naming.md`):**
   * Keep Tier-1 `.blend` masters in `res/models/` and Tier-2 `.glb` exports in `src/Runtime/assets/models/`.
   * Use mandatory PascalCase role prefixes (`Sys`, `Lvl`, `Ent`, `Ui`, `Scr`, `Mdl`, `Icn`).
   * Never modify files inside `img/`.

---

## 2. Mandatory C# Coding Standards

All C# files in `src/Runtime/` and `src/Runtime.Tests/` must adhere strictly to these conventions (enforced under `-warnaserror` and `GenerateDocumentationFile`):

* `#nullable enable` on line 1 of every `.cs` file.
* **Allman braces** (`{` and `}` on their own lines) for all namespaces, types, properties, constructors, methods, and control blocks (including single-statement `if` / `else`).
* **Single `result` return variable** initialized at the top of every non-`void` method, with a single `return result;` at the end (no early returns).
* **Explicit `this.` qualifiers** on all instance field, property, and method accesses.
* **`#region` wrappers** (`#region Events`, `#region Properties`, `#region Construction` with inner `#region <ClassName>`, `#region Methods` with inner `#region <MethodName>`).
* **Complete XML documentation comments** (`/// <summary>`, `<param>`, `<returns>`, `<inheritdoc />`) on all types, interfaces, properties, constructors, and methods.
* **`//Do nothing` comments** inside intentionally empty `else` or `catch` branches.
* Preserve pinned dependencies (`log4net` `3.4.0`, `Microsoft.Extensions.DependencyInjection` `10.0.10`, `MSTest` `4.0.2`, `Moq` `4.20.72`).

---

## 3. Build, Test & Verification Workflow

Run all checks from the repository root (`PowerShell` or `bash`):

```bash
# 1. Compile Debug with warnings treated as errors
dotnet build src/Runtime.sln -c Debug -warnaserror

# 2. Run headless MSTest suite
dotnet test src/Runtime.sln -c Release --verbosity normal

# 3. Verify public hygiene & documentation links
python helpers/release/verify_public_hygiene.py --strict-release
python -m helpers.e2e.run_e2e --mode full --tier 2 --public-ci --skip-renders --out-dir bin/e2e_public_ci
```

If you have Godot `4.7.2-stable-mono` (`fgvm`) and Blender `5.3` installed locally, you can also run the full local pipeline:

```powershell
# Headless Godot import + ExportRelease build + Windows export
.\helpers\build.bat

# Full 4-tier E2E suite (Blender + Godot physics & rendering)
python -m helpers.e2e.run_e2e --mode full --tier all --out-dir bin/e2e_out
```

---

## 4. Feature & Bug Lifecycle (`doc/`)

* Place new backlog proposals in `doc/features/FuturePotential/`.
* Record architectural decisions as sequential ADRs under `doc/adr/` without modifying `_ADR_Template.md`.
* Never edit `doc/features/_Feature_Template.md` or `doc/bugs/_Bug_Template.md` in place.
