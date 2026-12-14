# Bug Report: GitHub Pages Deployment `404 Not Found` & Missing Automatic GitHub Releases

* **Status:** Solved (`2026-12-14`)
* **Created:** 2026-12-14
* **Resolved:** 2026-12-14
* **Severity:** High (Blocked public showcase microsite deployment and playable desktop binary downloads on GitHub)
* **Affected Components:** [`.github/workflows/pages.yml`](../../../.github/workflows/pages.yml), [`.github/workflows/release.yml`](../../../.github/workflows/release.yml), `.gitlab-ci.yml` (`github-sync`), [`doc/92 Release and GitHub Sync Pipeline.md`](../../92%20Release%20and%20GitHub%20Sync%20Pipeline.md), [`src/Runtime.Tests/ReleasePipelineTests.cs`](../../../src/Runtime.Tests/ReleasePipelineTests.cs)

## 🐛 Bug Description

Two downstream delivery defects occurred after the internal `github-sync` CI stage pushed the sanitized `main` branch snapshot to [`https://github.com/svrgn-eu/BodyFPS`](https://github.com/svrgn-eu/BodyFPS):

1. **GitHub Pages Deployment Failed on Every Sync (`Deploy Showcase Pages #1–#4`):**
   Every execution of [`.github/workflows/pages.yml`](../../../.github/workflows/pages.yml) (`b9917acb`, `43657f5d`, `aa8aa4f7`, `c65e9802`) failed after `1s` in the **`Setup Pages`** step (`actions/configure-pages@v5`) with `Error: Get Pages site failed ... HttpError: Not Found`, even after commit `43657f5` added `Ensure-GitHubWorkflowPages` to `.gitlab-ci.yml`.
2. **Zero GitHub Releases Built or Published Automatically (`No releases published`):**
   Although [`src/Runtime/project.godot`](../../../src/Runtime/project.godot) (`line 14`), [`src/Runtime/Runtime.csproj`](../../../src/Runtime/Runtime.csproj), and [`src/Runtime/Core/Services/Implementations/GameVersionService.cs`](../../../src/Runtime/Core/Services/Implementations/GameVersionService.cs) declared version `1.0.0` (and internal tag `v1.0.0` existed at commit `42405c3`), **no GitHub Release was automatically built or published** when sanitized commits reached GitHub `main`, leaving `https://github.com/svrgn-eu/BodyFPS/releases` empty (`No releases published`) and breaking the Windows/Linux download links in [`README.md`](../../../README.md) (`lines 29–30`) and [`doc/site/index.html`](../../site/index.html).

## 🔄 Steps to Reproduce

### Defect A — GitHub Pages `Setup Pages` Failure
1. Push a commit to internal `main` so `.gitlab-ci.yml` runs `run-unit-tests` -> `build-windows` -> `github-sync` and force-pushes `chore(release): sync sanitized tree (<short-sha>)` to `svrgn-eu/BodyFPS` (`main`).
2. Open **Deployments -> `github-pages`** (or **Actions -> `Deploy Showcase Pages`**) on `svrgn-eu/BodyFPS`.
3. Inspect the **`Setup Pages`** step in job `deploy`.
4. Observe immediate failure (`1s`): `Error: Get Pages site failed ... Error: Not Found` (`HttpError: Not Found`).

### Defect B — Missing Automatic GitHub Releases
1. Bump or maintain canonical semantic version `1.0.0` in [`src/Runtime/project.godot`](../../../src/Runtime/project.godot) (`config/version="1.0.0"`) and push `main` through `github-sync` (`b9917acb` -> `c65e9802`).
2. Navigate to **`https://github.com/svrgn-eu/BodyFPS/releases`**.
3. Observe **`No releases published`** (zero tags pushed to GitHub, zero runs of [`.github/workflows/release.yml`](../../../.github/workflows/release.yml)).
4. *(Secondary)* Trigger [`.github/workflows/release.yml`](../../../.github/workflows/release.yml) manually via `workflow_dispatch` on `main`: step **`Publish GitHub Release`** was skipped because `github.ref` was `refs/heads/main` rather than `refs/tags/v*`.

## 🛑 Expected Behavior

1. **GitHub Pages Showcase Microsite:** Pushing the sanitized `main` branch initializes GitHub Pages (if not yet enabled), dispatches `pages.yml` on first-time initialization, and deploys `doc/site/` and `doc/media/` cleanly to `https://svrgn-eu.github.io/BodyFPS/` (emitting explicit HTTP status diagnostics if repository settings/token permissions block Pages creation).
2. **Automatic Release Builds & Publication:** When the sanitized public tree at semantic version `<SemVer>` (from `config/version="<SemVer>"` in [`src/Runtime/project.godot`](../../../src/Runtime/project.godot)) has no corresponding `v<SemVer>` tag on GitHub—or when a version bump / release tag is promoted—the pipeline automatically tags `v<SemVer>` on the sanitized public commit and runs [`.github/workflows/release.yml`](../../../.github/workflows/release.yml) to build, smoke-test, and publish `BodyFPS_v<SemVer>_win-x64.zip`, `BodyFPS_v<SemVer>_linux-x64.tar.gz`, and `SHA256SUMS.txt` to **GitHub Releases** (and manual `workflow_dispatch` also publishes or updates the release cleanly).

## 📸 Screenshots / Video

Captured empirical evidence from `svrgn-eu/BodyFPS` on `2026-12-14`:

1. **`github-pages deployments` (`4 deployments`, all failed on `main`):**
   * `chore(release): sync sanitized tree (c65e9802)` — Failed to deploy to `github-pages` by `svrgn-eu` via `Deploy Showcase Pages #4`
   * `chore(release): sync sanitized tree (aa8aa4f7)` — Failed to deploy to `github-pages` by `svrgn-eu` via `Deploy Showcase Pages #3`
   * `chore(release): sync sanitized tree (43657f5d)` — Failed to deploy to `github-pages` by `svrgn-eu` via `Deploy Showcase Pages #2`
   * `chore(release): sync sanitized tree (b9917acb)` — Failed to deploy to `github-pages` by `svrgn-eu` via `Deploy Showcase Pages #1`
2. **`Deploy Showcase Pages` -> `Setup Pages` (`1s`) error output:**
   ```text
   Run actions/configure-pages@v5
   Error: Get Pages site failed. Please verify that the repository has Pages enabled and configured to build using GitHub Actions, or consider exploring the `enablement` parameter for this action. Error: Not Found - https://docs.github.com/rest/pages/pages#get-a-apiname-pages-site
   Error: HttpError: Not Found - https://docs.github.com/rest/pages/pages#get-a-apiname-pages-site
   ```
3. **GitHub Repository `Releases` sidebar:**
   ```text
   Releases
   No releases published
   Create a new release
   ```

## 🖥️ Environment & Context

- **Environment:** Production CI/CD (`github-sync` -> Public GitHub Actions on `https://github.com/svrgn-eu/BodyFPS`)
- **Runner / Target Details:** `ubuntu-latest` GitHub-hosted runners ([`.github/workflows/pages.yml`](../../../.github/workflows/pages.yml), [`.github/workflows/release.yml`](../../../.github/workflows/release.yml)); Windows self-hosted upstream sync job (`.gitlab-ci.yml` `github-sync`)
- **Time of Issue:** `2026-12-11` through `2026-12-14` (commits `b9917acb`, `43657f5d`, `aa8aa4f7`, `c65e9802`)

## 📋 Additional Details

### 1. Evidence-Bound Root Cause Analysis

#### Root Cause A — GitHub Pages Uninitialized Site, Platform Token Restriction & Swallowed API Errors
1. **Uninitialized GitHub Pages Site & `GITHUB_TOKEN` Administration Restriction ([`.github/workflows/pages.yml`](../../../.github/workflows/pages.yml), `lines 35–36`):**
   * Step `Setup Pages` calls `actions/configure-pages@v5`, which issues `GET /repos/svrgn-eu/BodyFPS/pages`. Because GitHub Pages had not been initialized on the repository, the REST API returned `404 Not Found`.
   * GitHub platform security blocks the built-in workflow `GITHUB_TOKEN` from calling `POST /repos/{owner}/{repo}/pages` (`Create Pages site failed. Error: Resource not accessible by integration`), even with `enablement: true` and `permissions: pages: write`.
2. **Insufficient Documented PAT Scopes, Pre-Push Ordering & Swallowed Exception in `Ensure-GitHubWorkflowPages` (`.gitlab-ci.yml`; [`doc/92 Release and GitHub Sync Pipeline.md`](../../92%20Release%20and%20GitHub%20Sync%20Pipeline.md)):**
   * [`doc/92 Release and GitHub Sync Pipeline.md`](../../92%20Release%20and%20GitHub%20Sync%20Pipeline.md) previously omitted Fine-Grained PAT **`Pages: Read and write`**, **`Administration: Read and write`**, and **`Actions: Read and write`** scopes required to create a Pages site via REST API and dispatch `pages.yml`.
   * `.gitlab-ci.yml` caught all `Invoke-RestMethod -Method Post` failures and downgraded them to `Write-Host "GitHub Pages API check note: ..."`, and did not dispatch `pages.yml` after first-time site creation (racing behind the `push` webhook).

#### Root Cause B — Missing Automatic Release Triggering on `main` & Broken `workflow_dispatch` Publish Condition
1. **Tag-Only Trigger vs. `main`-Only Orphan Syncs ([`.github/workflows/release.yml`](../../../.github/workflows/release.yml); `.gitlab-ci.yml`):**
   * [`.github/workflows/release.yml`](../../../.github/workflows/release.yml) triggered automatically **only** on `push.tags: ["v*.*.*"]`, while `github-sync` only pushed tags when `$env:CI_COMMIT_TAG` was non-empty.
   * Internal tag `v1.0.0` (`42405c3`) predated the `github-sync` runner/CRLF fixes (`b9917acb`..`c65e9802` ran on `main` with `$env:CI_COMMIT_TAG` empty), so zero `v*.*.*` tags ever reached GitHub, and `github-sync` did not auto-tag missing `v<SemVer>` releases from [`src/Runtime/project.godot`](../../../src/Runtime/project.godot).
2. **`workflow_dispatch` Skipped `Publish GitHub Release` ([`.github/workflows/release.yml`](../../../.github/workflows/release.yml)):**
   * Step `Publish GitHub Release` gated execution on `startsWith(github.ref, 'refs/tags/v')` and omitted `tag_name`, skipping release publication whenever dispatched manually on `main`.

---

### 2. Implemented Resolution & Verification Evidence (`2026-12-14`)

1. **Upstream `github-sync` Hardening (`.gitlab-ci.yml`, `lines 227–310`):**
   * Updated `GITHUB_PAT` permissions (documented in [`doc/92 Release and GitHub Sync Pipeline.md`](../../92%20Release%20and%20GitHub%20Sync%20Pipeline.md) and Vault `domain-gitlab-cicd.md`) to include Fine-Grained **`Contents`**, **`Workflows`**, **`Pages`**, **`Administration`**, and **`Actions`** `Read and write`.
   * Re-ordered `Ensure-GitHubWorkflowPages` to execute *after* `git push --force github main`, added automatic `POST /repos/{owner}/{repo}/actions/workflows/pages.yml/dispatches` (`{"ref":"main"}`) whenever Pages is newly initialized or switched to `"workflow"`, and replaced silent catch blocks with explicit `Write-Warning` HTTP status diagnostics.
   * Added automatic version-driven release tagging on `main` branch syncs: parses `config/version="<SemVer>"` from [`src/Runtime/project.godot`](../../../src/Runtime/project.godot), queries `git ls-remote --tags github "refs/tags/v$semver"`, and automatically creates and pushes annotated tag `v<SemVer>` whenever missing on GitHub.
2. **Downstream `release.yml` & Fresh-Checkout `package_release.py` Hardening ([`.github/workflows/release.yml`](../../../.github/workflows/release.yml), [`helpers/release/package_release.py`](../../../helpers/release/package_release.py)):**
   * Fixed fresh-checkout headless import failure in [`helpers/release/package_release.py`](../../../helpers/release/package_release.py): compiled `dotnet build -c Debug` *before* running `godot --headless --editor --quit` (followed by `dotnet build -c ExportRelease` prior to `--export-release`), preventing `ERROR: Failed to create an autoload, script 'res://Core/Services/ServiceLocator.cs' is not compiling.` when `.godot/mono/temp/bin/Debug/` is absent on fresh CI checkouts.
   * Switched [`.github/workflows/release.yml`](../../../.github/workflows/release.yml) to `runs-on: windows-latest` so `Godot_v4.7.2-stable_mono_win64_console.exe` natively stamps Windows PE metadata and smoke-tests `BodyFPS.exe --headless --quit-after 5` before publishing `BodyFPS_v<SemVer>_win-x64.zip`, `BodyFPS_v<SemVer>_linux-x64.tar.gz`, and `SHA256SUMS.txt` alongside GitHub's source code archives.
   * Updated `.gitlab-ci.yml` (`github-sync`) to verify `GET /repos/{owner}/{repo}/releases/tags/v<SemVer>` has an attached non-draft `*_win-x64.zip` release asset (automatically replacing bare tags from interrupted runs so `release.yml` builds and attaches the compiled Windows binary).
   * Enabled `Publish GitHub Release` (`softprops/action-gh-release@v2`) on both `startsWith(github.ref, 'refs/tags/v')` and `github.event_name == 'workflow_dispatch'` with explicit `tag_name: ${{ steps.meta.outputs.tag_name }}`.
3. **Regression Tests & Empirical Gate Results:**
   * Added `4` unit/regression tests in [`src/Runtime.Tests/ReleasePipelineTests.cs`](../../../src/Runtime.Tests/ReleasePipelineTests.cs) covering canonical SemVer alignment, `release.yml` tag + `workflow_dispatch` publishing, `pages.yml` contract, and `.gitlab-ci.yml` post-push Pages init + auto-release tagging.
   * `dotnet build src/Runtime.sln -c Debug -warnaserror` -> **0 warnings, 0 errors**.
   * `dotnet test src/Runtime.sln -c Release` -> **73 / 73 tests passed** (verified on both internal tree and sanitized exported public tree).
   * `export_public_tree.py` + `verify_public_hygiene.py --strict-release` + `check_r1_concept.py` / Tier-2 `--public-ci` -> **PASS (`0` violations, `0` broken links)**.
