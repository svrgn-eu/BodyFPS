"""Build, smoke-test, and package portable Windows x64 and Linux x64 releases."""

from __future__ import annotations

import argparse
import hashlib
import os
import platform
import re
import shutil
import stat
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from pathlib import Path


GODOT_ERROR_MARKERS: tuple[str, ...] = (
    "ERROR:",
    "SCRIPT ERROR:",
    "Parse Error",
)

ROOT_DOC_FILES: tuple[str, ...] = (
    "README.md",
    "LICENSE",
    "THIRD_PARTY_NOTICES.md",
)


def _run_cmd(cmd: list[str], cwd: Path, timeout: int = 300) -> tuple[int, str, str]:
    proc = subprocess.run(
        cmd,
        cwd=str(cwd),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=timeout,
    )
    return proc.returncode, proc.stdout, proc.stderr


def _read_fgvm_version(repo_root: Path) -> str:
    fgvm_file = repo_root / "src" / ".fgvm-version"
    if not fgvm_file.is_file():
        raise FileNotFoundError(f"Missing {fgvm_file}")
    version = fgvm_file.read_text(encoding="utf-8").strip()
    if not version:
        raise ValueError(f"Empty {fgvm_file}")
    return version


def _read_semver(repo_root: Path) -> str:
    proj_file = repo_root / "src" / "Runtime" / "project.godot"
    if not proj_file.is_file():
        raise FileNotFoundError(f"Missing {proj_file}")
    text = proj_file.read_text(encoding="utf-8", errors="replace")
    match = re.search(r'config/version\s*=\s*"([^"]+)"', text)
    if not match:
        raise ValueError(f"Missing config/version in {proj_file}")
    return match.group(1).strip()


def _resolve_godot_cli(fgvm_version: str, explicit_bin: Path | None) -> Path:
    if explicit_bin is not None:
        if not explicit_bin.is_file():
            raise FileNotFoundError(f"Explicit --godot-bin not found: {explicit_bin}")
        return explicit_bin

    env_bin = os.environ.get("GODOT_BIN", "").strip()
    if env_bin:
        candidate = Path(env_bin)
        if candidate.is_file():
            return candidate

    rc_set, _, err_set = _run_cmd(["fgvm", "set", fgvm_version], cwd=Path.cwd(), timeout=60)
    if rc_set != 0:
        raise RuntimeError(f"fgvm set {fgvm_version} failed (rc={rc_set}): {err_set}")

    rc_which, out_which, err_which = _run_cmd(["fgvm", "which"], cwd=Path.cwd(), timeout=60)
    if rc_which != 0 or not out_which.strip():
        raise RuntimeError(f"fgvm which failed (rc={rc_which}): {err_which}")

    gui_path = Path(out_which.strip())
    if platform.system().lower() == "windows":
        console_candidate = gui_path.with_name(gui_path.stem + "_console.exe")
        if console_candidate.is_file():
            return console_candidate
    if not gui_path.is_file():
        raise FileNotFoundError(f"Resolved Godot executable does not exist: {gui_path}")
    return gui_path


def _check_godot_errors(out: str, err: str) -> list[str]:
    lines = (out + "\n" + err).splitlines()
    return [ln.strip() for ln in lines if any(marker in ln for marker in GODOT_ERROR_MARKERS)]


def _clean_export_dir(stage_dir: Path, repo_root: Path) -> None:
    for p in list(stage_dir.rglob("*")):
        if not p.is_file():
            continue
        low = p.name.lower()
        if low.endswith(".pdb") or low.endswith(".console.exe"):
            p.unlink()

    for doc_name in ROOT_DOC_FILES:
        src = repo_root / doc_name
        if not src.is_file():
            raise FileNotFoundError(f"Missing root release document: {src}")
        shutil.copy2(src, stage_dir / doc_name)


