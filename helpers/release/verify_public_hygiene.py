"""Verify that the repository or exported public tree passes all public hygiene rules."""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path


BINARY_EXTENSIONS: set[str] = {
    ".blend",
    ".blend1",
    ".blend2",
    ".glb",
    ".gltf",
    ".png",
    ".jpg",
    ".jpeg",
    ".webp",
    ".zip",
    ".gz",
    ".tar",
    ".exe",
    ".dll",
    ".pck",
    ".uid",
    ".bin",
    ".pdb",
    ".pyc",
    ".pyo",
    ".so",
    ".dylib",
    ".woff",
    ".woff2",
    ".ttf",
}

SKIP_DIR_PARTS: set[str] = {
    ".git",
    ".godot",
    "bin",
    "obj",
    "TestResults",
    "__pycache__",
}

# Build regex denylist patterns via joined string tuples so this script never self-matches.
REGEX_DENYLIST: tuple[tuple[str, re.Pattern[str]], ...] = (
    (
        "private_fqdn",
        re.compile("".join([r"\.", "fri", "tz", r"\.", "box"]), re.IGNORECASE),
    ),
    (
        "rfc1918_192_168",
        re.compile("".join([r"\b", "192", r"\.", "168", r"\.", r"\d{1,3}\.\d{1,3}\b"])),
    ),
    (
        "rfc1918_10_subnet",
        re.compile(
            "".join(
                [
                    r"(?<!MinimumVisualStudioVersion = )",
                    r"\b",
                    "10",
                    r"\.",
                    r"\d{1,3}\.\d{1,3}\.\d{1,3}\b",
                ]
            )
        ),
    ),
    (
        "workstation_vault_path",
        re.compile("".join(["D:", r"\\", "Da", "ta", r"\\", "One", "Drive"]), re.IGNORECASE),
    ),
    (
        "baget_secret_token",
        re.compile("".join(["BAGET", "_", "API", "_", "KEY"])),
    ),
    (
        "github_pat_assignment",
        re.compile("".join(["GITHUB", "_", "PAT", "="])),
    ),
)

FORBIDDEN_EXACT_FILES: tuple[str, ...] = (
    "AGENTS.md",
    ".ai-domains",
    ".ai-skills",
    "00 Copy_AI_Knowledge.bat",
    ".gitlab-ci.yml",
    "export_credentials.cfg",
    ".env",
    "secrets.yaml",
    "res/models/FemaleBaseMesh.20161205.blend",
    "res/models/FemaleBaseMesh.20261206.blend",
    "doc/features/review/Code Review Prompt.txt",
    "img/Female Basemesh for sculpting - UPDATED.blend",
    "img/Side View.jpg",
    "img/Back View.jpg",
    "img/Front View.jpg",
    "img/Top View.jpg",
    "img/Hand Detail.jpg",
    "img/human-female-low-poly-base-mesh-3d-model-342d8ebc42.webp",
    "img/thumbnail_9f17e752-6f21-4005-b9fe-e81c5738823f.png.512x512_q85_crop-,.jpg.webp",
)

FORBIDDEN_DIR_PREFIXES: tuple[str, ...] = (
    ".agents/",
)

FORBIDDEN_EXTENSIONS: tuple[str, ...] = (
    ".blend1",
    ".blend2",
)

ALLOWED_REVIEW_DOCS: set[str] = set()


