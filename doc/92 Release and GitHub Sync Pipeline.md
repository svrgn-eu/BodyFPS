# 92 Release & Dual-Host CI/CD Pipeline (GitLab -> GitHub) — BodyFPS

* **Internal Primary Pipeline:** `.gitlab-ci.yml` (`test` -> `build` -> `release` -> `github-sync`)
* **Public Downstream Workflows:** [`.github/workflows/ci.yml`](../.github/workflows/ci.yml), [`.github/workflows/pages.yml`](../.github/workflows/pages.yml), [`.github/workflows/release.yml`](../.github/workflows/release.yml)
* **Release & Hygiene Automation:** [`helpers/release/export_public_tree.py`](../helpers/release/export_public_tree.py), [`helpers/release/verify_public_hygiene.py`](../helpers/release/verify_public_hygiene.py), [`helpers/release/sync_public_tree.ps1`](../helpers/release/sync_public_tree.ps1), [`helpers/release/package_release.py`](../helpers/release/package_release.py), [`helpers/release/capture_showcase_media.py`](../helpers/release/capture_showcase_media.py)
* **Implemented Specification:** [`2026-12-10_GitHubShowcaseReadiness.md`](./features/implemented/2026-12-10_GitHubShowcaseReadiness.md)

---

## 1. Architectural Topology: Sequential Promotion (Never Parallel Local Push)

`BodyFPS` uses a **strictly sequential dual-host promotion model** (`Workstation -> Internal GitLab -> Sanitized Public GitHub`). Commits and tags are **never** dual-pushed in parallel from a developer workstation directly to both remotes.

### 1.1 Why Local Parallel Dual-Push Is Prohibited

