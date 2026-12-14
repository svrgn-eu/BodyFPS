"""Blender 5.3.0 --background programmatic inspection probe for BodyFPS.

Usage:
    blender.exe --background <file.blend> --python blender_inspect.py -- <out_json>
"""

from __future__ import annotations

import json
import math
import sys
from collections import deque
from pathlib import Path

import bpy


REQUIRED_DEFORM_BONES = (
    "Hips",
    "Spine",
    "Chest",
    "Neck",
    "Head",
    "Shoulder.L",
    "UpperArm.L",
    "LowerArm.L",
    "Hand.L",
    "Shoulder.R",
    "UpperArm.R",
    "LowerArm.R",
    "Hand.R",
    "UpperLeg.L",
    "LowerLeg.L",
    "Foot.L",
    "Toe.L",
    "UpperLeg.R",
    "LowerLeg.R",
    "Foot.R",
    "Toe.R",
)

EXPECTED_BONE_PARENTS: dict[str, str | None] = {
    "Hips": None,
    "Spine": "Hips",
    "Chest": "Spine",
    "Neck": "Chest",
    "Head": "Neck",
    "Shoulder.L": "Chest",
    "UpperArm.L": "Shoulder.L",
    "LowerArm.L": "UpperArm.L",
    "Hand.L": "LowerArm.L",
    "Shoulder.R": "Chest",
    "UpperArm.R": "Shoulder.R",
    "LowerArm.R": "UpperArm.R",
    "Hand.R": "LowerArm.R",
    "UpperLeg.L": "Hips",
    "LowerLeg.L": "UpperLeg.L",
    "Foot.L": "LowerLeg.L",
    "Toe.L": "Foot.L",
    "UpperLeg.R": "Hips",
    "LowerLeg.R": "UpperLeg.R",
    "Foot.R": "LowerLeg.R",
    "Toe.R": "Foot.R",
}


def _parse_args() -> Path:
    if "--" not in sys.argv:
        raise ValueError("Expected '-- <out_json>' arguments after '--'")
    idx = sys.argv.index("--")
    user_args = sys.argv[idx + 1 :]
    if not user_args:
        raise ValueError("Missing output JSON path after '--'")
    return Path(user_args[0])


def _select_primary_armature() -> bpy.types.Object | None:
    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not armatures:
        return None
    for arm in armatures:
        if arm.name == "Armature":
            return arm
    return armatures[0]


def _connected_islands(mesh: bpy.types.Mesh) -> list[list[int]]:
    n_verts = len(mesh.vertices)
    if n_verts == 0:
        return []
    adj: list[list[int]] = [[] for _ in range(n_verts)]
    for edge in mesh.edges:
        v0, v1 = int(edge.vertices[0]), int(edge.vertices[1])
        adj[v0].append(v1)
        adj[v1].append(v0)

    visited = [False] * n_verts
    islands: list[list[int]] = []
    for start in range(n_verts):
        if visited[start]:
            continue
        comp: list[int] = []
        queue: deque[int] = deque([start])
        visited[start] = True
        while queue:
            cur = queue.popleft()
            comp.append(cur)
            for nxt in adj[cur]:
                if not visited[nxt]:
                    visited[nxt] = True
                    queue.append(nxt)
        islands.append(comp)
    islands.sort(key=len, reverse=True)
    return islands


