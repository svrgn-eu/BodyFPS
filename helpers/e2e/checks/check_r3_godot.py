"""Opaque-box R3 Godot 4.7 + C# build, test, import, runtime probe, and texture audit checks."""

from __future__ import annotations

import json
import re
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path
from typing import Any

from .. import config
from ..models import ProbeContext


_CS_COMMENT_OR_STRING_RE = re.compile(
    r'"""[\s\S]*?"""'       # C# raw string literal
    r'|@"(?:""|[^"])*"'     # verbatim string literal
    r'|"(?:\\.|[^"\\\n])*"' # normal string literal
    r"|'(?:\\.|[^'\\\n])*'" # char literal
    r'|//[^\n]*'            # single-line comment (including /// XML docs)
    r'|/\*[\s\S]*?\*/',     # multi-line block comment
)


_FORBIDDEN_TEXTURE_REFS: tuple[str, ...] = (
    "ImageTexture",
    "NoiseTexture2D",
    "NoiseTexture3D",
    "GradientTexture1D",
    "GradientTexture2D",
    "CurveTexture",
    "CompressedTexture2D",
    "AtlasTexture",
    "ViewportTexture",
    "CanvasTexture",
    "PanoramaSkyMaterial",
    "ShaderMaterial",
    "albedo_texture",
    "normal_texture",
    "roughness_texture",
    "emission_texture",
    "metallic_texture",
    "ao_texture",
    "heightmap_texture",
    "detail_mask",
    "detail_albedo",
    "detail_normal",
    "backlight_texture",
    "refraction_texture",
    "subsurf_scatter_texture",
    "rim_texture",
    "clearcoat_texture",
    "orm_texture",
)

_FORBIDDEN_RUNTIME_PKG_TOKENS: tuple[str, ...] = (
    "mstest",
    "microsoft.visualstudio.testtools",
    "moq",
    "xunit",
    "nunit",
    "coverlet",
    "junitxml",
)


def _strip_csharp_comments(source: str) -> str:
    """Remove // and /* */ C# comments while preserving string/char literals."""
    def _repl(match: re.Match[str]) -> str:
        tok = match.group(0)
        if tok.startswith("//"):
            return ""
        if tok.startswith("/*"):
            return " "
        return tok

    return _CS_COMMENT_OR_STRING_RE.sub(_repl, source)


def _run_subprocess(cmd: list[str], cwd: Path, timeout: int) -> tuple[int, str, str]:
    try:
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
    except FileNotFoundError as exc:
        return 127, "", str(exc)
    except subprocess.TimeoutExpired as exc:
        return 124, exc.stdout or "", f"Command timed out after {timeout}s"


def _scan_godot_errors(stdout: str, stderr: str) -> list[str]:
    combined = (stdout or "") + "\n" + (stderr or "")
    hits: list[str] = []
    for line in combined.splitlines():
        if any(marker in line for marker in config.GODOT_ERROR_MARKERS):
            hits.append(line.strip())
    return hits