def _smoke_test_binary(binary_path: Path, cwd: Path) -> None:
    if not binary_path.is_file():
        raise FileNotFoundError(f"Smoke test binary missing: {binary_path}")

    if platform.system().lower() != "windows":
        binary_path.chmod(binary_path.stat().st_mode | stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH)

    rc, out, err = _run_cmd(
        [str(binary_path), "--headless", "--quit-after", "5"],
        cwd=cwd,
        timeout=90,
    )
    errors = _check_godot_errors(out, err)
    if rc != 0 or errors:
        raise RuntimeError(
            f"Headless 5-frame smoke test failed for {binary_path.name}: rc={rc}, errors={errors}, "
            f"out={out[-600:]}, err={err[-600:]}"
        )


def _package_zip(stage_dir: Path, zip_path: Path) -> None:
    if zip_path.is_file():
        zip_path.unlink()
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for item in sorted(stage_dir.rglob("*")):
            if item.is_file():
                arcname = item.relative_to(stage_dir).as_posix()
                zf.write(item, arcname=arcname)


def _package_tar_gz(stage_dir: Path, tar_path: Path) -> None:
    if tar_path.is_file():
        tar_path.unlink()
    with tarfile.open(tar_path, "w:gz") as tf:
        for item in sorted(stage_dir.rglob("*")):
            if not item.is_file():
                continue
            arcname = item.relative_to(stage_dir).as_posix()
            info = tf.gettarinfo(str(item), arcname=arcname)
            if item.name == "BodyFPS.x86_64" or item.suffix in (".sh", ".so"):
                info.mode = 0o755
            else:
                info.mode = 0o644
            with item.open("rb") as fh:
                tf.addfile(info, fh)


def _sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(65536), b""):
            h.update(chunk)
    return h.hexdigest().lower()


