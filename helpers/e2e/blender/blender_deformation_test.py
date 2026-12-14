"""Blender 5.3.0 --background pose-mode deformation test for BodyFPS.

Usage:
    blender.exe --background <file.blend> --python blender_deformation_test.py -- <out_json> [--extreme] [--allow-fallback-bones]
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import bpy
import mathutils


STANDARD_POSES_DEG: dict[str, tuple[float, float, float]] = {
    "Spine": (15.0, 0.0, 0.0),
    "Chest": (10.0, 0.0, 12.0),
    "UpperArm.L": (25.0, 0.0, 20.0),
    "LowerArm.L": (-35.0, 0.0, 0.0),
    "UpperArm.R": (-20.0, 0.0, -25.0),
    "LowerArm.R": (-35.0, 0.0, 0.0),
    "UpperLeg.L": (-25.0, 0.0, 0.0),
    "LowerLeg.L": (35.0, 0.0, 0.0),
    "UpperLeg.R": (20.0, 0.0, 0.0),
    "LowerLeg.R": (30.0, 0.0, 0.0),
}

EXTREME_POSES_DEG: dict[str, tuple[float, float, float]] = {
    "Spine": (30.0, 0.0, 15.0),
    "Chest": (20.0, 0.0, -15.0),
    "Neck": (15.0, 10.0, 10.0),
    "Head": (20.0, 10.0, 10.0),
    "UpperArm.L": (45.0, 15.0, 35.0),
    "LowerArm.L": (-45.0, 0.0, 0.0),
    "UpperArm.R": (-45.0, -15.0, -35.0),
    "LowerArm.R": (-45.0, 0.0, 0.0),
    "UpperLeg.L": (-45.0, 0.0, 10.0),
    "LowerLeg.L": (45.0, 0.0, 0.0),
    "UpperLeg.R": (45.0, 0.0, -10.0),
    "LowerLeg.R": (45.0, 0.0, 0.0),
}


def _parse_args() -> tuple[Path, bool, bool]:
    if "--" not in sys.argv:
        raise ValueError("Expected '-- <out_json>' arguments after '--'")
    idx = sys.argv.index("--")
    user_args = sys.argv[idx + 1 :]
    if not user_args:
        raise ValueError("Missing output JSON path after '--'")
    out_json = Path(user_args[0])
    extreme = "--extreme" in user_args
    allow_fallback = "--allow-fallback-bones" in user_args
    return out_json, extreme, allow_fallback


def _select_primary_armature() -> bpy.types.Object | None:
    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not armatures:
        return None
    for arm in armatures:
        if arm.name == "Armature":
            return arm
    return armatures[0]


def _capture_world_mesh_state(
    char_meshes: list[bpy.types.Object],
) -> tuple[
    list[tuple[float, float, float]],
    list[tuple[int, int, float]],
    dict[str, list[tuple[float, float, float]]],
]:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    all_verts: list[tuple[float, float, float]] = []
    all_edges: list[tuple[int, int, float]] = []
    verts_by_name: dict[str, list[tuple[float, float, float]]] = {}
    vert_offset = 0

    for m_obj in char_meshes:
        eval_obj = m_obj.evaluated_get(depsgraph)
        eval_mesh = eval_obj.to_mesh()
        obj_pts: list[tuple[float, float, float]] = []
        try:
            pts = [m_obj.matrix_world @ v.co for v in eval_mesh.vertices]
            for pt in pts:
                tup = (float(pt.x), float(pt.y), float(pt.z))
                all_verts.append(tup)
                obj_pts.append(tup)
            verts_by_name[m_obj.name] = obj_pts
            for edge in eval_mesh.edges:
                i0 = int(edge.vertices[0])
                i1 = int(edge.vertices[1])
                d = (pts[i0] - pts[i1]).length
                all_edges.append((vert_offset + i0, vert_offset + i1, float(d)))
            vert_offset += len(pts)
        finally:
            eval_obj.to_mesh_clear()

    return all_verts, all_edges, verts_by_name


def _min_head_body_gap(
    verts_by_name: dict[str, list[tuple[float, float, float]]],
) -> float | None:
    head_pts: list[tuple[float, float, float]] = []
    body_pts: list[tuple[float, float, float]] = []
    for name, pts in verts_by_name.items():
        if "head" in name.lower():
            head_pts.extend(pts)
        else:
            body_pts.extend(pts)
    if not head_pts or not body_pts:
        return None
    kd = mathutils.kdtree.KDTree(len(body_pts))
    for idx, pt in enumerate(body_pts):
        kd.insert(pt, idx)
    kd.balance()
    min_dist: float | None = None
    for hpt in head_pts:
        if any(math.isnan(c) or math.isinf(c) for c in hpt):
            continue
        _, _, dist = kd.find(hpt)
        if min_dist is None or dist < min_dist:
            min_dist = float(dist)
    return min_dist


def run_deformation_test(extreme: bool, allow_fallback: bool) -> dict:
    if bpy.context.active_object is not None and getattr(bpy.context.active_object, "mode", "OBJECT") != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in bpy.data.objects:
        if getattr(obj, "mode", "OBJECT") != "OBJECT":
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.mode_set(mode="OBJECT")
    arm = _select_primary_armature()
    if arm is None:
        return {"ok": False, "error": "No ARMATURE object found in .blend"}

    char_meshes = [
        o
        for o in bpy.data.objects
        if o.type == "MESH"
        and any(m.type == "ARMATURE" and m.object == arm for m in o.modifiers)
    ]
    if not char_meshes:
        return {"ok": False, "error": "No character MESH objects bound to primary Armature"}

    initial_pose_position = str(arm.data.pose_position)
    # Clear any pre-existing pose transforms and force POSE mode
    arm.data.pose_position = "POSE"
    if arm.pose is not None:
        for pb in arm.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_euler = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    rest_verts, rest_edges, rest_verts_by_name = _capture_world_mesh_state(char_meshes)

    pose_table = EXTREME_POSES_DEG if extreme else STANDARD_POSES_DEG
    posed_bones: list[str] = []
    missing_pose_bones: list[str] = []

    for bone_name, deg_xyz in pose_table.items():
        pb = arm.pose.bones.get(bone_name) if arm.pose is not None else None
        if pb is None:
            missing_pose_bones.append(bone_name)
            continue
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = mathutils.Euler(
            (math.radians(deg_xyz[0]), math.radians(deg_xyz[1]), math.radians(deg_xyz[2])),
            "XYZ",
        )
        posed_bones.append(bone_name)

    used_fallback = False
    if not posed_bones and allow_fallback and arm.pose is not None:
        used_fallback = True
        deform_names = [b.name for b in arm.data.bones if b.use_deform]
        for idx, bname in enumerate(deform_names[:12]):
            pb = arm.pose.bones.get(bname)
            if pb is None:
                continue
            pb.rotation_mode = "XYZ"
            sign = 1.0 if idx % 2 == 0 else -1.0
            pb.rotation_euler = mathutils.Euler((math.radians(20.0 * sign), 0.0, math.radians(10.0 * sign)), "XYZ")
            posed_bones.append(bname)

    bpy.context.view_layer.update()
    posed_verts, _, posed_verts_by_name = _capture_world_mesh_state(char_meshes)

    if len(rest_verts) != len(posed_verts):
        return {
            "ok": False,
            "error": f"Vertex count changed after pose ({len(rest_verts)} -> {len(posed_verts)})",
        }

    displacements: list[float] = []
    has_nan_or_inf = False
    for p0, p1 in zip(rest_verts, posed_verts):
        if any(math.isnan(c) or math.isinf(c) for c in p1):
            has_nan_or_inf = True
            continue
        dx = p1[0] - p0[0]
        dy = p1[1] - p0[1]
        dz = p1[2] - p0[2]
        displacements.append(math.sqrt(dx * dx + dy * dy + dz * dz))

    total_verts = len(rest_verts)
    moved_verts = sum(1 for d in displacements if d > 1e-4)
    moved_ratio = (moved_verts / total_verts) if total_verts > 0 else 0.0
    mean_disp = (sum(displacements) / len(displacements)) if displacements else 0.0
    max_disp = max(displacements) if displacements else 0.0

    max_edge_stretch_ratio = 1.0
    max_posed_edge = 0.0
    for i0, i1, rest_len in rest_edges:
        p0 = posed_verts[i0]
        p1 = posed_verts[i1]
        if any(math.isnan(c) or math.isinf(c) for c in (*p0, *p1)):
            continue
        posed_len = math.sqrt((p1[0] - p0[0]) ** 2 + (p1[1] - p0[1]) ** 2 + (p1[2] - p0[2]) ** 2)
        if posed_len > max_posed_edge:
            max_posed_edge = posed_len
        if rest_len > 1e-5:
            ratio = posed_len / rest_len
            if ratio > max_edge_stretch_ratio:
                max_edge_stretch_ratio = ratio

    head_body_gap_rest_m = _min_head_body_gap(rest_verts_by_name)
    head_body_gap_posed_m = _min_head_body_gap(posed_verts_by_name)
    head_body_gap_delta_m = (
        abs(head_body_gap_posed_m - head_body_gap_rest_m)
        if (head_body_gap_rest_m is not None and head_body_gap_posed_m is not None)
        else None
    )

    return {
        "ok": True,
        "mode": "extreme" if extreme else "standard",
        "initial_pose_position": initial_pose_position,
        "used_fallback_bones": used_fallback,
        "posed_bones": posed_bones,
        "missing_pose_bones": missing_pose_bones,
        "total_verts": total_verts,
        "moved_verts": moved_verts,
        "moved_ratio": moved_ratio,
        "mean_disp": mean_disp,
        "max_disp": max_disp,
        "max_edge_stretch_ratio": max_edge_stretch_ratio,
        "max_posed_edge": max_posed_edge,
        "head_body_gap_rest_m": head_body_gap_rest_m,
        "head_body_gap_posed_m": head_body_gap_posed_m,
        "head_body_gap_delta_m": head_body_gap_delta_m,
        "has_nan_or_inf": has_nan_or_inf,
    }


def main() -> int:
    out_json, extreme, allow_fallback = _parse_args()
    out_json.parent.mkdir(parents=True, exist_ok=True)
    report = run_deformation_test(extreme=extreme, allow_fallback=allow_fallback)
    out_json.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(
        f"DEFORM_OK mode={report.get('mode')} moved={report.get('moved_verts')}/{report.get('total_verts')} "
        f"max_disp={report.get('max_disp', 0.0):.4f} stretch={report.get('max_edge_stretch_ratio', 0.0):.4f}"
    )
    return 0 if report.get("ok") else 1


if __name__ == "__main__":
    sys.exit(main())
