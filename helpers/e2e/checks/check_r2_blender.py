"""Opaque-box R2 Blender 5.3.0 & glTF2 (.glb) inspection runners."""

from __future__ import annotations

import json
import struct
import subprocess
from pathlib import Path
from typing import Any

from .. import config
from ..models import ProbeContext


def _run_blender_script(script: Path, blend_file: Path, extra_args: list[str], timeout: int = config.TIMEOUT_BLENDER_SEC) -> tuple[int, str, str]:
    cmd = [
        str(config.BLENDER_EXE),
        "--background",
        str(blend_file),
        "--python",
        str(script),
        "--",
        *extra_args,
    ]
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
        return 124, exc.stdout or "", f"Blender timed out after {timeout}s"


def get_blender_inspect(ctx: ProbeContext) -> dict[str, Any]:
    """Run and cache blender_inspect.py on the master .blend file."""

    def _compute() -> dict[str, Any]:
        blend = ctx.resolve_blend_path()
        if blend is None or not blend.is_file():
            return {"available": False, "error": f"Missing master .blend under {config.RES_MODELS_DIR}"}
        if not config.BLENDER_EXE.is_file():
            return {"available": False, "error": f"Missing Blender executable: {config.BLENDER_EXE}"}

        out_json = ctx.telemetry_dir / "blender_inspect.json"
        rc, out, err = _run_blender_script(config.BLENDER_INSPECT_SCRIPT, blend, [str(out_json)])
        if rc != 0 or not out_json.is_file():
            return {
                "available": True,
                "ok": False,
                "rc": rc,
                "blend_path": str(blend),
                "error": f"blender_inspect failed rc={rc}: {(err or out)[-400:]}",
            }
        data = json.loads(out_json.read_text(encoding="utf-8"))
        data["available"] = True
        data["ok"] = True
        data["rc"] = rc
        data["blend_path"] = str(blend)
        return data

    return ctx.get_or_compute("blender_inspect", _compute)


def get_male_blender_inspect(ctx: ProbeContext) -> dict[str, Any]:
    """Run and cache blender_inspect.py on the male master .blend file."""

    def _compute() -> dict[str, Any]:
        blend = config.MALE_BLEND_PATH
        if not blend.is_file():
            return {"available": False, "error": f"Missing male master .blend: {blend}"}
        if not config.BLENDER_EXE.is_file():
            return {"available": False, "error": f"Missing Blender executable: {config.BLENDER_EXE}"}

        out_json = ctx.telemetry_dir / "blender_inspect_male.json"
        rc, out, err = _run_blender_script(config.BLENDER_INSPECT_SCRIPT, blend, [str(out_json)])
        if rc != 0 or not out_json.is_file():
            return {
                "available": True,
                "ok": False,
                "rc": rc,
                "blend_path": str(blend),
                "error": f"blender_inspect (male) failed rc={rc}: {(err or out)[-400:]}",
            }
        data = json.loads(out_json.read_text(encoding="utf-8"))
        data["available"] = True
        data["ok"] = True
        data["rc"] = rc
        data["blend_path"] = str(blend)
        return data

    return ctx.get_or_compute("blender_inspect_male", _compute)


def get_blender_deform(ctx: ProbeContext, extreme: bool = False) -> dict[str, Any]:
    """Run and cache blender_deformation_test.py (standard or extreme mode)."""
    key = "blender_deform_extreme" if extreme else "blender_deform_standard"

    def _compute() -> dict[str, Any]:
        blend = ctx.resolve_blend_path()
        if blend is None or not blend.is_file():
            return {"available": False, "error": f"Missing master .blend under {config.RES_MODELS_DIR}"}
        if not config.BLENDER_EXE.is_file():
            return {"available": False, "error": f"Missing Blender executable: {config.BLENDER_EXE}"}

        suffix = "extreme" if extreme else "standard"
        out_json = ctx.telemetry_dir / f"blender_deform_{suffix}.json"
        args = [str(out_json)]
        if extreme:
            args.append("--extreme")
        rc, out, err = _run_blender_script(config.BLENDER_DEFORM_SCRIPT, blend, args)
        if rc != 0 or not out_json.is_file():
            return {
                "available": True,
                "ok": False,
                "rc": rc,
                "error": f"blender_deformation_test failed rc={rc}: {(err or out)[-400:]}",
            }
        data = json.loads(out_json.read_text(encoding="utf-8"))
        data["available"] = True
        data["rc"] = rc
        return data

    return ctx.get_or_compute(key, _compute)


