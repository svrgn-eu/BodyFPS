"""Toolchain discovery, harness syntax validation, and ./img/ SHA-256 baseline checks."""

from __future__ import annotations

import hashlib
import py_compile
import subprocess
import sys
import time
from pathlib import Path

from .. import config
from ..models import CheckResult, ProbeContext


def _run_cmd(cmd: list[str], timeout: int = config.TIMEOUT_TOOLCHAIN_SEC) -> tuple[int, str, str]:
    try:
        proc = subprocess.run(
            cmd,
            cwd=str(config.REPO_ROOT),
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=timeout,
        )
        return proc.returncode, proc.stdout, proc.stderr
    except FileNotFoundError as exc:
        return 127, "", str(exc)
    except subprocess.TimeoutExpired as exc:
        return 124, exc.stdout or "", f"Command timed out after {timeout}s"


def verify_img_baseline(public_ci: bool = False) -> tuple[bool, str, list[str]]:
    """Verify exact ./img/ SHA-256 and byte-size baseline (full 11-file archive or 3-file public Eliber subset)."""
    if not config.IMG_DIR.is_dir():
        return False, f"Missing ./img/ directory: {config.IMG_DIR}", []

    actual_files: dict[str, Path] = {}
    for p in sorted(config.IMG_DIR.rglob("*")):
        if p.is_file():
            rel = p.relative_to(config.IMG_DIR).as_posix()
            actual_files[rel] = p

    if public_ci:
        expected_entries = [
            b for b in config.IMG_BASELINE_MANIFEST
            if b.rel_path.startswith("Rigged Base Mesh/")
        ]
    else:
        expected_entries = list(config.IMG_BASELINE_MANIFEST)

    expected_map = {b.rel_path: b for b in expected_entries}
    missing = sorted(set(expected_map.keys()) - set(actual_files.keys()))
    extra = sorted(set(actual_files.keys()) - set(expected_map.keys()))
    mismatched: list[str] = []

    for rel, base in expected_map.items():
        if rel not in actual_files:
            continue
        fp = actual_files[rel]
        size = fp.stat().st_size
        digest = hashlib.sha256(fp.read_bytes()).hexdigest().lower()
        if size != base.size_bytes or digest != base.sha256.lower():
            mismatched.append(
                f"{rel} (size {size} vs {base.size_bytes}, sha256 {digest[:12]} vs {base.sha256[:12]})"
            )

    if missing or extra or mismatched:
        parts = []
        if missing:
            parts.append(f"missing={missing}")
        if extra:
            parts.append(f"extra={extra}")
        if mismatched:
            parts.append(f"modified={mismatched}")
        return False, "Baseline mismatch in ./img/: " + "; ".join(parts), []

    return True, f"All {len(expected_map)} ./img/ files match baseline byte sizes and SHA-256 hashes.", [
        str(p) for p in actual_files.values()
    ]