def audit_runtime_structure(ctx: ProbeContext) -> dict[str, Any]:
    """Static audit of src/ layout, .fgvm-version, .csproj, project.godot, levels, and texture absence."""

    def _compute() -> dict[str, Any]:
        fgvm_exists = config.FGVM_VERSION_PATH.is_file()
        fgvm_val = config.FGVM_VERSION_PATH.read_text(encoding="utf-8", errors="replace").strip() if fgvm_exists else ""
        sln_exists = config.SLN_PATH.is_file()
        csproj_exists = config.RUNTIME_CSPROJ_PATH.is_file()
        csproj_text = config.RUNTIME_CSPROJ_PATH.read_text(encoding="utf-8", errors="replace") if csproj_exists else ""
        proj_godot_exists = config.PROJECT_GODOT_PATH.is_file()
        proj_godot_text = config.PROJECT_GODOT_PATH.read_text(encoding="utf-8", errors="replace") if proj_godot_exists else ""

        showcase_exists = config.SHOWCASE_SCENE_PATH.is_file()
        player_exists = config.PLAYER_SCENE_PATH.is_file()

        # Check main_scene & input actions in project.godot
        main_scene_match = re.search(r'run/main_scene\s*=\s*"([^"]+)"', proj_godot_text)
        main_scene_val = main_scene_match.group(1) if main_scene_match else ""
        missing_godot_inputs = [
            act for act in config.REQUIRED_INPUT_ACTIONS if f"{act}=" not in proj_godot_text
        ]

        # Parse Runtime.csproj via XML ElementTree for SDK, TFM, ExportRelease, and test PackageReferences
        has_godot_sdk = False
        has_net10 = False
        has_export_release_cfg = False
        csproj_pkg_leaks: list[str] = []
        if csproj_exists and csproj_text.strip():
            try:
                cs_root = ET.fromstring(csproj_text)
                has_godot_sdk = cs_root.attrib.get("Sdk", "").strip() == config.EXPECTED_GODOT_SDK
                tfms = [el.text.strip() for el in cs_root.findall(".//TargetFramework") if el.text]
                has_net10 = config.EXPECTED_DOTNET_TFM in tfms
                cfgs: list[str] = []
                for el in cs_root.findall(".//Configurations"):
                    if el.text:
                        cfgs.extend(c.strip() for c in el.text.split(";") if c.strip())
                has_export_release_cfg = "ExportRelease" in cfgs
                for pkg_el in cs_root.findall(".//PackageReference"):
                    inc = pkg_el.attrib.get("Include", "").strip()
                    inc_low = inc.lower()
                    if any(tok in inc_low for tok in _FORBIDDEN_RUNTIME_PKG_TOKENS):
                        csproj_pkg_leaks.append(f"Runtime.csproj:PackageReference:{inc}")
            except ET.ParseError as exc:
                csproj_pkg_leaks.append(f"Runtime.csproj:ET.ParseError:{exc}")

        # Texture file scan across ALL of src/Runtime/ (skipping .godot, bin, obj, and ADR-0002 2D HUD crosshair icon)
        allowed_ui_textures = {
            Path("src/Runtime/assets/ui/IcnCrosshair.png"),
        }
        texture_files: list[str] = []
        if config.RUNTIME_DIR.is_dir():
            for p in config.RUNTIME_DIR.rglob("*"):
                if any(part in (".godot", "bin", "obj") for part in p.parts):
                    continue
                if p.is_file() and p.suffix.lower() in config.TEXTURE_FILE_EXTENSIONS:
                    rel_tex = p.relative_to(config.REPO_ROOT)
                    if rel_tex in allowed_ui_textures:
                        continue
                    texture_files.append(str(rel_tex))

        # Texture property/resource references in .tscn / .tres / .cs / .gdshader
        allowed_ui_crosshair_scene = Path("src/Runtime/UI/Crosshair/UiCrosshair.tscn")
        texture_refs: list[str] = []
        if config.RUNTIME_DIR.is_dir():
            for ext in ("*.tscn", "*.tres", "*.cs", "*.gdshader"):
                for p in config.RUNTIME_DIR.rglob(ext):
                    if any(part in (".godot", "bin", "obj") for part in p.parts):
                        continue
                    rel_file = p.relative_to(config.REPO_ROOT)
                    txt = p.read_text(encoding="utf-8", errors="replace")
                    if p.suffix.lower() in (".cs", ".gdshader"):
                        txt = _strip_csharp_comments(txt)
                    for bad in _FORBIDDEN_TEXTURE_REFS:
                        if rel_file == allowed_ui_crosshair_scene and bad == "CompressedTexture2D":
                            continue
                        if bad in txt:
                            texture_refs.append(f"{rel_file}:{bad}")
                    if p.suffix.lower() == ".gdshader":
                        for sampler_tok in ("sampler2D", "sampler3D", "samplerCube"):
                            if sampler_tok in txt:
                                texture_refs.append(f"{p.relative_to(config.REPO_ROOT)}:{sampler_tok}")

        # Level count / multi-level negative check
        level_dirs: list[str] = []
        level_scenes: list[str] = []
        if config.LEVELS_DIR.is_dir():
            level_dirs = sorted(d.name for d in config.LEVELS_DIR.iterdir() if d.is_dir())
            level_scenes = sorted(str(p.relative_to(config.LEVELS_DIR)) for p in config.LEVELS_DIR.rglob("*.tscn"))

        # Clean runtime separation: no MSTest / Moq / helpers/e2e in src/Runtime/**/*.cs or Runtime.csproj
        runtime_cs_leaks: list[str] = list(csproj_pkg_leaks)
        if config.RUNTIME_DIR.is_dir():
            for cs in config.RUNTIME_DIR.rglob("*.cs"):
                if any(part in ("bin", "obj", ".godot") for part in cs.parts):
                    continue
                txt = cs.read_text(encoding="utf-8", errors="replace")
                for forbidden in ("Microsoft.VisualStudio.TestTools", "Moq", "helpers/e2e", "helpers\\e2e"):
                    if forbidden in txt:
                        runtime_cs_leaks.append(f"{cs.relative_to(config.REPO_ROOT)}:{forbidden}")

        return {
            "fgvm_exists": fgvm_exists,
            "fgvm_val": fgvm_val,
            "sln_exists": sln_exists,
            "csproj_exists": csproj_exists,
            "proj_godot_exists": proj_godot_exists,
            "showcase_exists": showcase_exists,
            "player_exists": player_exists,
            "main_scene_val": main_scene_val,
            "missing_godot_inputs": missing_godot_inputs,
            "has_godot_sdk": has_godot_sdk,
            "has_net10": has_net10,
            "has_export_release_cfg": has_export_release_cfg,
            "texture_files": texture_files,
            "texture_refs": texture_refs,
            "level_dirs": level_dirs,
            "level_scenes": level_scenes,
            "runtime_cs_leaks": runtime_cs_leaks,
        }

    return ctx.get_or_compute("runtime_audit", _compute)