def inspect_blend() -> dict:
    if bpy.context.active_object is not None and getattr(bpy.context.active_object, "mode", "OBJECT") != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in bpy.data.objects:
        if getattr(obj, "mode", "OBJECT") != "OBJECT":
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.mode_set(mode="OBJECT")
    arm = _select_primary_armature()
    armatures = [o.name for o in bpy.data.objects if o.type == "ARMATURE"]

    if arm is not None:
        char_meshes = [
            o
            for o in bpy.data.objects
            if o.type == "MESH"
            and any(m.type == "ARMATURE" and m.object == arm for m in o.modifiers)
        ]
    else:
        char_meshes = []

    all_mesh_objects = [o.name for o in bpy.data.objects if o.type == "MESH"]
    char_mesh_name_set = {m.name for m in char_meshes}
    unrigged_meshes = sorted(n for n in all_mesh_objects if n not in char_mesh_name_set)

    bone_names: list[str] = []
    deform_bone_names: list[str] = []
    bone_parents: dict[str, str | None] = {}
    hierarchy_mismatches: list[str] = []
    lr_pair_mismatches: list[str] = []
    pose_position = None
    l_deform_count = 0
    r_deform_count = 0
    missing_required_bones = list(REQUIRED_DEFORM_BONES)
    rest_facing_plus_y = False
    facing_evidence = ""

    if arm is not None:
        pose_position = str(arm.data.pose_position)
        bone_names = [b.name for b in arm.data.bones]
        deform_bone_names = [b.name for b in arm.data.bones if b.use_deform]
        bone_parents = {
            b.name: (b.parent.name if b.parent is not None else None)
            for b in arm.data.bones
        }
        deform_set = set(deform_bone_names)
        missing_required_bones = [b for b in REQUIRED_DEFORM_BONES if b not in deform_set]
        for bname, exp_parent in EXPECTED_BONE_PARENTS.items():
            if bname not in bone_parents:
                hierarchy_mismatches.append(f"missing:{bname}")
            elif bone_parents[bname] != exp_parent:
                hierarchy_mismatches.append(
                    f"{bname}:expected={exp_parent},actual={bone_parents[bname]}"
                )
        l_bases = {b[:-2] for b in deform_bone_names if b.endswith(".L")}
        r_bases = {b[:-2] for b in deform_bone_names if b.endswith(".R")}
        lr_pair_mismatches = sorted(
            [f"missing_R:{base}" for base in (l_bases - r_bases)]
            + [f"missing_L:{base}" for base in (r_bases - l_bases)]
        )
        l_deform_count = sum(1 for b in deform_bone_names if b.endswith(".L"))
        r_deform_count = sum(1 for b in deform_bone_names if b.endswith(".R"))

        # Determine rest-pose forward facing in Blender (+Y expected)
        foot_vecs = []
        for side in ("L", "R"):
            foot = arm.data.bones.get(f"Foot.{side}")
            toe = arm.data.bones.get(f"Toe.{side}")
            if foot is not None and toe is not None:
                vec = (arm.matrix_world @ toe.head_local) - (arm.matrix_world @ foot.head_local)
                foot_vecs.append(vec)
            elif foot is not None:
                vec = (arm.matrix_world @ foot.tail_local) - (arm.matrix_world @ foot.head_local)
                foot_vecs.append(vec)
        if foot_vecs:
            avg_y = sum(v.y for v in foot_vecs) / len(foot_vecs)
            avg_x = sum(v.x for v in foot_vecs) / len(foot_vecs)
            rest_facing_plus_y = avg_y > 0.01 and abs(avg_y) > abs(avg_x)
            facing_evidence = f"foot_bone_vec=(x:{avg_x:.4f}, y:{avg_y:.4f})"

    total_verts = 0
    total_edges = 0
    total_polys = 0
    total_tris = 0
    unweighted_verts = 0
    non_normalized_verts = 0
    loose_vertices = 0
    island_counts_by_mesh: dict[str, list[int]] = {}
    world_verts: list[tuple[float, float, float]] = []
    mesh_details: list[dict] = []
    materials_seen: set[bpy.types.Material] = set()
    tex_image_nodes: list[dict] = []
    tex_any_nodes: list[dict] = []
    head_mesh_names: list[str] = []
    body_mesh_names: list[str] = []

    deform_set = set(deform_bone_names)
    head_small_islands_candidates: list[tuple[str, list[float]]] = []

    saved_arm_mods: list[tuple[bpy.types.Modifier, bool]] = []
    for m_obj in char_meshes:
        for mod in m_obj.modifiers:
            if mod.type == "ARMATURE":
                saved_arm_mods.append((mod, bool(mod.show_viewport)))
                mod.show_viewport = False
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()

    try:
        for m_obj in char_meshes:
            eval_obj = m_obj.evaluated_get(depsgraph)
            mesh = eval_obj.to_mesh()
            try:
                mesh.calc_loop_triangles()
                n_v = len(mesh.vertices)
                n_e = len(mesh.edges)
                n_p = len(mesh.polygons)
                n_t = len(mesh.loop_triangles)
                total_verts += n_v
                total_edges += n_e
                total_polys += n_p
                total_tris += n_t

                if "head" in m_obj.name.lower():
                    head_mesh_names.append(m_obj.name)
                else:
                    body_mesh_names.append(m_obj.name)

                # Degree check for 0-edge loose vertices
                deg = [0] * n_v
                for edge in mesh.edges:
                    deg[edge.vertices[0]] += 1
                    deg[edge.vertices[1]] += 1
                mesh_loose = sum(1 for d in deg if d == 0)
                loose_vertices += mesh_loose

                islands = _connected_islands(mesh)
                island_counts_by_mesh[m_obj.name] = [len(c) for c in islands]
                if len(islands) > 1:
                    for comp in islands[1:]:
                        if len(comp) <= 150:
                            comp_zs = [float((m_obj.matrix_world @ mesh.vertices[idx].co).z) for idx in comp]
                            head_small_islands_candidates.append((m_obj.name, comp_zs))

                # Vertex group weights against deform bones
                vg_index_to_name = {vg.index: vg.name for vg in m_obj.vertex_groups}
                m_unweighted = 0
                m_non_norm = 0
                m_world_pts: list[tuple[float, float, float]] = []

                for v in mesh.vertices:
                    wco = m_obj.matrix_world @ v.co
                    pt = (float(wco.x), float(wco.y), float(wco.z))
                    world_verts.append(pt)
                    m_world_pts.append(pt)

                    w_sum = 0.0
                    for g in v.groups:
                        g_name = vg_index_to_name.get(g.group, "")
                        if g_name in deform_set:
                            w_sum += float(g.weight)
                    if w_sum <= 1e-6:
                        m_unweighted += 1
                    elif abs(w_sum - 1.0) > 0.02:
                        m_non_norm += 1

                unweighted_verts += m_unweighted
                non_normalized_verts += m_non_norm

                for slot in m_obj.material_slots:
                    if slot.material is not None:
                        materials_seen.add(slot.material)

                mesh_details.append(
                    {
                        "name": m_obj.name,
                        "verts": n_v,
                        "editable_base_verts": len(m_obj.data.vertices),
                        "edges": n_e,
                        "polys": n_p,
                        "tris": n_t,
                        "mirror_modifiers": [mod.name for mod in m_obj.modifiers if mod.type == "MIRROR"],
                        "islands": [len(c) for c in islands],
                        "loose_vertices": mesh_loose,
                        "unweighted_verts": m_unweighted,
                        "non_normalized_verts": m_non_norm,
                        "materials": [s.material.name for s in m_obj.material_slots if s.material is not None],
                    }
                )
            finally:
                eval_obj.to_mesh_clear()
    finally:
        for mod, prev_vis in saved_arm_mods:
            mod.show_viewport = prev_vis
        bpy.context.view_layer.update()

    # Check all materials in the .blend (rigged and unrigged) for TEX_* nodes (without accessing mat.use_nodes)
    all_materials: list[bpy.types.Material] = list(materials_seen)
    for mat in bpy.data.materials:
        if mat not in materials_seen:
            all_materials.append(mat)
    for mat in all_materials:
        node_tree = getattr(mat, "node_tree", None)
        if node_tree is not None:
            for node in node_tree.nodes:
                if node.type.startswith("TEX_"):
                    img_name = node.image.name if getattr(node, "image", None) else None
                    entry = {
                        "material": mat.name,
                        "node": node.name,
                        "type": str(node.type),
                        "image": img_name,
                    }
                    tex_any_nodes.append(entry)
                    if node.type == "TEX_IMAGE":
                        tex_image_nodes.append(entry)

    external_images = [
        {
            "name": img.name,
            "type": str(img.type),
            "size": [int(img.size[0]), int(img.size[1])],
            "filepath": str(img.filepath),
        }
        for img in bpy.data.images
        if img.type not in ("RENDER_RESULT", "COMPOSITING")
        and img.name not in ("Render Result", "Viewer Node")
    ]

    if world_verts:
        xs = [p[0] for p in world_verts]
        ys = [p[1] for p in world_verts]
        zs = [p[2] for p in world_verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)
        height = max_z - min_z
        width_x = max_x - min_x
        depth_y = max_y - min_y
    else:
        min_x = max_x = min_y = max_y = min_z = max_z = height = width_x = depth_y = 0.0

    # Head-zone flatness / non-facial-detail heuristics
    head_zone_z = min_z + 0.85 * height
    head_zone_verts = sum(1 for p in world_verts if p[2] >= head_zone_z) if world_verts else 0
    if head_mesh_names:
        explicit_head_verts = sum(
            m["verts"] for m in mesh_details if m["name"] in head_mesh_names
        )
        head_vert_ratio = (explicit_head_verts / total_verts) if total_verts > 0 else 0.0
    else:
        head_vert_ratio = (head_zone_verts / total_verts) if total_verts > 0 else 0.0

    head_small_islands = 0
    for cand_name, comp_zs in head_small_islands_candidates:
        avg_z = sum(comp_zs) / len(comp_zs)
        if avg_z >= head_zone_z or cand_name in head_mesh_names:
            head_small_islands += 1

    # Fallback rest-facing check via foot mesh Y asymmetry if foot bones missing
    if not facing_evidence and world_verts and height > 0.1:
        foot_pts = [p for p in world_verts if p[2] <= min_z + 0.12 * height]
        if foot_pts:
            f_min_y = min(p[1] for p in foot_pts)
            f_max_y = max(p[1] for p in foot_pts)
            rest_facing_plus_y = abs(f_max_y) > abs(f_min_y)
            facing_evidence = f"foot_mesh_y=[{f_min_y:.4f}, {f_max_y:.4f}]"

    actions = [
        {
            "name": act.name,
            "frame_range": [float(act.frame_range[0]), float(act.frame_range[1])],
        }
        for act in bpy.data.actions
    ]

    # Evaluate Run animation ground non-penetration and sprinting camera near-plane clearance (frames 0..16)
    run_min_z = 99.0
    run_min_cam_dist = 99.0
    run_action = bpy.data.actions.get("Run")
    body_objs = [m for m in char_meshes if "head" not in m.name.lower()]
    if arm is not None and run_action is not None and body_objs:
        import mathutils

        is_male_rig = height >= 1.78
        sprint_eye_z = (1.72 if is_male_rig else 1.57) - 0.015
        sprint_cam_pt = mathutils.Vector((0.0, 0.12, sprint_eye_z))

        arm.animation_data_create()
        prev_action = arm.animation_data.action
        prev_frame = int(bpy.context.scene.frame_current)
        saved_nla_mutes = [(trk, bool(trk.mute)) for trk in arm.animation_data.nla_tracks]
        for trk, _ in saved_nla_mutes:
            trk.mute = True
        arm.animation_data.action = run_action
        slots = getattr(run_action, "slots", None)
        if slots and hasattr(arm.animation_data, "action_slot"):
            arm.animation_data.action_slot = slots[0]

        try:
            for f in range(0, 17):
                bpy.context.scene.frame_set(f)
                bpy.context.view_layer.update()
                dg_run = bpy.context.evaluated_depsgraph_get()
                for b_obj in body_objs:
                    ev_b = b_obj.evaluated_get(dg_run)
                    ev_m = ev_b.to_mesh()
                    try:
                        mw = b_obj.matrix_world
                        for v in ev_m.vertices:
                            pw = mw @ v.co
                            if float(pw.z) < run_min_z:
                                run_min_z = float(pw.z)
                            cam_d = float((pw - sprint_cam_pt).length)
                            if cam_d < run_min_cam_dist:
                                run_min_cam_dist = cam_d
                    finally:
                        ev_b.to_mesh_clear()
        finally:
            arm.animation_data.action = prev_action
            for trk, was_muted in saved_nla_mutes:
                trk.mute = was_muted
            bpy.context.scene.frame_set(prev_frame)
            bpy.context.view_layer.update()

    # Validate no NaN/Inf in rest mesh
    has_nan_or_inf = any(
        math.isnan(c) or math.isinf(c) for pt in world_verts for c in pt
    )

    return {
        "blend_file": str(bpy.data.filepath),
        "blender_version": ".".join(str(x) for x in bpy.app.version),
        "armatures": armatures,
        "primary_armature": arm.name if arm is not None else None,
        "pose_position": pose_position,
        "bone_count": len(bone_names),
        "deform_bone_count": len(deform_bone_names),
        "deform_bone_names": deform_bone_names,
        "bone_parents": bone_parents,
        "hierarchy_mismatches": hierarchy_mismatches,
        "lr_pair_mismatches": lr_pair_mismatches,
        "missing_required_bones": missing_required_bones,
        "l_deform_count": l_deform_count,
        "r_deform_count": r_deform_count,
        "rest_facing_plus_y": rest_facing_plus_y,
        "facing_evidence": facing_evidence,
        "all_mesh_objects": all_mesh_objects,
        "unrigged_meshes": unrigged_meshes,
        "character_mesh_names": [m.name for m in char_meshes],
        "head_mesh_names": head_mesh_names,
        "body_mesh_names": body_mesh_names,
        "has_separate_head_mesh": len(head_mesh_names) > 0,
        "mesh_details": mesh_details,
        "total_verts": total_verts,
        "total_edges": total_edges,
        "total_polys": total_polys,
        "total_tris": total_tris,
        "bounds": {
            "min_x": min_x,
            "max_x": max_x,
            "min_y": min_y,
            "max_y": max_y,
            "min_z": min_z,
            "max_z": max_z,
            "height": height,
            "width_x": width_x,
            "depth_y": depth_y,
        },
        "loose_vertices": loose_vertices,
        "island_counts_by_mesh": island_counts_by_mesh,
        "head_small_islands": head_small_islands,
        "head_vert_ratio": head_vert_ratio,
        "unweighted_verts": unweighted_verts,
        "non_normalized_verts": non_normalized_verts,
        "external_images": external_images,
        "tex_image_nodes": tex_image_nodes,
        "tex_any_nodes": tex_any_nodes,
        "material_count": len(materials_seen),
        "actions": actions,
        "action_names": [a["name"] for a in actions],
        "run_min_z": run_min_z,
        "run_min_cam_dist": run_min_cam_dist,
        "has_nan_or_inf": has_nan_or_inf,
    }


def main() -> int:
    out_json = _parse_args()
    out_json.parent.mkdir(parents=True, exist_ok=True)
    report = inspect_blend()
    out_json.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"INSPECT_OK verts={report['total_verts']} tris={report['total_tris']} height={report['bounds']['height']:.4f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
