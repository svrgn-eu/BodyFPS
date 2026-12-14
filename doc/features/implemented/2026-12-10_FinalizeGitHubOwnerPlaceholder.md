# Finalize GitHub Owner Placeholder Across Public Showcase Links

* **Status:** Implemented (Finalized to `svrgn-eu` on 2026-12-11)
* **Created:** 2026-12-10
* **Updated:** 2026-12-11
* **Parent Specification:** [GitHub Public Showcase Readiness (`PUB-8`, `PUB-9`)](../implemented/2026-12-10_GitHubShowcaseReadiness.md)
* **Target Engine:** Godot `4.7.2-stable-mono` (`net10.0`, `Godot.NET.Sdk/4.7.2`)

## 📖 Overview
Replace the temporary `<owner>` URL and badge placeholder across `README.md`, `doc/site/index.html`, and related public links once the target GitHub organization or user namespace (`GITHUB_REPO_OWNER`) for `BodyFPS` is finalized, then transition this specification to `doc/features/implemented/` so `doc/features/review/` becomes completely empty.

## 🎯 Goals & Use Cases
- **Goal 1 (Live Public URLs & Badges):** Point every GitHub repository link, GitHub Actions CI status badge, GitHub Releases download button, and GitHub Pages showcase URL to the authoritative `https://github.com/<final-owner>/BodyFPS` and `https://<final-owner>.github.io/BodyFPS/` endpoints.
- **Use Case A (Owner Assignment Before First Public Push):** The maintainer confirms the target GitHub account/organization, updates the `<owner>` placeholder across all public-facing files, verifies the badges and release download links resolve with HTTP 200 after the first `github-sync` and `pages.yml` deployment, and archives this spec under `doc/features/implemented/`.

## 👥 Target Audience / User Roles
- **Repository Maintainer / Release Engineer:** Finalizing public repository coordinates and confirming GitHub Actions / GitHub Pages deployment URLs.
- **External Visitors & Evaluators:** Following clickable badges, release download buttons, and showcase microsite links in `README.md` and `doc/site/index.html`.

## ⚙️ Functional Requirements
- [x] **Requirement 1 (Update `README.md` Coordinates):** Replace every `<owner>` occurrence in `README.md` (CI status badge, GitHub Pages link, GitHub Releases download links, and `git clone` URL) with the finalized GitHub account or organization handle (`svrgn-eu`).
- [x] **Requirement 2 (Update `doc/site/index.html` Coordinates):** Replace every `<owner>` occurrence in `doc/site/index.html` (canonical repository link, `releases/latest` download links for Windows `x64` and Linux `x64`, and footer links) with the finalized GitHub handle (`svrgn-eu`).
- [x] **Requirement 3 (Verify Internal GitLab `github-sync` Variables):** Confirm CI/CD variables `GITHUB_REPO_OWNER` (`svrgn-eu`), `GITHUB_REPO_NAME` (`BodyFPS`), and masked `GITHUB_PAT` are configured on the internal GitLab project before running the `github-sync` job.
- [x] **Requirement 4 (Lifecycle Closure):** Verify `python helpers/release/verify_public_hygiene.py --strict-release` and `check_r1_concept.py` pass with zero errors, mark this specification `[x]` Implemented, and move it to `doc/features/implemented/`.

## 🎨 UI/UX Design & Interactions
- `README.md` top badges (`CI`, `Pages`, `Release`, `License`) and `doc/site/index.html` download CTA buttons (`Download Windows x64`, `Download Linux x64`) must route directly to live GitHub Pages and GitHub Releases endpoints without displaying `<owner>` in rendered text or URLs.

## 💻 Technical Details
- **Files to Update:**
  - `README.md`
  - `doc/site/index.html`
  - `doc/92 Release and GitHub Sync Pipeline.md` (replace `<owner>` example URLs once finalized)
  - `doc/site/style.css` (audit for any `<owner>` comments/references if added)
- **Verification Search:** Run `git grep "<owner>"` across `README.md` and `doc/site/` to confirm zero remaining placeholder occurrences before archiving this specification.

## 🧪 Testing Plan
- Run `python helpers/release/verify_public_hygiene.py --strict-release` and `check_r1_concept.py` (`0` broken references, `0` hygiene leaks).
- Confirm `https://<final-owner>.github.io/BodyFPS/` renders `doc/site/index.html` + `doc/media/*` with `0` HTTP 404 assets.
- Confirm `https://github.com/<final-owner>/BodyFPS/releases/latest` serves `BodyFPS_v1.0.0_win-x64.zip`, `BodyFPS_v1.0.0_linux-x64.tar.gz`, and `SHA256SUMS.txt`.

## 🔗 Related Resources
- [Repository Root README (`README.md`)](../../../README.md)
- [Static Showcase Microsite (`doc/site/index.html`)](../../site/index.html)
- [GitHub Public Showcase Readiness Specification](../implemented/2026-12-10_GitHubShowcaseReadiness.md)
- [90 Development Flows & CI/CD](../../90%20Development%20Flows.md)
- [92 Release & Dual-Host CI/CD Pipeline (GitLab -> GitHub)](../../92%20Release%20and%20GitHub%20Sync%20Pipeline.md)