def run_dotnet_build(ctx: ProbeContext, configuration: str = "Debug") -> dict[str, Any]:
    """Run dotnet build src/Runtime.sln -c <configuration>."""
    key = f"dotnet_build_{configuration}"

    def _compute() -> dict[str, Any]:
        if not config.SLN_PATH.is_file():
            return {"available": False, "ok": False, "error": f"Missing {config.SLN_PATH}"}
        rc, out, err = _run_subprocess(
            ["dotnet", "build", str(config.SLN_PATH), "-c", configuration, "--nologo"],
            cwd=config.REPO_ROOT,
            timeout=config.TIMEOUT_DOTNET_BUILD_SEC,
        )
        combined = (out or "") + "\n" + (err or "")
        warn_summary_m = re.search(
            r"^\s*(\d+)\s+(?:Warning\(s\)|Warnung\(en\))",
            combined,
            re.MULTILINE,
        )
        diag_warnings = re.findall(r":\s*warning\s+[A-Za-z]+\d*\s*:", combined)
        if warn_summary_m:
            warning_count = max(int(warn_summary_m.group(1)), len(diag_warnings))
        else:
            warning_count = len(diag_warnings)

        return {
            "available": True,
            "ok": rc == 0 and warning_count == 0,
            "rc": rc,
            "warning_count": warning_count,
            "configuration": configuration,
            "stdout_tail": out[-1000:],
            "stderr_tail": err[-1000:],
        }

    return ctx.get_or_compute(key, _compute)


def run_dotnet_test(ctx: ProbeContext) -> dict[str, Any]:
    """Run dotnet test src/Runtime.sln -c Debug using locale-independent TRX logger."""

    def _compute() -> dict[str, Any]:
        if not config.SLN_PATH.is_file():
            return {"available": False, "ok": False, "error": f"Missing {config.SLN_PATH}"}
        ctx.telemetry_dir.mkdir(parents=True, exist_ok=True)
        trx_path = ctx.telemetry_dir / "dotnet_test.trx"
        if trx_path.is_file():
            trx_path.unlink()
        rc, out, err = _run_subprocess(
            [
                "dotnet",
                "test",
                str(config.SLN_PATH),
                "-c",
                "Debug",
                "--nologo",
                "--results-directory",
                str(ctx.telemetry_dir),
                "--logger",
                "trx;LogFileName=dotnet_test.trx",
            ],
            cwd=config.REPO_ROOT,
            timeout=config.TIMEOUT_DOTNET_TEST_SEC,
        )
        passed = 0
        failed = 0
        not_executed = 0
        total = 0
        if trx_path.is_file():
            try:
                tree = ET.parse(trx_path)
                root_el = tree.getroot()
                for elem in root_el.iter():
                    if elem.tag.endswith("Counters"):
                        total = int(elem.attrib.get("total", "0"))
                        passed = int(elem.attrib.get("passed", "0"))
                        failed = int(elem.attrib.get("failed", "0"))
                        not_executed = int(elem.attrib.get("notExecuted", "0"))
                        break
            except ET.ParseError:
                pass

        if total == 0:
            combined = out + "\n" + err
            passed_m = re.search(r"(?:Passed|Bestanden|erfolgreich):\s*(\d+)", combined)
            failed_m = re.search(r"(?:Failed|Fehler):\s*(\d+)", combined)
            skipped_m = re.search(r"(?:Skipped|[Üü]bersprungen):\s*(\d+)", combined)
            total_m = re.search(r"(?:Total|Gesamtzahl Tests|gesamt):\s*(\d+)", combined)
            passed = int(passed_m.group(1)) if passed_m else 0
            failed = int(failed_m.group(1)) if failed_m else 0
            not_executed = int(skipped_m.group(1)) if skipped_m else 0
            total = int(total_m.group(1)) if total_m else 0

        return {
            "available": True,
            "ok": rc == 0 and passed >= 1 and failed == 0 and not_executed == 0 and (total == 0 or passed == total),
            "rc": rc,
            "passed": passed,
            "failed": failed,
            "not_executed": not_executed,
            "total": total,
            "stdout_tail": out[-1000:],
            "stderr_tail": err[-1000:],
        }

    return ctx.get_or_compute("dotnet_test", _compute)


