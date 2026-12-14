"""Export a sanitized public GitHub tree from the repository."""

from __future__ import annotations

import argparse
import io
import shutil
import subprocess
import sys
import tarfile
from pathlib import Path


EXCLUDED_EXACT_PATHS: set[str] = {
    "AGENTS.md",
    ".ai-domains",
    ".ai-skills",
    "00 Copy_AI_Knowledge.bat",
    ".gitlab-ci.yml",
    "img/Female Basemesh for sculpting - UPDATED.blend",
    "img/Side View.jpg",
    "img/Back View.jpg",
    "img/Front View.jpg",
    "img/Top View.jpg",
    "img/Hand Detail.jpg",
    "img/human-female-low-poly-base-mesh-3d-model-342d8ebc42.webp",
    "img/thumbnail_9f17e752-6f21-4005-b9fe-e81c5738823f.png.512x512_q85_crop-,.jpg.webp",
}

EXCLUDED_PREFIXES: tuple[str, ...] = (
    ".agents/",
    ".git/",
    "bin/",
    "TestResults/",
)

EXCLUDED_DIR_PARTS: set[str] = {
    ".godot",
    "bin",
    "obj",
    "__pycache__",
}

EXCLUDED_SUFFIXES: tuple[str, ...] = (
    ".blend1",
    ".blend2",
    ".pyc",
    ".tmp",
)

MANDATORY_ROOT_FILES: tuple[str, ...] = (
    "README.md",
    "LICENSE",
    "THIRD_PARTY_NOTICES.md",
    "CONTRIBUTING.md",
)


def _strip_dot_slash(rel_posix: str) -> str:
    norm = rel_posix.replace("\\", "/")
    while norm.startswith("./"):
        norm = norm[2:]
    return norm


def _is_excluded(rel_posix: str) -> bool:
    norm = _strip_dot_slash(rel_posix)
    if norm in EXCLUDED_EXACT_PATHS:
        return True
    if any(norm.startswith(prefix) for prefix in EXCLUDED_PREFIXES):
        return True
    parts = Path(norm).parts
    if any(part in EXCLUDED_DIR_PARTS for part in parts):
        return True
    if any(norm.lower().endswith(suffix) for suffix in EXCLUDED_SUFFIXES):
        return True
    return False


def _export_from_git_head(repo_root: Path, out_dir: Path) -> int:
    proc = subprocess.run(
        ["git", "archive", "--format=tar", "HEAD"],
        cwd=str(repo_root),
        capture_output=True,
        check=False,
    )
    if proc.returncode != 0:
        err_text = proc.stderr.decode("utf-8", errors="replace")
        raise RuntimeError(f"git archive HEAD failed (rc={proc.returncode}): {err_text}")

    count = 0
    with tarfile.open(fileobj=io.BytesIO(proc.stdout), mode="r:*") as tf:
        for member in tf.getmembers():
            if not member.isfile():
                continue
            rel_posix = _strip_dot_slash(member.name)
            if _is_excluded(rel_posix):
                continue
            dest = out_dir / rel_posix
            dest.parent.mkdir(parents=True, exist_ok=True)
            src_stream = tf.extractfile(member)
            if src_stream is None:
                continue
            with src_stream, dest.open("wb") as dst_stream:
                shutil.copyfileobj(src_stream, dst_stream)
            if member.mode & 0o111:
                try:
                    dest.chmod(dest.stat().st_mode | 0o755)
                except OSError:
                    pass
            count += 1
    return count


def _export_from_working_tree(repo_root: Path, out_dir: Path) -> int:
    proc = subprocess.run(
        ["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
        cwd=str(repo_root),
        capture_output=True,
        check=False,
    )
    if proc.returncode != 0:
        err_text = proc.stderr.decode("utf-8", errors="replace")
        raise RuntimeError(f"git ls-files failed (rc={proc.returncode}): {err_text}")

    count = 0
    for raw_entry in proc.stdout.split(b"\x00"):
        if not raw_entry:
            continue
        rel_posix = raw_entry.decode("utf-8", errors="surrogateescape").replace("\\", "/")
        if _is_excluded(rel_posix):
            continue
        src = repo_root / rel_posix
        if not src.is_file():
            continue
        dest = out_dir / rel_posix
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dest)
        count += 1
    return count


def export_public_tree(repo_root: Path, out_dir: Path, from_working_tree: bool = False) -> int:
    """Export sanitized repository tree to out_dir."""
    out_resolved = out_dir.resolve()
    repo_resolved = repo_root.resolve()
    if out_resolved == repo_resolved:
        raise ValueError("--out-dir cannot be the repository root itself.")

    if out_resolved.exists():
        shutil.rmtree(out_resolved)
    out_resolved.mkdir(parents=True, exist_ok=True)

    if from_working_tree:
        count = _export_from_working_tree(repo_resolved, out_resolved)
    else:
        count = _export_from_git_head(repo_resolved, out_resolved)

    missing_root = [f for f in MANDATORY_ROOT_FILES if not (out_resolved / f).is_file()]
    if missing_root:
        raise FileNotFoundError(
            f"Exported public tree is missing mandatory governance files: {missing_root}"
        )

    return count


def main() -> int:
    """CLI entrypoint for sanitized public tree export."""
    parser = argparse.ArgumentParser(description="Export sanitized public BodyFPS tree.")
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=Path("bin/public_tree"),
        help="Destination directory for sanitized public export.",
    )
    parser.add_argument(
        "--repo-root",
        type=Path,
        default=Path(__file__).resolve().parents[2],
        help="Repository root directory.",
    )
    parser.add_argument(
        "--from-working-tree",
        action="store_true",
        help="Export tracked + non-ignored working tree files instead of git HEAD.",
    )
    args = parser.parse_args()

    out_dir = args.out_dir if args.out_dir.is_absolute() else (args.repo_root / args.out_dir)
    count = export_public_tree(
        repo_root=args.repo_root,
        out_dir=out_dir,
        from_working_tree=args.from_working_tree,
    )
    print(f"[export_public_tree] Exported {count} sanitized files to {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