def package_release(
    repo_root: Path,
    out_dir: Path,
    godot_bin: Path | None = None,
    skip_smoke_test: bool = False,
) -> list[Path]:
    """Build ExportRelease, export Windows + Linux presets, smoke-test, and package archives."""
    fgvm_version = _read_fgvm_version(repo_root)
    semver = _read_semver(repo_root)
    sln_path = repo_root / "src" / "Runtime.sln"
    runtime_dir = repo_root / "src" / "Runtime"

    print(f"[package_release] Building Debug editor assemblies for BodyFPS v{semver} (Godot {fgvm_version})...")
    rc_dbg, out_dbg, err_dbg = _run_cmd(
        ["dotnet", "build", str(sln_path), "-c", "Debug", "--nologo"],
        cwd=repo_root,
        timeout=240,
    )
    if rc_dbg != 0:
        raise RuntimeError(f"dotnet build Debug failed (rc={rc_dbg}):\n{out_dbg}\n{err_dbg}")

    godot_cli = _resolve_godot_cli(fgvm_version, godot_bin)
    print(f"[package_release] Using Godot CLI: {godot_cli}")

    print("[package_release] Running headless Godot import pass...")
    rc_imp, out_imp, err_imp = _run_cmd(
        [str(godot_cli), "--headless", "--editor", "--quit"],
        cwd=runtime_dir,
        timeout=180,
    )
    imp_errs = _check_godot_errors(out_imp, err_imp)
    if rc_imp != 0 or imp_errs:
        raise RuntimeError(f"Headless Godot import failed (rc={rc_imp}): {imp_errs}\n{err_imp[-800:]}")

    print(f"[package_release] Building ExportRelease assemblies for BodyFPS v{semver}...")
    rc_b, out_b, err_b = _run_cmd(
        ["dotnet", "build", str(sln_path), "-c", "ExportRelease", "--nologo"],
        cwd=repo_root,
        timeout=240,
    )
    if rc_b != 0:
        raise RuntimeError(f"dotnet build ExportRelease failed (rc={rc_b}):\n{out_b}\n{err_b}")

    out_dir.mkdir(parents=True, exist_ok=True)
    artifacts: list[Path] = []

    with tempfile.TemporaryDirectory(prefix="bodyfps_release_") as tmp_str:
        tmp_root = Path(tmp_str)
        win_stage = tmp_root / "win-x64"
        linux_stage = tmp_root / "linux-x64"
        win_stage.mkdir(parents=True, exist_ok=True)
        linux_stage.mkdir(parents=True, exist_ok=True)

        # Windows Desktop export
        win_exe = win_stage / "BodyFPS.exe"
        print("[package_release] Exporting Windows Desktop preset...")
        rc_w, out_w, err_w = _run_cmd(
            [str(godot_cli), "--headless", "--export-release", "Windows Desktop", str(win_exe)],
            cwd=runtime_dir,
            timeout=240,
        )
        w_errs = _check_godot_errors(out_w, err_w)
        if rc_w != 0 or w_errs or not win_exe.is_file():
            raise RuntimeError(
                f"Windows Desktop export failed (rc={rc_w}): {w_errs}\n{out_w[-600:]}\n{err_w[-600:]}"
            )
        _clean_export_dir(win_stage, repo_root)

        # Linux x64 export
        linux_bin = linux_stage / "BodyFPS.x86_64"
        print("[package_release] Exporting Linux preset...")
        rc_l, out_l, err_l = _run_cmd(
            [str(godot_cli), "--headless", "--export-release", "Linux", str(linux_bin)],
            cwd=runtime_dir,
            timeout=240,
        )
        l_errs = _check_godot_errors(out_l, err_l)
        if rc_l != 0 or l_errs or not linux_bin.is_file():
            raise RuntimeError(
                f"Linux export failed (rc={rc_l}): {l_errs}\n{out_l[-600:]}\n{err_l[-600:]}"
            )
        _clean_export_dir(linux_stage, repo_root)

        if not skip_smoke_test:
            sys_name = platform.system().lower()
            if sys_name == "windows":
                print("[package_release] Smoke-testing BodyFPS.exe (--headless --quit-after 5)...")
                _smoke_test_binary(win_exe, win_stage)
            elif sys_name == "linux":
                print("[package_release] Smoke-testing BodyFPS.x86_64 (--headless --quit-after 5)...")
                _smoke_test_binary(linux_bin, linux_stage)

        win_zip = out_dir / f"BodyFPS_v{semver}_win-x64.zip"
        linux_tar = out_dir / f"BodyFPS_v{semver}_linux-x64.tar.gz"
        print(f"[package_release] Packaging {win_zip.name}...")
        _package_zip(win_stage, win_zip)
        print(f"[package_release] Packaging {linux_tar.name}...")
        _package_tar_gz(linux_stage, linux_tar)
        artifacts.extend([win_zip, linux_tar])

    sums_path = out_dir / "SHA256SUMS.txt"
    sum_lines = [f"{_sha256(art)}  {art.name}" for art in sorted(artifacts, key=lambda p: p.name)]
    sums_path.write_text("\n".join(sum_lines) + "\n", encoding="utf-8")
    artifacts.append(sums_path)

    print(f"[package_release] Complete. Wrote {len(artifacts)} artifacts into {out_dir}")
    return artifacts


def main() -> int:
    """CLI entrypoint for portable release packaging."""
    parser = argparse.ArgumentParser(description="Build and package portable BodyFPS desktop releases.")
    parser.add_argument(
        "--repo-root",
        type=Path,
        default=Path(__file__).resolve().parents[2],
        help="Repository root directory.",
    )
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=Path("bin/release"),
        help="Output directory for release archives and SHA256SUMS.txt.",
    )
    parser.add_argument(
        "--godot-bin",
        type=Path,
        default=None,
        help="Optional explicit Godot executable path (defaults to fgvm which / GODOT_BIN).",
    )
    parser.add_argument(
        "--skip-smoke-test",
        action="store_true",
        help="Skip 5-frame headless binary smoke test.",
    )
    args = parser.parse_args()

    out_dir = args.out_dir if args.out_dir.is_absolute() else (args.repo_root / args.out_dir)
    package_release(
        repo_root=args.repo_root,
        out_dir=out_dir,
        godot_bin=args.godot_bin,
        skip_smoke_test=args.skip_smoke_test,
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