def run_godot_import(ctx: ProbeContext) -> dict[str, Any]:
    """Run fgvm godot --headless --import on src/Runtime and scan logs for errors."""

    def _compute() -> dict[str, Any]:
        if not config.PROJECT_GODOT_PATH.is_file():
            return {"available": False, "ok": False, "error": f"Missing {config.PROJECT_GODOT_PATH}"}
        build_res = run_dotnet_build(ctx, "Debug")
        if not build_res.get("ok"):
            return {
                "available": True,
                "ok": False,
                "error": f"Prerequisite dotnet build failed: {build_res.get('stderr_tail') or build_res.get('error')}",
            }

        args_str = f'--path "{config.RUNTIME_DIR}" --headless --import'
        rc, out, err = _run_subprocess(
            ["fgvm", "godot", "--query", config.EXPECTED_GODOT_VERSION, "-a", "--args", args_str],
            cwd=config.REPO_ROOT,
            timeout=config.TIMEOUT_GODOT_IMPORT_SEC,
        )
        errors = _scan_godot_errors(out, err)
        return {
            "available": True,
            "ok": rc == 0 and len(errors) == 0,
            "rc": rc,
            "godot_errors": errors,
            "stdout_tail": out[-1200:],
            "stderr_tail": err[-1200:],
        }

    return ctx.get_or_compute("godot_import", _compute)


def run_godot_probe(ctx: ProbeContext) -> dict[str, Any]:
    """Run e2e_probe.gd against src/Runtime after build + import and cache JSON telemetry."""

    def _compute() -> dict[str, Any]:
        if not config.PROJECT_GODOT_PATH.is_file():
            return {"available": False, "ok": False, "error": f"Missing {config.PROJECT_GODOT_PATH}"}

        imp_res = run_godot_import(ctx)
        if not imp_res.get("ok"):
            return {
                "available": True,
                "ok": False,
                "error": f"Prerequisite Godot headless import failed: {imp_res.get('godot_errors') or imp_res.get('error')}",
            }

        ctx.telemetry_dir.mkdir(parents=True, exist_ok=True)
        report_path = ctx.out_dir / "godot_probe_report.json"
        if report_path.is_file():
            report_path.unlink()
        mode_flag = "--headless" if ctx.skip_renders else "--windowed --resolution 1280x720"
        mode_arg = "full"
        args_str = (
            f'--path "{config.RUNTIME_DIR}" {mode_flag} --fixed-fps 60 '
            f'--script "{config.GODOT_PROBE_SCRIPT}" -- "{ctx.out_dir}" --mode {mode_arg}'
        )
        rc, out, err = _run_subprocess(
            ["fgvm", "godot", "--query", config.EXPECTED_GODOT_VERSION, "-a", "--args", args_str],
            cwd=config.REPO_ROOT,
            timeout=config.TIMEOUT_GODOT_PROBE_SEC,
        )
        errors = _scan_godot_errors(out, err)
        probe_data: dict[str, Any] = {}
        if report_path.is_file():
            probe_data = json.loads(report_path.read_text(encoding="utf-8"))

        return {
            "available": True,
            "ok": rc == 0 and len(errors) == 0 and bool(probe_data) and "fatal_error" not in probe_data,
            "rc": rc,
            "godot_errors": errors,
            "probe": probe_data,
            "stdout_tail": out[-1200:],
            "stderr_tail": err[-1200:],
        }

    return ctx.get_or_compute("godot_probe", _compute)