def get_blender_renders(ctx: ProbeContext) -> dict[str, Any]:
    """Run and cache blender_render.py to produce all 7 multi-angle PNGs."""

    def _compute() -> dict[str, Any]:
        blend = ctx.resolve_blend_path()
        if blend is None or not blend.is_file():
            return {"available": False, "error": f"Missing master .blend under {config.RES_MODELS_DIR}"}
        if ctx.skip_renders:
            return {"available": True, "ok": False, "skipped": True, "error": "Renders skipped via --skip-renders"}
        if not config.BLENDER_EXE.is_file():
            return {"available": False, "error": f"Missing Blender executable: {config.BLENDER_EXE}"}

        rc, out, err = _run_blender_script(
            config.BLENDER_RENDER_SCRIPT,
            blend,
            [str(ctx.blender_render_dir), "--resolution", "768"],
        )
        manifest_path = ctx.blender_render_dir / "render_manifest.json"
        if rc != 0 or not manifest_path.is_file():
            return {
                "available": True,
                "ok": False,
                "rc": rc,
                "error": f"blender_render failed rc={rc}: {(err or out)[-400:]}",
            }
        data = json.loads(manifest_path.read_text(encoding="utf-8"))
        data["available"] = True
        data["rc"] = rc
        return data

    return ctx.get_or_compute("blender_renders", _compute)


def _parse_glb_file(glb: Path) -> dict[str, Any]:
    if not glb.is_file():
        return {"exists": False, "path": str(glb), "error": f"Missing GLB file: {glb}"}

    raw = glb.read_bytes()
    size = len(raw)
    if size < 20 or raw[:4] != b"glTF":
        return {"exists": True, "valid_glb": False, "size": size, "path": str(glb), "error": "Invalid glTF magic header"}

    version, total_len = struct.unpack("<II", raw[4:12])
    if version != 2:
        return {"exists": True, "valid_glb": False, "size": size, "path": str(glb), "error": f"Unexpected glTF version: {version}"}

    chunk_len, chunk_type = struct.unpack("<II", raw[12:20])
    if chunk_type != 0x4E4F534A or 20 + chunk_len > size:
        return {"exists": True, "valid_glb": False, "size": size, "path": str(glb), "error": "Missing or truncated JSON chunk"}

    gltf = json.loads(raw[20 : 20 + chunk_len].decode("utf-8"))
    raw_anims = gltf.get("animations", [])
    all_anim_names = [a.get("name", "") for a in raw_anims]
    non_empty_anim_names = [
        a.get("name", "")
        for a in raw_anims
        if len(a.get("channels", [])) > 0 and len(a.get("samplers", [])) > 0
    ]
    skins = gltf.get("skins", [])
    nodes = gltf.get("nodes", [])
    joint_indices: list[int] = [
        int(j)
        for s in skins
        for j in s.get("joints", [])
        if 0 <= int(j) < len(nodes)
    ]
    joint_index_set = set(joint_indices)
    joint_names = [str(nodes[j].get("name", "")) for j in joint_indices]
    joint_parents: dict[str, str | None] = {name: None for name in joint_names}
    for parent_idx in joint_indices:
        parent_name = str(nodes[parent_idx].get("name", ""))
        for child_idx in nodes[parent_idx].get("children", []):
            if int(child_idx) in joint_index_set:
                child_name = str(nodes[int(child_idx)].get("name", ""))
                joint_parents[child_name] = parent_name

    joint_count = sum(len(s.get("joints", [])) for s in skins)
    images = gltf.get("images", [])
    textures = gltf.get("textures", [])
    meshes = gltf.get("meshes", [])
    mesh_names = [str(m.get("name", "")) for m in meshes]
    materials = gltf.get("materials", [])

    return {
        "exists": True,
        "valid_glb": True,
        "path": str(glb),
        "size": size,
        "total_len": total_len,
        "animations": non_empty_anim_names,
        "non_empty_animations": non_empty_anim_names,
        "all_animations": all_anim_names,
        "skin_count": len(skins),
        "joint_count": joint_count,
        "joint_names": joint_names,
        "joint_parents": joint_parents,
        "mesh_count": len(meshes),
        "mesh_names": mesh_names,
        "material_count": len(materials),
        "image_count": len(images),
        "texture_count": len(textures),
    }


def inspect_glb_binary(ctx: ProbeContext) -> dict[str, Any]:
    """Parse glTF2 binary (.glb) header & JSON chunk directly in Python."""
    return ctx.get_or_compute("glb_binary", lambda: _parse_glb_file(config.GLB_PATH))


def inspect_male_glb_binary(ctx: ProbeContext) -> dict[str, Any]:
    """Parse male glTF2 binary (MdlMaleBase.glb) header & JSON chunk directly in Python."""
    return ctx.get_or_compute("male_glb_binary", lambda: _parse_glb_file(config.MALE_GLB_PATH))