def verify_public_hygiene(root: Path, strict_release: bool = False) -> list[str]:
    """Scan root directory for hygiene, licensing, forbidden-file, and lifecycle violations."""
    violations: list[str] = []
    root_resolved = root.resolve()

    if not root_resolved.is_dir():
        return [f"Target root directory does not exist: {root_resolved}"]

    # 1. Mandatory root governance files
    readme_path = root_resolved / "README.md"
    license_path = root_resolved / "LICENSE"
    notices_path = root_resolved / "THIRD_PARTY_NOTICES.md"
    contrib_path = root_resolved / "CONTRIBUTING.md"

    for req_file in (readme_path, license_path, notices_path, contrib_path):
        if not req_file.is_file() or req_file.stat().st_size == 0:
            violations.append(f"Missing or empty mandatory root governance file: {req_file.name}")

    if license_path.is_file():
        lic_txt = license_path.read_text(encoding="utf-8", errors="replace")
        if "MIT" not in lic_txt:
            violations.append("LICENSE does not declare the MIT License.")

    if notices_path.is_file():
        not_txt = notices_path.read_text(encoding="utf-8", errors="replace")
        if "CC-BY 3.0" not in not_txt or "Eliber" not in not_txt:
            violations.append("THIRD_PARTY_NOTICES.md must contain both 'CC-BY 3.0' and 'Eliber'.")

    # 2. Forbidden files & directories
    for rel_forbidden in FORBIDDEN_EXACT_FILES:
        if (root_resolved / rel_forbidden).exists():
            violations.append(f"Forbidden file present: {rel_forbidden}")

    for prefix in FORBIDDEN_DIR_PREFIXES:
        dir_candidate = root_resolved / prefix.rstrip("/")
        if dir_candidate.exists():
            violations.append(f"Forbidden directory present: {prefix}")

    # 3. Walk tree for backup extensions and regex denylist hits
    self_rel = "helpers/release/verify_public_hygiene.py"
    for path in sorted(root_resolved.rglob("*")):
        if not path.is_file():
            continue
        rel = path.relative_to(root_resolved).as_posix()
        if any(part in SKIP_DIR_PARTS for part in Path(rel).parts):
            continue

        rel_low = rel.lower()
        if any(rel_low.endswith(ext) for ext in FORBIDDEN_EXTENSIONS):
            violations.append(f"Forbidden backup file extension: {rel}")
            continue

        if rel == self_rel:
            continue

        if any(rel_low.endswith(ext) for ext in BINARY_EXTENSIONS):
            continue

        try:
            text = path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            continue

        for line_no, line in enumerate(text.splitlines(), start=1):
            for label, pattern in REGEX_DENYLIST:
                if pattern.search(line):
                    violations.append(f"Regex leak ({label}) in {rel}:{line_no}: {line.strip()[:120]}")

    # 4. Strict release lifecycle assertions
    if strict_release:
        ongoing_dir = root_resolved / "doc" / "features" / "ongoing"
        if ongoing_dir.is_dir():
            ongoing_mds = sorted(p.name for p in ongoing_dir.glob("*.md"))
            if ongoing_mds:
                violations.append(f"doc/features/ongoing/ must be empty, found: {ongoing_mds}")

        review_dir = root_resolved / "doc" / "features" / "review"
        if review_dir.is_dir():
            unexpected_review = sorted(
                p.name for p in review_dir.iterdir() if p.is_file() and p.name not in ALLOWED_REVIEW_DOCS
            )
            if unexpected_review:
                violations.append(
                    f"doc/features/review/ contains unexpected files for v1.0.0: {unexpected_review}"
                )

    return violations


def main() -> int:
    """CLI entrypoint for public hygiene verification."""
    parser = argparse.ArgumentParser(description="Verify public release hygiene for BodyFPS.")
    parser.add_argument(
        "--root",
        type=Path,
        default=Path(__file__).resolve().parents[2],
        help="Root directory to scan (defaults to repository root).",
    )
    parser.add_argument(
        "--strict-release",
        action="store_true",
        help="Also enforce v1.0.0 doc/features/ongoing and doc/features/review lifecycle checks.",
    )
    args = parser.parse_args()

    violations = verify_public_hygiene(root=args.root, strict_release=args.strict_release)
    if violations:
        print(f"[verify_public_hygiene] FAILED with {len(violations)} violation(s):", file=sys.stderr)
        for v in violations:
            print(f"  - {v}", file=sys.stderr)
        return 1

    print(
        f"[verify_public_hygiene] PASS (root={args.root.resolve()}, strict_release={args.strict_release})"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
