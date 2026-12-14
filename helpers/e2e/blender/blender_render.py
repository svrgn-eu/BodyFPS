"""Blender 5.3.0 --background 7-angle BLENDER_EEVEE renderer for BodyFPS.

Usage:
    blender.exe --background <file.blend> --python blender_render.py -- <out_dir> [--resolution 768] [--allow-fallback-bones]
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import bpy
import mathutils


POSES_DEG: dict[str, tuple[float, float, float]] = {
    "Spine": (12.0, 0.0, 0.0),
    "Chest": (8.0, 0.0, 10.0),
    "UpperArm.L": (28.0, 0.0, 22.0),
    "LowerArm.L": (-40.0, 0.0, 0.0),
    "UpperArm.R": (-18.0, 0.0, -25.0),
    "LowerArm.R": (-35.0, 0.0, 0.0),
    "UpperLeg.L": (-25.0, 0.0, 0.0),
    "LowerLeg.L": (35.0, 0.0, 0.0),
    "UpperLeg.R": (20.0, 0.0, 0.0),
    "LowerLeg.R": (28.0, 0.0, 0.0),
}


def _parse_args() -> tuple[Path, int, bool]:
    if "--" not in sys.argv:
        raise ValueError("Expected '-- <out_dir>' arguments after '--'")
    idx = sys.argv.index("--")
    user_args = sys.argv[idx + 1 :]
    if not user_args:
        raise ValueError("Missing output directory path after '--'")
    out_dir = Path(user_args[0])
    resolution = 768
    if "--resolution" in user_args:
        r_idx = user_args.index("--resolution")
        if r_idx + 1 < len(user_args):
            resolution = max(512, int(user_args[r_idx + 1]))
    allow_fallback = "--allow-fallback-bones" in user_args
    return out_dir, resolution, allow_fallback


def _select_primary_armature() -> bpy.types.Object | None:
    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not armatures:
        return None
    for arm in armatures:
        if arm.name == "Armature":
            return arm
    return armatures[0]


def _setup_lighting_and_world(center: mathutils.Vector, height: float) -> None:
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    if scene.world is None:
        world = bpy.data.worlds.new("E2E_World")
        scene.world = world
    else:
        world = scene.world

    node_tree = getattr(world, "node_tree", None)
    if node_tree is not None:
        bg_node = None
        for node in node_tree.nodes:
            if node.type == "BACKGROUND":
                bg_node = node
                break
        if bg_node is not None:
            bg_node.inputs[0].default_value = (0.22, 0.22, 0.22, 1.0)
            bg_node.inputs[1].default_value = 1.0
    else:
        world.color = (0.22, 0.22, 0.22)

    # Remove existing lights to ensure consistent deterministic neutral lighting
    for obj in list(bpy.data.objects):
        if obj.type == "LIGHT":
            bpy.data.objects.remove(obj, do_unlink=True)

    # Key SUN light from front-top-right
    sun_data = bpy.data.lights.new(name="E2E_KeySun", type="SUN")
    sun_data.energy = 2.8
    sun_obj = bpy.data.objects.new(name="E2E_KeySun", object_data=sun_data)
    bpy.context.collection.objects.link(sun_obj)
    sun_pos = center + mathutils.Vector((height * 1.5, height * 2.0, height * 1.8))
    sun_obj.location = sun_pos
    sun_obj.rotation_euler = (center - sun_pos).to_track_quat("-Z", "Y").to_euler()

    # Soft AREA fill light from opposite rear-left
    area_data = bpy.data.lights.new(name="E2E_FillArea", type="AREA")
    area_data.energy = 180.0 * max(1.0, (height / 1.7) ** 2)
    area_data.size = max(1.5, height * 1.5)
    area_obj = bpy.data.objects.new(name="E2E_FillArea", object_data=area_data)
    bpy.context.collection.objects.link(area_obj)
    fill_pos = center + mathutils.Vector((-height * 1.8, -height * 1.6, height * 0.6))
    area_obj.location = fill_pos
    area_obj.rotation_euler = (center - fill_pos).to_track_quat("-Z", "Y").to_euler()


def _detect_front_sign(arm: bpy.types.Object | None, char_meshes: list[bpy.types.Object], min_z: float, height: float) -> float:
    """Detect whether front of character faces +Y (+1.0) or -Y (-1.0)."""
    if arm is not None:
        foot_vecs = []
        for side in ("L", "R"):
            foot = arm.data.bones.get(f"Foot.{side}")
            toe = arm.data.bones.get(f"Toe.{side}")
            if foot is not None and toe is not None:
                foot_vecs.append((arm.matrix_world @ toe.head_local) - (arm.matrix_world @ foot.head_local))
            elif foot is not None:
                foot_vecs.append((arm.matrix_world @ foot.tail_local) - (arm.matrix_world @ foot.head_local))
        if foot_vecs:
            avg_y = sum(v.y for v in foot_vecs) / len(foot_vecs)
            return 1.0 if avg_y >= 0.0 else -1.0

    # Fallback: check foot mesh protrusion in Y
    depsgraph = bpy.context.evaluated_depsgraph_get()
    foot_ys = []
    for m_obj in char_meshes:
        eval_obj = m_obj.evaluated_get(depsgraph)
        eval_mesh = eval_obj.to_mesh()
        try:
            for v in eval_mesh.vertices:
                w = m_obj.matrix_world @ v.co
                if w.z <= min_z + 0.12 * height:
                    foot_ys.append(w.y)
        finally:
            eval_obj.to_mesh_clear()
    if foot_ys:
        return 1.0 if abs(max(foot_ys)) >= abs(min(foot_ys)) else -1.0
    return 1.0


def _compute_bounds(char_meshes: list[bpy.types.Object]) -> tuple[mathutils.Vector, float, float, float]:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    pts: list[mathutils.Vector] = []
    for m_obj in char_meshes:
        eval_obj = m_obj.evaluated_get(depsgraph)
        eval_mesh = eval_obj.to_mesh()
        try:
            for v in eval_mesh.vertices:
                pts.append(m_obj.matrix_world @ v.co)
        finally:
            eval_obj.to_mesh_clear()
    if not pts:
        return mathutils.Vector((0.0, 0.0, 0.85)), 0.0, 1.7, 1.7
    min_x = min(p.x for p in pts)
    max_x = max(p.x for p in pts)
    min_y = min(p.y for p in pts)
    max_y = max(p.y for p in pts)
    min_z = min(p.z for p in pts)
    max_z = max(p.z for p in pts)
    center = mathutils.Vector(((min_x + max_x) * 0.5, (min_y + max_y) * 0.5, (min_z + max_z) * 0.5))
    height = max(0.2, max_z - min_z)
    return center, min_z, max_z, height


def _render_view(cam_obj: bpy.types.Object, cam_pos: mathutils.Vector, target: mathutils.Vector, out_path: Path, lens_mm: float = 50.0) -> None:
    cam_obj.data.lens = lens_mm
    cam_obj.data.clip_start = 0.01
    cam_obj.data.clip_end = 500.0
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (target - cam_pos).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj
    bpy.context.scene.render.filepath = str(out_path)
    bpy.ops.render.render(write_still=True)


def render_all_views(out_dir: Path, resolution: int, allow_fallback: bool) -> dict:
    out_dir.mkdir(parents=True, exist_ok=True)
    if bpy.context.active_object is not None and getattr(bpy.context.active_object, "mode", "OBJECT") != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in bpy.data.objects:
        if getattr(obj, "mode", "OBJECT") != "OBJECT":
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.mode_set(mode="OBJECT")
    arm = _select_primary_armature()
    if arm is not None:
        char_meshes = [
            o
            for o in bpy.data.objects
            if o.type == "MESH"
            and any(m.type == "ARMATURE" and m.object == arm for m in o.modifiers)
        ]
    else:
        char_meshes = [o for o in bpy.data.objects if o.type == "MESH"]

    if not char_meshes:
        return {"ok": False, "error": "No character meshes found to render"}

    # Reset pose to rest for the first 6 renders
    if arm is not None and arm.pose is not None:
        arm.data.pose_position = "POSE"
        for pb in arm.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_euler = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)
        bpy.context.view_layer.update()

    center, min_z, max_z, height = _compute_bounds(char_meshes)
    front_sign = _detect_front_sign(arm, char_meshes, min_z, height)

    _setup_lighting_and_world(center, height)

    scene = bpy.context.scene
    scene.render.resolution_x = resolution
    scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100

    cam_data = bpy.data.cameras.new(name="E2E_Camera")
    cam_obj = bpy.data.objects.new(name="E2E_Camera", object_data=cam_data)
    bpy.context.collection.objects.link(cam_obj)

    dist = height * 1.95
    head_target = mathutils.Vector((center.x, center.y, min_z + height * 0.90))
    face_dist = height * 0.55

    views: list[tuple[str, mathutils.Vector, mathutils.Vector, float]] = [
        ("front.png", center + mathutils.Vector((0.0, front_sign * dist, 0.0)), center, 50.0),
        ("back.png", center + mathutils.Vector((0.0, -front_sign * dist, 0.0)), center, 50.0),
        ("left.png", center + mathutils.Vector((-dist, 0.0, 0.0)), center, 50.0),
        ("right.png", center + mathutils.Vector((dist, 0.0, 0.0)), center, 50.0),
        (
            "three_quarter.png",
            center + mathutils.Vector((dist * 0.68, front_sign * dist * 0.72, height * 0.25)),
            center,
            50.0,
        ),
        (
            "face_closeup.png",
            head_target + mathutils.Vector((face_dist * 0.35, front_sign * face_dist * 0.92, height * 0.03)),
            head_target,
            65.0,
        ),
    ]

    rendered_files: list[str] = []
    for filename, cam_pos, target, lens in views:
        out_path = out_dir / filename
        _render_view(cam_obj, cam_pos, target, out_path, lens_mm=lens)
        rendered_files.append(str(out_path))

    # Apply pose deformation for posed_deformation.png
    posed_bones: list[str] = []
    if arm is not None and arm.pose is not None:
        for bone_name, deg_xyz in POSES_DEG.items():
            pb = arm.pose.bones.get(bone_name)
            if pb is not None:
                pb.rotation_mode = "XYZ"
                pb.rotation_euler = mathutils.Euler(
                    (math.radians(deg_xyz[0]), math.radians(deg_xyz[1]), math.radians(deg_xyz[2])),
                    "XYZ",
                )
                posed_bones.append(bone_name)
        if not posed_bones and allow_fallback:
            deform_names = [b.name for b in arm.data.bones if b.use_deform]
            for idx, bname in enumerate(deform_names[:10]):
                pb = arm.pose.bones.get(bname)
                if pb is not None:
                    pb.rotation_mode = "XYZ"
                    sign = 1.0 if idx % 2 == 0 else -1.0
                    pb.rotation_euler = mathutils.Euler((math.radians(22.0 * sign), 0.0, math.radians(12.0 * sign)), "XYZ")
                    posed_bones.append(bname)
        bpy.context.view_layer.update()

    posed_path = out_dir / "posed_deformation.png"
    _render_view(
        cam_obj,
        center + mathutils.Vector((dist * 0.72, front_sign * dist * 0.68, height * 0.20)),
        center,
        posed_path,
        lens_mm=50.0,
    )
    rendered_files.append(str(posed_path))

    manifest = {
        "ok": True,
        "engine": scene.render.engine,
        "resolution": [resolution, resolution],
        "front_sign_y": front_sign,
        "height": height,
        "posed_bones": posed_bones,
        "files": rendered_files,
    }
    (out_dir / "render_manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    return manifest


def main() -> int:
    out_dir, resolution, allow_fallback = _parse_args()
    manifest = render_all_views(out_dir=out_dir, resolution=resolution, allow_fallback=allow_fallback)
    print(f"RENDER_OK files={len(manifest.get('files', []))} engine={manifest.get('engine')}")
    return 0 if manifest.get("ok") else 1


if __name__ == "__main__":
    sys.exit(main())