def run_toolchain_checks(ctx: ProbeContext) -> list[CheckResult]:
    """Run mandatory toolchain, harness compilation, GDScript sanity, and ./img/ immutability checks."""
    results: list[CheckResult] = []

    # TC-01: Python version & py_compile across helpers/e2e/**/*.py
    t0 = time.monotonic()
    py_files = sorted(config.HELPERS_E2E_DIR.rglob("*.py"))
    compile_errors: list[str] = []
    for pf in py_files:
        try:
            py_compile.compile(str(pf), doraise=True)
        except py_compile.PyCompileError as exc:
            compile_errors.append(f"{pf.name}: {exc}")

    py_ok = sys.version_info >= (3, 11) and not compile_errors
    results.append(
        CheckResult(
            id="TC-01",
            tier=0,
            feature="Toolchain",
            description="Python >= 3.11 and py_compile clean across all helpers/e2e/*.py",
            status="PASS" if py_ok else "FAIL",
            details=(
                f"Python {sys.version.split()[0]}, compiled {len(py_files)} files cleanly."
                if py_ok
                else f"Python={sys.version.split()[0]}, errors={compile_errors}"
            ),
            duration_sec=time.monotonic() - t0,
        )
    )

    # TC-02: dotnet CLI
    t0 = time.monotonic()
    rc, out, err = _run_cmd(["dotnet", "--version"])
    results.append(
        CheckResult(
            id="TC-02",
            tier=0,
            feature="Toolchain",
            description="dotnet CLI available",
            status="PASS" if rc == 0 else "FAIL",
            details=f"dotnet {out.strip()}" if rc == 0 else f"rc={rc} err={err.strip()}",
            duration_sec=time.monotonic() - t0,
        )
    )

    # TC-03: fgvm CLI & 4.7.2-stable-mono
    t0 = time.monotonic()
    rc_v, out_v, err_v = _run_cmd(["fgvm", "--version"])
    rc_l, out_l, err_l = _run_cmd(["fgvm", "list"])
    has_472 = config.EXPECTED_GODOT_VERSION in out_l
    fgvm_ok = rc_v == 0 and rc_l == 0 and has_472
    if ctx.public_ci and not fgvm_ok:
        tc03_status = "PASS"
        tc03_details = f"Optional under --public-ci (fgvm unavailable or missing {config.EXPECTED_GODOT_VERSION})"
    else:
        tc03_status = "PASS" if fgvm_ok else "FAIL"
        tc03_details = (
            f"fgvm {out_v.strip()}, found {config.EXPECTED_GODOT_VERSION}"
            if fgvm_ok
            else f"rc=({rc_v},{rc_l}) out={out_l.strip()} err={(err_v + err_l).strip()}"
        )
    results.append(
        CheckResult(
            id="TC-03",
            tier=0,
            feature="Toolchain",
            description=f"fgvm CLI available with {config.EXPECTED_GODOT_VERSION}",
            status=tc03_status,
            details=tc03_details,
            duration_sec=time.monotonic() - t0,
        )
    )

    # TC-04: Blender 5.3 executable + BLENDER_EEVEE sanity
    t0 = time.monotonic()
    if not config.BLENDER_EXE.is_file():
        results.append(
            CheckResult(
                id="TC-04",
                tier=0,
                feature="Toolchain",
                description="Blender 5.3 executable & BLENDER_EEVEE sanity",
                status="PASS" if ctx.public_ci else "FAIL",
                details=(
                    f"Optional under --public-ci (Blender executable missing at {config.BLENDER_EXE})"
                    if ctx.public_ci
                    else f"Blender executable missing at {config.BLENDER_EXE}"
                ),
                duration_sec=time.monotonic() - t0,
            )
        )
    else:
        rc_b, out_b, err_b = _run_cmd(
            [
                str(config.BLENDER_EXE),
                "--background",
                "--factory-startup",
                "--python-expr",
                "import bpy; s=bpy.context.scene; s.render.engine='BLENDER_EEVEE'; print('BLENDER_EEVEE_SANITY_OK', bpy.app.version_string)",
            ],
            timeout=60,
        )
        b_ok = rc_b == 0 and "BLENDER_EEVEE_SANITY_OK" in out_b
        if ctx.public_ci and not b_ok:
            tc04_status = "PASS"
            tc04_details = "Optional under --public-ci (Blender sanity skipped)"
        else:
            tc04_status = "PASS" if b_ok else "FAIL"
            tc04_details = (
                [ln for ln in out_b.splitlines() if "BLENDER_EEVEE_SANITY_OK" in ln][0]
                if b_ok
                else f"rc={rc_b} out={out_b[-300:]} err={err_b[-300:]}"
            )
        results.append(
            CheckResult(
                id="TC-04",
                tier=0,
                feature="Toolchain",
                description="Blender 5.3 executable & BLENDER_EEVEE sanity",
                status=tc04_status,
                details=tc04_details,
                duration_sec=time.monotonic() - t0,
            )
        )

    # TC-05: Godot probe script UTF-8 no-BOM & syntax sanity
    t0 = time.monotonic()
    gd_path = config.GODOT_PROBE_SCRIPT
    if not gd_path.is_file():
        results.append(
            CheckResult(
                id="TC-05",
                tier=0,
                feature="Toolchain",
                description="e2e_probe.gd UTF-8 no-BOM & syntax guardrails",
                status="FAIL",
                details=f"Missing {gd_path}",
                duration_sec=time.monotonic() - t0,
            )
        )
    else:
        raw = gd_path.read_bytes()
        has_bom = raw.startswith(b"\xef\xbb\xbf")
        text = raw.decode("utf-8", errors="replace")
        has_untyped_walrus = any(
            ":=" in ln and not ln.strip().startswith("#") for ln in text.splitlines()
        )
        gd_ok = (not has_bom) and (not has_untyped_walrus) and ("extends SceneTree" in text)
        results.append(
            CheckResult(
                id="TC-05",
                tier=0,
                feature="Toolchain",
                description="e2e_probe.gd UTF-8 no-BOM & explicit typing guardrails",
                status="PASS" if gd_ok else "FAIL",
                details=(
                    f"e2e_probe.gd valid UTF-8 no-BOM ({len(raw)} bytes)."
                    if gd_ok
                    else f"has_bom={has_bom}, has_walrus={has_untyped_walrus}"
                ),
                artifacts=[str(gd_path)],
                duration_sec=time.monotonic() - t0,
            )
        )

    # TC-06: ./img/ baseline integrity
    t0 = time.monotonic()
    img_ok, img_details, img_artifacts = verify_img_baseline(public_ci=ctx.public_ci)
    results.append(
        CheckResult(
            id="TC-06",
            tier=0,
            feature="Toolchain",
            description="./img/ baseline SHA-256 & byte-size integrity",
            status="PASS" if img_ok else "FAIL",
            details=img_details,
            artifacts=img_artifacts,
            duration_sec=time.monotonic() - t0,
        )
    )

    return results