1. **Workspace & Infrastructure Isolation:** The internal GitLab repository tracks private multi-agent governance files (`AGENTS.md`, `.agents/`, `.ai-domains`, `.ai-skills`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`) and `8` internal-only proportion reference boards under `img/` that are excluded from public redistribution.
2. **Pre-Publish Quality Gating:** Public GitHub receives updates **only after** the internal Windows runner fleet verifies that `100%` of headless C# `MSTest` unit tests pass and Godot `4.7.2-stable-mono` compiles and exports `BodyFPS.exe` without errors.
3. **Clean Public Commit History:** Rather than pushing raw internal commit history, the internal `github-sync` job materializes a clean, single-commit snapshot of the sanitized public tree (all tracked runtime, authoring, documentation, and workflow files outside the exclusion list) and verifies zero private-network or unlicensed-asset leaks before pushing to `github.com`.

### 1.2 End-to-End Pipeline Flow

```mermaid
flowchart TD
    DEV["Developer Workstation\ngit push origin main / v*.*.*"] --> GL_TEST

    subgraph InternalGitLab["1. Internal Self-Hosted GitLab (.gitlab-ci.yml — Sequential Gate)"]
        GL_TEST["Stage 1: test\nrun-unit-tests (dotnet test -c Release)"] --> GL_BUILD["Stage 2: build\nbuild-windows (fgvm Godot 4.7.2 import + ExportRelease)"]
        GL_BUILD -->|"Tag pipelines only ($CI_COMMIT_TAG)"| GL_REL["Stage 3: release\nrelease-tag (permanent internal .exe archive)"]
        GL_BUILD -->|"main or tag + $GITHUB_PAT configured"| GL_SYNC["Stage 4: github-sync\nexport_public_tree.py + verify_public_hygiene.py\n-> push main + Ensure-GitHubWorkflowPages\n+ auto-tag missing v<SemVer>"]
    end

    subgraph PublicGitHub["2. Public GitHub Actions (.github/workflows/ — Triggered Afterwards in Parallel)"]
        GH_CI["ci.yml (ubuntu-latest + windows-latest)\nHygiene Audit + R1/R3 Static Checks + Build + MSTest"]
        GH_PAGES["pages.yml (ubuntu-latest, push main + workflow_dispatch)\nDeploys doc/site/ + doc/media/ to GitHub Pages"]
        GH_REL["release.yml (windows-latest, v*.*.* tags + workflow_dispatch)\npackage_release.py -> win-x64.zip + linux-x64.tar.gz + SHA256SUMS.txt"]
    end

    GL_SYNC -->|"Sanitized main push"| GH_CI
    GL_SYNC -->|"Sanitized main push (+ initial dispatch)"| GH_PAGES
    GL_SYNC -->|"Auto v<SemVer> or explicit tag push"| GH_REL
```

---

## 2. Internal GitLab Pipeline Stages (`.gitlab-ci.yml`)

`.gitlab-ci.yml` defines four ordered stages executed on self-hosted Windows runners:

| Stage Order | Stage Name | Job Name | Runner Tags | `needs` Dependency | Trigger Condition |
|---|---|---|---|---|---|
| **1** | `test` | `run-unit-tests` | `[windows, visualstudio]` | *(none — entry gate)* | Merge requests, default branch (`main`), or tags |
| **2** | `build` | `build-windows` | `[windows, godot, fgvm]` | `run-unit-tests` | Merge requests, default branch (`main`), or tags |
| **3** | `release` | `release-tag` | `[windows, powershell]` | `build-windows` *(with artifacts)* | Git tag pipelines only (`$CI_COMMIT_TAG`) |
| **4** | `github-sync` | `github-sync` | `[windows, python, powershell]` | `run-unit-tests`, `build-windows` | `($CI_COMMIT_BRANCH == $CI_DEFAULT_BRANCH \|\| $CI_COMMIT_TAG) && $GITHUB_PAT` |

### 2.1 Execution Mechanics & Failure Isolation

1. **`run-unit-tests` (`stage: test`):** Executes `dotnet test src/Runtime.Tests/Runtime.Tests.csproj -c Release` and publishes TRX, JUnit XML, and Cobertura coverage reports (`expire_in: 2 weeks`). Any failing unit test immediately halts the pipeline before Godot starts.
2. **`build-windows` (`stage: build`):** Reads `src/.fgvm-version` (`4.7.2-stable-mono`), activates the pinned Godot Mono toolchain via `fgvm`, runs a headless asset import pass (`--headless --editor --quit`), compiles `dotnet build -c ExportRelease`, exports `BodyFPS.exe` via the `"Windows Desktop"` preset, and flattens `BodyFPS.exe` to the downloadable artifact root (`expire_in: 2 weeks`). Any build or export error blocks both `release-tag` and `github-sync`.
3. **`release-tag` (`stage: release`):** Runs only on tagged commits (`$CI_COMMIT_TAG`), promoting the verified `build-windows` archive to permanent internal retention (`expire_in: never`).
4. **`github-sync` (`stage: github-sync`):**
   - Runs **sequentially after** `run-unit-tests` and `build-windows` succeed (`artifacts: false` so binary build drops are never committed into the Git export).
   - *Tag Concurrency Detail:* Because both `release-tag` and `github-sync` declare `needs` on `build-windows`, on a tagged commit (`v*.*.*`) those two post-build jobs run concurrently once `build-windows` passes. On ordinary `main` pushes, `release-tag` is skipped and `github-sync` runs alone after `build-windows`.
   - Inside `github-sync`:
     1. Invokes `export_public_tree.py` + `verify_public_hygiene.py --strict-release` when `python` is available in the runner service `PATH`, or falls back automatically to the 1:1 PowerShell equivalent [`helpers/release/sync_public_tree.ps1`](../helpers/release/sync_public_tree.ps1) (`-StrictRelease`) on Windows shell runners without Python in `PATH`.
     2. Initializes a fresh `main` Git repository inside `bin/public_tree`, commits the sanitized snapshot (`chore(release): sync sanitized tree (<short-sha>)`), and force-pushes `main` to `https://github.com/$GITHUB_REPO_OWNER/$GITHUB_REPO_NAME.git`.
     3. Runs `Ensure-GitHubWorkflowPages` *after* `git push --force github main` to ensure GitHub Pages is initialized with `{"build_type":"workflow"}` (automatically dispatching `pages.yml` via REST API on first-time Pages site creation and emitting explicit `HTTP <StatusCode>` warnings if permissions are insufficient).
     4. Publishes release tags automatically: on explicit `$CI_COMMIT_TAG` pipelines it pushes `$CI_COMMIT_TAG`; on `main` branch pipelines it reads `config/version="<SemVer>"` from [`src/Runtime/project.godot`](../src/Runtime/project.godot) and checks `GET /repos/{owner}/{repo}/releases/tags/v<SemVer>` for a published non-draft GitHub Release containing `*_win-x64.zip`—automatically creating (or re-creating if a prior tag failed before publishing binaries) and pushing annotated tag `v<SemVer>` so [`release.yml`](../.github/workflows/release.yml) builds and publishes the compiled Windows x64 game alongside GitHub's source archives.

---

## 3. Sanitized Public Export Boundary (`helpers/release/`)

[`helpers/release/export_public_tree.py`](../helpers/release/export_public_tree.py) and [`helpers/release/verify_public_hygiene.py`](../helpers/release/verify_public_hygiene.py) enforce a deterministic boundary between the internal repository and the public GitHub showcase repository:

| Category | Internal GitLab (`origin`) | Public GitHub (`github-sync` Export) | Enforcement Mechanism |
|---|---|---|---|
| **Runtime, Tests & Assets** (`src/`, `res/`, `doc/`, `helpers/`, `.github/`) | Tracked | **Published** | Exported from `git archive HEAD` |
| **Mandatory OSS Governance** ([`README.md`](../README.md), [`LICENSE`](../LICENSE), [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md), [`CONTRIBUTING.md`](../CONTRIBUTING.md)) | Tracked | **Published & Required** | Asserted non-empty (MIT + `CC-BY 3.0` **Eliber** attribution) |
| **CC-BY 3.0 Provenance Archive** (`img/Rigged Base Mesh/`) | Tracked | **Published** | Verified by `--public-ci` SHA-256 baseline check |
| **Internal-Only Reference Boards** (`8` non-Eliber files in `img/`) | Tracked | **Stripped** | `EXCLUDED_EXACT_PATHS` + `FORBIDDEN_EXACT_FILES` |
| **Internal AI & GitLab Config** (`AGENTS.md`, `.agents/`, `.ai-domains`, `.ai-skills`, `00 Copy_AI_Knowledge.bat`, `.gitlab-ci.yml`) | Tracked | **Stripped** | `EXCLUDED_EXACT_PATHS` / `EXCLUDED_PREFIXES` |
| **Private Hostnames, RFC-1918 Subnets & Local Vault Paths** | Permitted in internal-only files | **Strictly Prohibited (`0` matches)** | `REGEX_DENYLIST` scan across all public text files |

---

## 4. Downstream GitHub Actions Workflows (`.github/workflows/`)

Once `github-sync` finishes pushing the sanitized commit (and optional `v*.*.*` tag) to `github.com`, GitHub's cloud runners trigger **afterwards** and execute the applicable public workflows in parallel:

1. **Public Continuous Integration ([`.github/workflows/ci.yml`](../.github/workflows/ci.yml)):**
   - **Triggers:** Every `push` and `pull_request` on `main`.
   - **Matrix:** `ubuntu-latest` and `windows-latest` in parallel (`.NET 10.0.x` + Python `3.11`).
   - **Checks:** Runs `verify_public_hygiene.py` with `--strict-release`, static `check_r1_concept` and `check_r3_godot` audits (`0` broken links, `0` unauthorized textures/shaders), `dotnet build src/Runtime.sln -c Debug -warnaserror`, `dotnet test src/Runtime.sln -c Release`, and Tier-2 `--public-ci --skip-renders` verification.
2. **Static Showcase Microsite ([`.github/workflows/pages.yml`](../.github/workflows/pages.yml)):**
   - **Triggers:** Every `push` to `main` plus `workflow_dispatch` (invoked automatically by `Ensure-GitHubWorkflowPages` upon first-time Pages initialization).
   - **Action:** Copies [`doc/site/index.html`](./site/index.html), [`doc/site/style.css`](./site/style.css), and `doc/media/*` into `_site/` and publishes to **GitHub Pages** (`https://svrgn-eu.github.io/BodyFPS/`).
3. **Portable Desktop Release Packaging ([`.github/workflows/release.yml`](../.github/workflows/release.yml)):**
   - **Triggers:** Semantic version tag pushes (`v*.*.*` — pushed either automatically from `config/version` in [`src/Runtime/project.godot`](../src/Runtime/project.godot) on `main` syncs or via explicit tag pipelines) and manual `workflow_dispatch`.
   - **Action:** Provisions Godot Mono Win64 from [`src/.fgvm-version`](../src/.fgvm-version) on `windows-latest`, executes [`helpers/release/package_release.py`](../helpers/release/package_release.py) (compiling `Debug` editor assemblies before headless import, compiling `ExportRelease`, exporting and natively smoke-testing `BodyFPS.exe --headless --quit-after 5`, and packaging `BodyFPS_v<SemVer>_win-x64.zip`, `BodyFPS_v<SemVer>_linux-x64.tar.gz`, and `SHA256SUMS.txt` with `README.md`, `LICENSE`, and `THIRD_PARTY_NOTICES.md` at the archive root), and publishes them alongside GitHub's automatic source code archives to **GitHub Releases** on both `v*.*.*` tag pushes and `workflow_dispatch`.

---

## 5. Activation & Local Verification Runbook

### 5.1 Required Internal GitLab CI/CD Variables

`github-sync` remains dormant until the following variables are configured in the internal GitLab project (**Settings -> CI/CD -> Variables**):

| Variable Name | Recommended Flags | Purpose |
|---|---|---|
| `GITHUB_PAT` | **Masked**, **Protected** *(with `v*` Protected Tags)* | Fine-Grained GitHub PAT with **`Contents`**, **`Workflows`**, **`Pages`**, **`Administration`**, and **`Actions`** `Read and write` permissions (or Classic PAT with **`repo`** + **`workflow`** scopes) so `github-sync` can push branches/tags/workflows, initialize GitHub Pages (`POST /repos/{owner}/{repo}/pages`), and trigger `workflow_dispatch` runs |
| `GITHUB_REPO_OWNER` | Protected *(optional)* | Target GitHub username or organization slug (`svrgn-eu`, matching [`README.md`](../README.md) and [`doc/site/index.html`](./site/index.html)) |
| `GITHUB_REPO_NAME` | Protected *(optional)* | Target GitHub repository name (`BodyFPS`) |

> **Pre-Activation Note:** Public `svrgn-eu/BodyFPS` URLs are finalized per [`doc/features/implemented/2026-12-10_FinalizeGitHubOwnerPlaceholder.md`](./features/implemented/2026-12-10_FinalizeGitHubOwnerPlaceholder.md). Note that GitHub's default workflow `GITHUB_TOKEN` cannot perform first-time Pages site creation (`actions/configure-pages@v5` returns `404 Not Found`); `Ensure-GitHubWorkflowPages` initializes Pages automatically when `GITHUB_PAT` includes `Pages: Read and write` + `Administration: Read and write` on a Public (or Pages-eligible) repository, or **Settings -> Pages -> Build and deployment -> Source: GitHub Actions** can be enabled once in the GitHub UI.

### 5.2 Local Dry-Run Commands (Pre-Push Verification)

Verify the exact sanitized public tree and portable release archives locally on Windows before pushing to `origin`:

```powershell
# 1. Export the sanitized public tree into a temporary staging folder (--from-working-tree inspects uncommitted edits)
python helpers/release/export_public_tree.py --out-dir bin/public_tree --from-working-tree

# 2. Run the strict public hygiene & lifecycle scanner on the exported tree
python helpers/release/verify_public_hygiene.py --root bin/public_tree --strict-release

# 3. Build and smoke-test portable Windows x64 (.zip) & Linux x64 (.tar.gz) release bundles
python helpers/release/package_release.py
```

---

## 6. Related Documentation

* [`doc/90 Development Flows.md`](./90%20Development%20Flows.md) — Local build/test commands, Blender & UI asset regeneration, C# coding standards gate, and 4-tier E2E suite
* [`README.md`](../README.md) — Public repository landing page, demo goals, controls, and architecture overview
* [`CONTRIBUTING.md`](../CONTRIBUTING.md) — Public contributor coding standards and verification commands
* [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md) — **CC-BY 3.0** Eliber attribution and engine/library licenses
* [`2026-12-10_GitHubShowcaseReadiness.md`](./features/implemented/2026-12-10_GitHubShowcaseReadiness.md) — Full `v1.0.0` showcase readiness & release architecture specification
