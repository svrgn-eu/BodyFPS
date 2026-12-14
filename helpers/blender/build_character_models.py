"""Deterministic Blender 5.3 pipeline for BodyFPS Female and Male rigged models.

Reads the Rigify-rigged base meshes staged in `res/models/source/`:
  - `res/models/source/BaseMesh_Female_4864_Rigged.blend` (4864 base quads)
  - `res/models/source/BaseMesh_Male_4552_Rigged.blend`   (4552 base quads)

Preserves the exact low-poly character geometry, maps Rigify `DEF-*` bone joints
and painted vertex weights onto a clean 51-bone humanoid deform `Armature`
(including 3-phalanx 5-finger hands), separates watertight `HeadMesh` and
`BodyMesh` along the 20-vertex neck collar ring (`ShadowsOnly` head readiness),
assigns untextured matte clay materials, authors smooth basic skeletal
animations (`Idle`, `Walk`, `WalkBack`, `StrafeLeft`, `StrafeRight`, `Run`,
`CrouchIdle`, `CrouchWalk`, `Jump`), and writes:
  - Tier-1 masters:
      `res/models/FemaleBaseMesh.blend`
      `res/models/MaleBaseMesh.blend`
  - Tier-2 runtime glTF2 binaries:
      `src/Runtime/assets/models/MdlFemaleBase.glb`
      `src/Runtime/assets/models/MdlMaleBase.glb`

Usage:
  blender.exe --background --python helpers/blender/build_character_models.py [-- --only female|male]
"""

from __future__ import annotations

from collections import deque
from dataclasses import dataclass
import math
from pathlib import Path
import sys

import bmesh
import bpy
import mathutils


REPO_ROOT = Path(__file__).resolve().parents[2]
SOURCE_DIR = REPO_ROOT / "res" / "models" / "source"
RES_MODELS_DIR = REPO_ROOT / "res" / "models"
RUNTIME_MODELS_DIR = REPO_ROOT / "src" / "Runtime" / "assets" / "models"


@dataclass(frozen=True)
class CharacterSpec:
    """Configuration record for building a rigged BodyFPS character asset."""

    key: str
    source_blend: Path
    master_blend_out: Path
    runtime_glb_out: Path
    material_name: str
    base_color: tuple[float, float, float, float]
    target_collar_head_faces: int = 192


FEMALE_SPEC = CharacterSpec(
    key="female",
    source_blend=SOURCE_DIR / "BaseMesh_Female_4864_Rigged.blend",
    master_blend_out=RES_MODELS_DIR / "FemaleBaseMesh.blend",
    runtime_glb_out=RUNTIME_MODELS_DIR / "MdlFemaleBase.glb",
    material_name="MatFemaleClay",
    base_color=(0.72, 0.70, 0.69, 1.0),
    target_collar_head_faces=192,
)

MALE_SPEC = CharacterSpec(
    key="male",
    source_blend=SOURCE_DIR / "BaseMesh_Male_4552_Rigged.blend",
    master_blend_out=RES_MODELS_DIR / "MaleBaseMesh.blend",
    runtime_glb_out=RUNTIME_MODELS_DIR / "MdlMaleBase.glb",
    material_name="MatMaleClay",
    base_color=(0.68, 0.70, 0.72, 1.0),
    target_collar_head_faces=192,
)


ALL_DEFORM_BONES: tuple[str, ...] = (
    "Hips",
    "Spine",
    "Chest",
    "Neck",
    "Head",
    "Shoulder.L",
    "UpperArm.L",
    "LowerArm.L",
    "Hand.L",
    "Thumb.L",
    "Thumb2.L",
    "Thumb3.L",
    "Index.L",
    "Index2.L",
    "Index3.L",
    "Middle.L",
    "Middle2.L",
    "Middle3.L",
    "Ring.L",
    "Ring2.L",
    "Ring3.L",
    "Pinky.L",
    "Pinky2.L",
    "Pinky3.L",
    "Shoulder.R",
    "UpperArm.R",
    "LowerArm.R",
    "Hand.R",
    "Thumb.R",
    "Thumb2.R",
    "Thumb3.R",
    "Index.R",
    "Index2.R",
    "Index3.R",
    "Middle.R",
    "Middle2.R",
    "Middle3.R",
    "Ring.R",
    "Ring2.R",
    "Ring3.R",
    "Pinky.R",
    "Pinky2.R",
    "Pinky3.R",
    "UpperLeg.L",
    "LowerLeg.L",
    "Foot.L",
    "Toe.L",
    "UpperLeg.R",
    "LowerLeg.R",
    "Foot.R",
    "Toe.R",
)


def _build_rigify_to_bodyfps_weight_map() -> dict[str, str]:
    """Map Rigify DEF-* vertex group names onto the 51-bone BodyFPS Armature."""
    mapping: dict[str, str] = {
        "DEF-spine": "Hips",
        "DEF-pelvis.L": "Hips",
        "DEF-pelvis.R": "Hips",
        "DEF-spine.001": "Spine",
        "DEF-spine.002": "Spine",
        "DEF-spine.003": "Chest",
        "DEF-breast.L": "Chest",
        "DEF-breast.R": "Chest",
        "DEF-spine.004": "Neck",
        "DEF-spine.005": "Neck",
        "DEF-spine.006": "Head",
    }
    for s in ("L", "R"):
        mapping[f"DEF-shoulder.{s}"] = f"Shoulder.{s}"
        mapping[f"DEF-upper_arm.{s}"] = f"UpperArm.{s}"
        mapping[f"DEF-upper_arm.{s}.001"] = f"UpperArm.{s}"
        mapping[f"DEF-forearm.{s}"] = f"LowerArm.{s}"
        mapping[f"DEF-forearm.{s}.001"] = f"LowerArm.{s}"
        mapping[f"DEF-hand.{s}"] = f"Hand.{s}"
        for p_idx in ("01", "02", "03", "04"):
            mapping[f"DEF-palm.{p_idx}.{s}"] = f"Hand.{s}"

        mapping[f"DEF-thumb.01.{s}"] = f"Thumb.{s}"
        mapping[f"DEF-thumb.02.{s}"] = f"Thumb2.{s}"
        mapping[f"DEF-thumb.03.{s}"] = f"Thumb3.{s}"

        for rig_finger, dst_finger in (
            ("f_index", "Index"),
            ("f_middle", "Middle"),
            ("f_ring", "Ring"),
            ("f_pinky", "Pinky"),
        ):
            mapping[f"DEF-{rig_finger}.01.{s}"] = f"{dst_finger}.{s}"
            mapping[f"DEF-{rig_finger}.02.{s}"] = f"{dst_finger}2.{s}"
            mapping[f"DEF-{rig_finger}.03.{s}"] = f"{dst_finger}3.{s}"

        mapping[f"DEF-thigh.{s}"] = f"UpperLeg.{s}"
        mapping[f"DEF-thigh.{s}.001"] = f"UpperLeg.{s}"
        mapping[f"DEF-shin.{s}"] = f"LowerLeg.{s}"
        mapping[f"DEF-shin.{s}.001"] = f"LowerLeg.{s}"
        mapping[f"DEF-foot.{s}"] = f"Foot.{s}"
        mapping[f"DEF-toe.{s}"] = f"Toe.{s}"
    return mapping


RIGIFY_WEIGHT_MAP: dict[str, str] = _build_rigify_to_bodyfps_weight_map()


def _create_clay_material(name: str, base_color: tuple[float, float, float, float]) -> bpy.types.Material:
    """Create a strictly untextured matte clay Principled BSDF material."""
    mat = bpy.data.materials.new(name=name)
    if getattr(mat, "node_tree", None) is None:
        mat.use_nodes = True
    nt = mat.node_tree
    bsdf = None
    for node in list(nt.nodes):
        if node.type == "BSDF_PRINCIPLED":
            bsdf = node
        elif node.type != "OUTPUT_MATERIAL":
            nt.nodes.remove(node)
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.85
    if "IOR" in bsdf.inputs:
        bsdf.inputs["IOR"].default_value = 1.45
    return mat


def _assert_clean_manifold_and_symmetry(bm: bmesh.types.BMesh, mesh_name: str) -> None:
    """Assert closed 2-manifold topology, 1 connected island, positive volume, and X-symmetry."""
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    wire_edges = [e.index for e in bm.edges if e.is_wire]
    boundary_edges = [e.index for e in bm.edges if e.is_boundary]
    gt2_edges = [e.index for e in bm.edges if len(e.link_faces) > 2]
    zero_len_edges = [e.index for e in bm.edges if e.calc_length() < 1e-6]
    degen_faces = [f.index for f in bm.faces if f.calc_area() < 1e-9]
    loose_verts = [v.index for v in bm.verts if len(v.link_edges) == 0]

    assert not wire_edges, f"{mesh_name}: wire edges: {wire_edges[:8]}"
    assert not boundary_edges, f"{mesh_name}: boundary edges: {boundary_edges[:8]}"
    assert not gt2_edges, f"{mesh_name}: >2-face edges: {gt2_edges[:8]}"
    assert not zero_len_edges, f"{mesh_name}: zero-length edges: {zero_len_edges[:8]}"
    assert not degen_faces, f"{mesh_name}: degenerate faces: {degen_faces[:8]}"
    assert not loose_verts, f"{mesh_name}: loose verts: {loose_verts[:8]}"

    n_verts = len(bm.verts)
    adj: list[list[int]] = [[] for _ in range(n_verts)]
    for e in bm.edges:
        i0, i1 = e.verts[0].index, e.verts[1].index
        adj[i0].append(i1)
        adj[i1].append(i0)
    visited = [False] * n_verts
    islands = 0
    for start in range(n_verts):
        if visited[start]:
            continue
        islands += 1
        q: deque[int] = deque([start])
        visited[start] = True
        while q:
            cur = q.popleft()
            for nxt in adj[cur]:
                if not visited[nxt]:
                    visited[nxt] = True
                    q.append(nxt)
    assert islands == 1, f"{mesh_name}: expected 1 connected island, got {islands}"

    signed_vol = float(bm.calc_volume(signed=True))
    assert signed_vol > 0.0, f"{mesh_name}: expected positive signed volume, got {signed_vol}"

    coords = [v.co for v in bm.verts]
    kd = mathutils.kdtree.KDTree(len(coords))
    for i, co in enumerate(coords):
        kd.insert(co, i)
    kd.balance()
    max_sym_err = 0.0
    for p in coords:
        _, _, dist = kd.find(mathutils.Vector((-p.x, p.y, p.z)))
        if dist > max_sym_err:
            max_sym_err = float(dist)
    assert max_sym_err < 1e-4, f"{mesh_name}: X-mirror symmetry error {max_sym_err:.6f} m >= 1e-4 m"


def _unwrap_object_uvs(obj: bpy.types.Object) -> None:
    """Create finite [0, 1] UVMap coordinates on the target mesh object."""
    mesh = obj.data
    if "UVMap" not in mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    mesh.uv_layers.active = mesh.uv_layers["UVMap"]

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.012)
    bpy.ops.uv.pack_islands(margin=0.010)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")

    mesh.update()
    uv_layer = mesh.uv_layers["UVMap"]
    for uv_elem in uv_layer.data:
        u, v = float(uv_elem.uv.x), float(uv_elem.uv.y)
        assert math.isfinite(u) and math.isfinite(v), f"{obj.name}: non-finite UV ({u}, {v})"
        uv_elem.uv.x = min(1.0, max(0.0, u))
        uv_elem.uv.y = min(1.0, max(0.0, v))


def _mirror_bone_name(bname: str) -> str:
    if bname.endswith(".L"):
        return bname[:-2] + ".R"
    if bname.endswith(".R"):
        return bname[:-2] + ".L"
    return bname


def _extract_source_mesh_and_joints(
    src_mesh_obj: bpy.types.Object,
    rig_obj: bpy.types.Object,
) -> tuple[list[mathutils.Vector], list[tuple[int, ...]], list[dict[str, float]], dict[str, mathutils.Vector]]:
    """Apply Mirror modifier, transform to +Y-forward Z=0 space, and extract mapped weights & Rigify joints."""
    rig_obj.data.pose_position = "REST"
    for mod in list(src_mesh_obj.modifiers):
        if mod.type == "ARMATURE":
            src_mesh_obj.modifiers.remove(mod)

    bpy.ops.object.select_all(action="DESELECT")
    src_mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = src_mesh_obj

    for mod in list(src_mesh_obj.modifiers):
        if mod.type == "MIRROR":
            bpy.ops.object.modifier_apply(modifier=mod.name)

    if src_mesh_obj.data.has_custom_normals:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bpy.ops.object.mode_set(mode="OBJECT")

    me = src_mesh_obj.data
    vg_names = {vg.index: vg.name for vg in src_mesh_obj.vertex_groups}

    # Transform vertices: world space -> reflect Y -> -Y (facing +Y, keeping +X = .L and -X = .R)
    raw_world_pts = [src_mesh_obj.matrix_world @ v.co for v in me.vertices]
    min_z = min(float(p.z) for p in raw_world_pts)
    raw_height = max(float(p.z) for p in raw_world_pts) - min_z
    # Guard against float32(1.85) == 1.8500000238 > float64(1.85) boundary checks
    z_scale_guard = (1.84995 / raw_height) if (1.84995 < raw_height < 1.8505) else 1.0

    verts_co: list[mathutils.Vector] = []
    vert_weights: list[dict[str, float]] = []

    for v, pw in zip(me.vertices, raw_world_pts):
        x = 0.0 if abs(float(pw.x)) < 1e-4 else float(pw.x) * z_scale_guard
        y = -float(pw.y) * z_scale_guard
        z = max(0.0, (float(pw.z) - min_z) * z_scale_guard)
        if z < 5e-4:
            z = 0.0
        verts_co.append(mathutils.Vector((x, y, z)))

        mapped: dict[str, float] = {}
        for g in v.groups:
            if g.weight <= 1e-6:
                continue
            src_gname = vg_names.get(g.group, "")
            dst_bname = RIGIFY_WEIGHT_MAP.get(src_gname)
            if dst_bname is not None:
                mapped[dst_bname] = mapped.get(dst_bname, 0.0) + float(g.weight)

        if not mapped:
            mapped["Hips"] = 1.0

        tot = sum(mapped.values())
        vert_weights.append({k: val / tot for k, val in mapped.items() if val / tot > 1e-5})

    # Enforce exact X-mirror coordinate and weight symmetry across all vertices
    kd = mathutils.kdtree.KDTree(len(verts_co))
    for idx, co in enumerate(verts_co):
        kd.insert(co, idx)
    kd.balance()

    visited_sym = [False] * len(verts_co)
    for idx, co in enumerate(verts_co):
        if visited_sym[idx]:
            continue
        if abs(co.x) < 1e-4:
            verts_co[idx].x = 0.0
            w_mid = vert_weights[idx]
            sym_mid: dict[str, float] = {}
            for bn, wv in w_mid.items():
                mbn = _mirror_bone_name(bn)
                sym_mid[bn] = sym_mid.get(bn, 0.0) + 0.5 * wv
                sym_mid[mbn] = sym_mid.get(mbn, 0.0) + 0.5 * wv
            tot_m = sum(sym_mid.values())
            vert_weights[idx] = {k: v / tot_m for k, v in sym_mid.items()}
            visited_sym[idx] = True
        elif co.x > 0.0:
            _, m_idx, dist = kd.find(mathutils.Vector((-co.x, co.y, co.z)))
            assert m_idx != idx and dist < 1e-3, f"Mirror vertex mismatch at {co} (dist={dist})"
            m_co = verts_co[m_idx]
            ax = 0.5 * (co.x - m_co.x)
            ay = 0.5 * (co.y + m_co.y)
            az = 0.5 * (co.z + m_co.z)
            verts_co[idx] = mathutils.Vector((ax, ay, az))
            verts_co[m_idx] = mathutils.Vector((-ax, ay, az))

            # Average +X and mirrored -X weights so .L and .R deform identically
            w_pos = vert_weights[idx]
            w_neg = vert_weights[m_idx]
            avg_pos: dict[str, float] = {}
            for bn, wv in w_pos.items():
                avg_pos[bn] = avg_pos.get(bn, 0.0) + 0.5 * wv
            for bn, wv in w_neg.items():
                mbn = _mirror_bone_name(bn)
                avg_pos[mbn] = avg_pos.get(mbn, 0.0) + 0.5 * wv
            tot_p = sum(avg_pos.values())
            clean_pos = {k: v / tot_p for k, v in avg_pos.items() if v / tot_p > 1e-5}
            tot_cp = sum(clean_pos.values())
            clean_pos = {k: v / tot_cp for k, v in clean_pos.items()}
            vert_weights[idx] = clean_pos
            vert_weights[m_idx] = {_mirror_bone_name(k): v for k, v in clean_pos.items()}
            visited_sym[idx] = True
            visited_sym[m_idx] = True

    # Reverse polygon loop order to match Y -> -Y reflection (preserves outward normals)
    faces_reversed: list[tuple[int, ...]] = [tuple(reversed(poly.vertices)) for poly in me.polygons]

    # Extract transformed Rigify DEF-* joint endpoints
    def _b_pt(bname: str, tail: bool = False) -> mathutils.Vector:
        bone = rig_obj.data.bones[bname]
        pt = rig_obj.matrix_world @ (bone.tail_local if tail else bone.head_local)
        return mathutils.Vector((float(pt.x) * z_scale_guard, -float(pt.y) * z_scale_guard, (float(pt.z) - min_z) * z_scale_guard))

    def _mid_pt(pt: mathutils.Vector) -> mathutils.Vector:
        return mathutils.Vector((0.0, pt.y, pt.z))

    crown_z = max(p.z for p in verts_co)
    joints: dict[str, mathutils.Vector] = {
        "Hips_head": _mid_pt(_b_pt("DEF-spine", False)),
        "Hips_tail": _mid_pt(_b_pt("DEF-spine", True)),
        "Spine_head": _mid_pt(_b_pt("DEF-spine.001", False)),
        "Spine_tail": _mid_pt(_b_pt("DEF-spine.002", True)),
        "Chest_head": _mid_pt(_b_pt("DEF-spine.003", False)),
        "Chest_tail": _mid_pt(_b_pt("DEF-spine.003", True)),
        "Neck_head": _mid_pt(_b_pt("DEF-spine.004", False)),
        "Neck_tail": _mid_pt(_b_pt("DEF-spine.005", True)),
        "Head_head": _mid_pt(_b_pt("DEF-spine.006", False)),
        "Head_tail": mathutils.Vector((0.0, _b_pt("DEF-spine.006", True).y, crown_z)),
        "Shoulder.L_head": _b_pt("DEF-shoulder.L", False),
        "Shoulder.L_tail": _b_pt("DEF-shoulder.L", True),
        "UpperArm.L_head": _b_pt("DEF-upper_arm.L", False),
        "UpperArm.L_tail": _b_pt("DEF-forearm.L", False),
        "LowerArm.L_head": _b_pt("DEF-forearm.L", False),
        "LowerArm.L_tail": _b_pt("DEF-hand.L", False),
        "Hand.L_head": _b_pt("DEF-hand.L", False),
        "Hand.L_tail": _b_pt("DEF-hand.L", True),
        "UpperLeg.L_head": _b_pt("DEF-thigh.L", False),
        "UpperLeg.L_tail": _b_pt("DEF-shin.L", False),
        "LowerLeg.L_head": _b_pt("DEF-shin.L", False),
        "LowerLeg.L_tail": _b_pt("DEF-foot.L", False),
        "Foot.L_head": _b_pt("DEF-foot.L", False),
        "Foot.L_tail": _b_pt("DEF-toe.L", False),
        "Toe.L_head": _b_pt("DEF-toe.L", False),
        "Toe.L_tail": _b_pt("DEF-toe.L", True),
    }

    for rig_f, dst_f in (
        ("thumb", "Thumb"),
        ("f_index", "Index"),
        ("f_middle", "Middle"),
        ("f_ring", "Ring"),
        ("f_pinky", "Pinky"),
    ):
        joints[f"{dst_f}.L_head"] = _b_pt(f"DEF-{rig_f}.01.L", False)
        joints[f"{dst_f}.L_tail"] = _b_pt(f"DEF-{rig_f}.01.L", True)
        joints[f"{dst_f}2.L_head"] = _b_pt(f"DEF-{rig_f}.02.L", False)
        joints[f"{dst_f}2.L_tail"] = _b_pt(f"DEF-{rig_f}.02.L", True)
        joints[f"{dst_f}3.L_head"] = _b_pt(f"DEF-{rig_f}.03.L", False)
        joints[f"{dst_f}3.L_tail"] = _b_pt(f"DEF-{rig_f}.03.L", True)

    return verts_co, faces_reversed, vert_weights, joints


def _find_20_vert_collar_partition(
    verts_co: list[mathutils.Vector],
    faces: list[tuple[int, ...]],
    target_head_faces: int,
) -> tuple[list[int], set[int]]:
    """Locate the 20-vertex closed neck loop ordered CCW from +Y front and return (ring20, head_face_indices)."""
    bm = bmesh.new()
    for co in verts_co:
        bm.verts.new(co)
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    for f_idxs in faces:
        bm.faces.new([bm.verts[i] for i in f_idxs])
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    bm.faces.index_update()

    max_z = max(v.co.z for v in bm.verts)
    crown = max(bm.verts, key=lambda v: v.co.z)
    mid_verts = sorted(
        [v for v in bm.verts if abs(v.co.x) < 1e-4 and v.co.z >= max_z * 0.78],
        key=lambda v: v.co.z,
    )

    best_loop: list[int] | None = None
    best_hfaces: set[int] | None = None
    best_diff = 999999

    for mv in mid_verts:
        for start_e in mv.link_edges:
            ov = start_e.other_vert(mv)
            if ov.co.x <= 1e-4:
                continue
            loop_verts = [mv, ov]
            loop_verts_set = {mv, ov}
            loop_edges = [start_e]
            cur_e, cur_v = start_e, ov
            ok = True
            for _ in range(32):
                if len(cur_v.link_edges) != 4:
                    ok = False
                    break
                adj = set(cur_e.link_faces)
                opp = [e for e in cur_v.link_edges if e != cur_e and len(set(e.link_faces) & adj) == 0]
                if len(opp) != 1:
                    ok = False
                    break
                cur_e = opp[0]
                cur_v = cur_e.other_vert(cur_v)
                loop_edges.append(cur_e)
                if cur_v == mv:
                    break
                if cur_v in loop_verts_set:
                    ok = False
                    break
                loop_verts.append(cur_v)
                loop_verts_set.add(cur_v)
            else:
                ok = False

            if ok and cur_v == mv and len(loop_verts) == 20:
                xs_loop = [v.co.x for v in loop_verts]
                if max(xs_loop) - min(xs_loop) > 0.16:
                    continue
                eset = set(loop_edges)
                hfaces_bm: set[bmesh.types.BMFace] = set()
                q = list(crown.link_faces)
                while q:
                    f = q.pop()
                    if f in hfaces_bm:
                        continue
                    hfaces_bm.add(f)
                    for e in f.edges:
                        if e in eset:
                            continue
                        for nf in e.link_faces:
                            if nf not in hfaces_bm:
                                q.append(nf)
                if len(hfaces_bm) < len(bm.faces) // 2:
                    diff = abs(len(hfaces_bm) - target_head_faces)
                    if diff < best_diff:
                        best_diff = diff
                        # Ensure CCW order around +Z when viewed from +Z:
                        # signed XY area > 0 means CCW
                        area2 = 0.0
                        n_lv = len(loop_verts)
                        for k in range(n_lv):
                            p0 = loop_verts[k].co
                            p1 = loop_verts[(k + 1) % n_lv].co
                            area2 += p0.x * p1.y - p1.x * p0.y
                        ordered = list(loop_verts) if area2 > 0.0 else [loop_verts[0]] + list(reversed(loop_verts[1:]))
                        best_loop = [v.index for v in ordered]
                        best_hfaces = {f.index for f in hfaces_bm}

    bm.free()
    assert best_loop is not None and best_hfaces is not None, "Failed to locate 20-vertex closed neck collar loop"
    return best_loop, best_hfaces


def _build_split_mesh_object(
    mesh_name: str,
    verts_co: list[mathutils.Vector],
    selected_faces: list[tuple[int, ...]],
    vert_weights: list[dict[str, float]],
    ring20_global: list[int],
    cap_z_offset: float,
    reverse_cap: bool,
    head_only_weights: bool,
    mat: bpy.types.Material,
    arm_obj: bpy.types.Object,
) -> bpy.types.Object:
    """Build a watertight HeadMesh or BodyMesh capped with 10 symmetric pure quads across the 20-vert collar."""
    used_old_indices: list[int] = sorted(
        set(ring20_global) | {vi for f in selected_faces for vi in f}
    )
    old_to_new: dict[int, int] = {old_i: new_i for new_i, old_i in enumerate(used_old_indices)}

    bm = bmesh.new()
    new_weights: list[dict[str, float]] = []
    collar_set_global = set(ring20_global)
    collar_shared_weight = {"Head": 0.75, "Neck": 0.25}

    for old_i in used_old_indices:
        bm.verts.new(verts_co[old_i])
        if old_i in collar_set_global:
            new_weights.append(dict(collar_shared_weight))
        elif head_only_weights:
            src_w = vert_weights[old_i]
            hw = src_w.get("Head", 0.0)
            nw = src_w.get("Neck", 0.0)
            if hw + nw > 1e-4:
                new_weights.append({"Head": hw / (hw + nw), "Neck": nw / (hw + nw)})
            else:
                new_weights.append({"Head": 1.0})
        else:
            new_weights.append(dict(vert_weights[old_i]))

    bm.verts.ensure_lookup_table()
    for f_idxs in selected_faces:
        bm.faces.new([bm.verts[old_to_new[vi]] for vi in f_idxs])

    ring_bm = [bm.verts[old_to_new[vi]] for vi in ring20_global]
    avg_y = sum(v.co.y for v in ring_bm) / len(ring_bm)
    avg_z = sum(v.co.z for v in ring_bm) / len(ring_bm)

    c_vert = bm.verts.new(mathutils.Vector((0.0, avg_y, avg_z + cap_z_offset)))
    new_weights.append(dict(collar_shared_weight))
    bm.verts.ensure_lookup_table()

    # Cap closed CCW ring symmetrically around X=0 midline apex c_vert
    n_ring = len(ring_bm)
    for k in range(n_ring):
        v0 = ring_bm[k]
        v1 = ring_bm[(k + 1) % n_ring]
        if reverse_cap:
            bm.faces.new((v0, c_vert, v1))
        else:
            bm.faces.new((v0, v1, c_vert))

    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    _assert_clean_manifold_and_symmetry(bm, mesh_name)

    bm.verts.ensure_lookup_table()
    bm.verts.index_update()

    # Gently diffuse steep joint-boundary weight steps across non-collar body edges
    # and clamp to top-4 bone influences (glTF 2.0 JOINTS_0 limit) with exact sum=1.0
    if not head_only_weights:
        collar_new_indices = {old_to_new[vi] for vi in ring20_global} | {c_vert.index}
        adj_verts: list[list[int]] = [[] for _ in range(len(bm.verts))]
        for e in bm.edges:
            a_i, b_i = e.verts[0].index, e.verts[1].index
            adj_verts[a_i].append(b_i)
            adj_verts[b_i].append(a_i)
        smoothed: list[dict[str, float]] = []
        alpha = 0.22
        for vi, cur_w in enumerate(new_weights):
            if vi in collar_new_indices or not adj_verts[vi]:
                smoothed.append(dict(cur_w))
                continue
            nbrs = adj_verts[vi]
            acc: dict[str, float] = {k: (1.0 - alpha) * v for k, v in cur_w.items()}
            share = alpha / len(nbrs)
            for ni in nbrs:
                for k, v in new_weights[ni].items():
                    acc[k] = acc.get(k, 0.0) + share * v
            smoothed.append(acc)
        new_weights = smoothed

    clamped_weights: list[dict[str, float]] = []
    for w_dict in new_weights:
        top4 = sorted(w_dict.items(), key=lambda kv: kv[1], reverse=True)[:4]
        top4 = [(k, v) for k, v in top4 if v > 1e-4]
        tot4 = sum(v for _, v in top4)
        clamped_weights.append({k: v / tot4 for k, v in top4})
    new_weights = clamped_weights

    mesh = bpy.data.meshes.new(mesh_name)
    bm.to_mesh(mesh)
    bm.free()

    invalid_fixed = mesh.validate(verbose=True)
    assert not invalid_fixed, f"{mesh_name} failed Blender mesh.validate()"
    for poly in mesh.polygons:
        poly.use_smooth = False

    obj = bpy.data.objects.new(mesh_name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    obj.parent = arm_obj
    _unwrap_object_uvs(obj)

    arm_mod = obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True

    vgroups = {bname: obj.vertex_groups.new(name=bname) for bname in ALL_DEFORM_BONES}
    for v_idx, w_dict in enumerate(new_weights):
        tot = sum(w_dict.values())
        assert tot > 1e-6, f"{mesh_name}: unweighted vertex {v_idx}"
        for bname, wval in w_dict.items():
            norm_w = wval / tot
            if norm_w > 1e-5:
                vgroups[bname].add([v_idx], norm_w, "REPLACE")

    return obj


def _build_armature(joints: dict[str, mathutils.Vector]) -> bpy.types.Object:
    """Create the symmetric 51-bone BodyFPS deform Armature aligned to the character's Rigify joints."""
    arm_data = bpy.data.armatures.new(name="Armature")
    arm_obj = bpy.data.objects.new(name="Armature", object_data=arm_data)
    bpy.context.collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_data.edit_bones

    def _add_bone(
        name: str,
        head: mathutils.Vector,
        tail: mathutils.Vector,
        parent_name: str | None,
        connect: bool,
        roll_target: mathutils.Vector,
    ) -> None:
        eb = ebones.new(name)
        eb.head = head.copy()
        eb.tail = tail.copy()
        eb.use_deform = True
        if parent_name is not None:
            eb.parent = ebones[parent_name]
            eb.use_connect = connect
        eb.align_roll(roll_target)

    neg_y = mathutils.Vector((0.0, -1.0, 0.0))
    pos_z = mathutils.Vector((0.0, 0.0, 1.0))

    # Axial chain (5 bones)
    _add_bone("Hips", joints["Hips_head"], joints["Hips_tail"], None, False, neg_y)
    _add_bone("Spine", joints["Hips_tail"], joints["Spine_tail"], "Hips", True, neg_y)
    _add_bone("Chest", joints["Spine_tail"], joints["Chest_tail"], "Spine", True, neg_y)
    _add_bone("Neck", joints["Chest_tail"], joints["Neck_tail"], "Chest", True, neg_y)
    _add_bone("Head", joints["Neck_tail"], joints["Head_tail"], "Neck", True, neg_y)

    # Compute dorsal hand plane normal on .L so rx < 0 curls fingers cleanly into the palm
    wrist_l = joints["Hand.L_head"]
    idx_l = joints["Index.L_head"]
    pnk_l = joints["Pinky.L_head"]
    mid_l = joints["Middle.L_head"]
    hand_fwd_across_l = (idx_l - pnk_l).normalized()  # points toward +Y thumb/index edge
    hand_out_l = (mid_l - wrist_l).normalized()
    # hand_out_l (~ +X, -Z) cross hand_fwd_across_l (~ +Y) -> (+Z, 0, +X) dorsal normal!
    dorsal_l = hand_out_l.cross(hand_fwd_across_l).normalized()
    if dorsal_l.z < 0.0:
        dorsal_l = -dorsal_l

    # Thumb roll vector: curling rx < 0 bends thumb toward palm/index (-dorsal_l - hand_fwd_across_l)
    thumb_dorsal_l = (dorsal_l * 0.55 + hand_fwd_across_l * 0.83).normalized()

    for s, sgn in (("L", 1.0), ("R", -1.0)):
        def _mir(v: mathutils.Vector) -> mathutils.Vector:
            return mathutils.Vector((sgn * v.x, v.y, v.z))

        dorsal_s = _mir(dorsal_l).normalized()
        thumb_roll_s = _mir(thumb_dorsal_l).normalized()

        _add_bone(f"Shoulder.{s}", _mir(joints["Shoulder.L_head"]), _mir(joints["Shoulder.L_tail"]), "Chest", False, neg_y)
        _add_bone(f"UpperArm.{s}", _mir(joints["UpperArm.L_head"]), _mir(joints["UpperArm.L_tail"]), f"Shoulder.{s}", False, neg_y)
        _add_bone(f"LowerArm.{s}", _mir(joints["LowerArm.L_head"]), _mir(joints["LowerArm.L_tail"]), f"UpperArm.{s}", True, neg_y)
        _add_bone(f"Hand.{s}", _mir(joints["Hand.L_head"]), _mir(joints["Hand.L_tail"]), f"LowerArm.{s}", True, dorsal_s)

        for fname in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            roll_vec = thumb_roll_s if fname == "Thumb" else dorsal_s
            _add_bone(f"{fname}.{s}", _mir(joints[f"{fname}.L_head"]), _mir(joints[f"{fname}.L_tail"]), f"Hand.{s}", False, roll_vec)
            _add_bone(f"{fname}2.{s}", _mir(joints[f"{fname}2.L_head"]), _mir(joints[f"{fname}2.L_tail"]), f"{fname}.{s}", True, roll_vec)
            _add_bone(f"{fname}3.{s}", _mir(joints[f"{fname}3.L_head"]), _mir(joints[f"{fname}3.L_tail"]), f"{fname}2.{s}", True, roll_vec)

        _add_bone(f"UpperLeg.{s}", _mir(joints["UpperLeg.L_head"]), _mir(joints["UpperLeg.L_tail"]), "Hips", False, neg_y)
        _add_bone(f"LowerLeg.{s}", _mir(joints["LowerLeg.L_head"]), _mir(joints["LowerLeg.L_tail"]), f"UpperLeg.{s}", True, neg_y)
        _add_bone(f"Foot.{s}", _mir(joints["Foot.L_head"]), _mir(joints["Foot.L_tail"]), f"LowerLeg.{s}", True, pos_z)
        _add_bone(f"Toe.{s}", _mir(joints["Toe.L_head"]), _mir(joints["Toe.L_tail"]), f"Foot.{s}", True, pos_z)

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_data.pose_position = "POSE"
    return arm_obj


def _reset_pose(arm_obj: bpy.types.Object) -> None:
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def _set_rot_deg(arm_obj: bpy.types.Object, bone_name: str, rx: float, ry: float, rz: float, frame: int) -> None:
    pb = arm_obj.pose.bones[bone_name]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))
    pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def _set_loc(arm_obj: bpy.types.Object, bone_name: str, x: float, y: float, z: float, frame: int) -> None:
    pb = arm_obj.pose.bones[bone_name]
    pb.location = (x, y, z)
    pb.keyframe_insert(data_path="location", frame=frame)


def _pose_relaxed_fingers(arm_obj: bpy.types.Object, curl_scale: float, frame: int) -> None:
    """Apply natural progressive 3-phalanx finger curl across both hands."""
    finger_specs = (
        ("Thumb", -7.0, -9.0, -6.0),
        ("Index", -10.0, -14.0, -8.0),
        ("Middle", -13.0, -17.0, -10.0),
        ("Ring", -16.0, -20.0, -12.0),
        ("Pinky", -19.0, -22.0, -14.0),
    )
    for s in ("L", "R"):
        for fname, c1, c2, c3 in finger_specs:
            _set_rot_deg(arm_obj, f"{fname}.{s}", c1 * curl_scale, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"{fname}2.{s}", c2 * curl_scale, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"{fname}3.{s}", c3 * curl_scale, 0.0, 0.0, frame)


def _eval_min_world_z(body_obj: bpy.types.Object) -> float:
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = body_obj.evaluated_get(deps)
    eval_mesh = eval_obj.to_mesh()
    try:
        return min(float((body_obj.matrix_world @ v.co).z) for v in eval_mesh.vertices)
    finally:
        eval_obj.to_mesh_clear()


def _ground_action_frames(
    arm_obj: bpy.types.Object,
    body_obj: bpy.types.Object,
    hips_inv: mathutils.Matrix,
    keyed_frames: list[int],
    allow_airborne_Lift: bool = False,
) -> float:
    """Adjust Hips Z across frames so deformed soles never penetrate Z < 0, and return worst min_z."""
    start_f = keyed_frames[0]
    end_f = keyed_frames[-1]

    # First pass: ground all primary keyed frames
    for idx, frame in enumerate(keyed_frames):
        if idx == len(keyed_frames) - 1 and len(keyed_frames) > 1:
            continue
        bpy.context.scene.frame_set(frame)
        cur_min_z = _eval_min_world_z(body_obj)
        if cur_min_z < 0.0005 or not allow_airborne_Lift:
            dz = -cur_min_z + 0.0005
            cur_loc = arm_obj.pose.bones["Hips"].location.copy()
            new_loc = cur_loc + (hips_inv @ mathutils.Vector((0.0, 0.0, dz)))
            _set_loc(arm_obj, "Hips", float(new_loc.x), float(new_loc.y), float(new_loc.z), frame)

    if len(keyed_frames) > 1:
        bpy.context.scene.frame_set(start_f)
        bpy.context.view_layer.update()
        loc0 = arm_obj.pose.bones["Hips"].location.copy()
        bpy.context.scene.frame_set(end_f)
        _set_loc(arm_obj, "Hips", float(loc0.x), float(loc0.y), float(loc0.z), end_f)

    # Second pass: eliminate any intermediate Bezier interpolation dip below Z=0
    for f in range(start_f + 1, end_f):
        bpy.context.scene.frame_set(f)
        cur_min_z = _eval_min_world_z(body_obj)
        if cur_min_z < 0.0:
            dz = -cur_min_z + 0.0005
            cur_loc = arm_obj.pose.bones["Hips"].location.copy()
            new_loc = cur_loc + (hips_inv @ mathutils.Vector((0.0, 0.0, dz)))
            _set_loc(arm_obj, "Hips", float(new_loc.x), float(new_loc.y), float(new_loc.z), f)

    worst_min_z = 999.0
    for f in range(start_f, end_f + 1):
        bpy.context.scene.frame_set(f)
        fz = _eval_min_world_z(body_obj)
        if fz < worst_min_z:
            worst_min_z = fz
    return worst_min_z


def _eval_body_clearance(
    body_obj: bpy.types.Object,
    cam_pt: mathutils.Vector,
) -> tuple[float, float, float]:
    """Return (min_z, max_z, min_cam_dist) across all deformed BodyMesh vertices."""
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = body_obj.evaluated_get(deps)
    eval_mesh = eval_obj.to_mesh()
    try:
        min_z = 999.0
        max_z = -999.0
        min_dist = 999.0
        mw = body_obj.matrix_world
        for v in eval_mesh.vertices:
            pw = mw @ v.co
            pz = float(pw.z)
            if pz < min_z:
                min_z = pz
            if pz > max_z:
                max_z = pz
            d = float((pw - cam_pt).length)
            if d < min_dist:
                min_dist = d
        return min_z, max_z, min_dist
    finally:
        eval_obj.to_mesh_clear()


def _build_animations(arm_obj: bpy.types.Object, body_obj: bpy.types.Object) -> None:
    """Author smooth, grounded animations (Idle, Walk, WalkBack, StrafeLeft, StrafeRight, Run, CrouchIdle, CrouchWalk, Jump)."""
    arm_obj.animation_data_create()
    hips_inv = arm_obj.data.bones["Hips"].matrix_local.to_3x3().inverted()
    rest_hips_z = float(arm_obj.data.bones["Hips"].head_local.z)
    rest_head_z = float(arm_obj.data.bones["Head"].tail_local.z)
    is_male_rig = rest_head_z >= 1.78
    standing_eye_z = 1.72 if is_male_rig else 1.57
    sprint_eye_z = standing_eye_z - 0.015
    crouch_eye_z = 1.14 if is_male_rig else 1.02
    standing_cam_pt = mathutils.Vector((0.0, 0.10, standing_eye_z))
    sprint_cam_pt = mathutils.Vector((0.0, 0.12, sprint_eye_z))
    crouch_cam_pt = mathutils.Vector((0.0, 0.14, crouch_eye_z))

    # Compute rest A-pose angle of UpperArm.L below horizontal so both Female (~51.7 deg)
    # and Male (~40.9 deg) lower their arms to the exact same ~13 deg comfortable hang beside the torso
    ua_bone = arm_obj.data.bones["UpperArm.L"]
    ua_vec = ua_bone.tail_local - ua_bone.head_local
    rest_drop_deg = math.degrees(math.atan2(max(1e-4, -float(ua_vec.z)), max(1e-4, float(ua_vec.x))))
    arm_adduct_deg = max(14.0, min(34.0, 77.0 - rest_drop_deg))
    rest_hand_l_y = float(arm_obj.data.bones["Hand.L"].tail_local.y)

    actions_created: list[bpy.types.Action] = []

    def _begin_action(name: str) -> bpy.types.Action:
        act = bpy.data.actions.new(name=name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        actions_created.append(act)
        return act

    # ---- 1. Idle (frames 0..48, 2.0s breathing & relaxed contrapposto loop) ----
    _begin_action("Idle")
    idle_frames = list(range(0, 49, 4))
    for frame in idle_frames:
        phi = 2.0 * math.pi * (frame / 48.0)
        breath = 0.5 * (1.0 - math.cos(phi))  # 0 -> 1 -> 0
        sway = math.sin(phi)                  # -1 .. +1
        _reset_pose(arm_obj)

        h_loc = hips_inv @ mathutils.Vector((0.003 * sway, 0.0, 0.0))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)
        _set_rot_deg(arm_obj, "Hips", 0.0, 0.6 * sway, 0.8 * sway, frame)
        _set_rot_deg(arm_obj, "Spine", 1.0 - 0.8 * breath, -0.4 * sway, -0.5 * sway, frame)
        _set_rot_deg(arm_obj, "Chest", -1.8 * breath, -0.4 * sway, -0.3 * sway, frame)
        _set_rot_deg(arm_obj, "Neck", 0.9 * breath, 0.3 * sway, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 0.4 * breath, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -1.5 - 0.6 * breath, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 1.5 + 0.6 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", -5.0 + 0.6 * sway, 8.0, -arm_adduct_deg - 0.8 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", -5.0 - 0.6 * sway, -8.0, arm_adduct_deg + 0.8 * breath, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -24.0 - 1.2 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -24.0 - 1.2 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", -3.0 + 1.0 * breath, -6.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", -3.0 + 1.0 * breath, 6.0, 0.0, frame)

        # Soft natural knee poise with planted feet
        _set_rot_deg(arm_obj, "UpperLeg.L", -1.5, 0.0, max(0.0, 0.6 * sway), frame)
        _set_rot_deg(arm_obj, "LowerLeg.L", 3.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.L", -1.5, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.L", 0.0, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.R", -1.5, 0.0, min(0.0, 0.6 * sway), frame)
        _set_rot_deg(arm_obj, "LowerLeg.R", 3.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.R", -1.5, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.R", 0.0, 0.0, 0.0, frame)

        _pose_relaxed_fingers(arm_obj, 0.92 + 0.10 * breath, frame)

    idle_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, idle_frames, allow_airborne_Lift=False)
    assert idle_min_z >= -0.005, f"Idle ground penetration: min_z={idle_min_z:.5f}"
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    idle_hand_y = float(arm_obj.pose.bones["Hand.L"].tail.y)
    assert idle_hand_y > rest_hand_l_y + 0.03, (
        f"Expected Idle Hand.L tail forward of rest ({rest_hand_l_y:.3f}), got {idle_hand_y:.3f}"
    )

    # ---- 2. Walk (frames 0..24, 1.0s smooth harmonic forward walk cycle) ----
    _begin_action("Walk")
    walk_frames = list(range(0, 25, 2))
    for frame in walk_frames:
        phi = 2.0 * math.pi * (frame / 24.0)
        phi_r = phi + math.pi
        _reset_pose(arm_obj)

        lat_x = 0.010 * math.sin(phi)
        bob_z = -0.008 * math.cos(2.0 * phi)
        h_loc = hips_inv @ mathutils.Vector((lat_x, 0.0, bob_z))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)

        hip_yaw = 4.5 * math.cos(phi)
        hip_roll = 2.5 * math.sin(phi)
        _set_rot_deg(arm_obj, "Hips", 0.0, hip_yaw, hip_roll, frame)
        _set_rot_deg(arm_obj, "Spine", -1.8, -hip_yaw * 0.45, -hip_roll * 0.5, frame)
        _set_rot_deg(arm_obj, "Chest", -1.5, -hip_yaw * 0.65, -hip_roll * 0.5, frame)
        _set_rot_deg(arm_obj, "Neck", 1.6, hip_yaw * 0.35, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 1.4, hip_yaw * 0.25, 0.0, frame)

        def _leg_forward_gait(p: float) -> tuple[float, float, float, float]:
            # p=0: heel strike (thigh forward -21 deg, slight knee 7 deg, dorsiflexed foot -8 deg)
            # p=pi/2: mid-stance -> p=pi: toe-off (thigh back +17 deg, knee 18 deg, plantar +14 deg, toe +14 deg)
            # p=3pi/2: mid-swing clearance (thigh 0 deg, knee Peak +42 deg, foot +18 deg)
            ul = -19.0 * math.cos(p) - 2.0
            swing_bell = max(0.0, -math.sin(p))
            stance_yield = max(0.0, math.sin(p))
            ll = 7.0 + 35.0 * (swing_bell ** 1.35) + 7.0 * stance_yield
            ft = -6.0 * math.cos(p) + 16.0 * swing_bell
            to = 14.0 * max(0.0, -math.cos(p))
            return ul, ll, ft, to

        ul_l, ll_l, ft_l, to_l = _leg_forward_gait(phi)
        ul_r, ll_r, ft_r, to_r = _leg_forward_gait(phi_r)
        _set_rot_deg(arm_obj, "UpperLeg.L", ul_l, 0.0, 0.8, frame)
        _set_rot_deg(arm_obj, "LowerLeg.L", ll_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.L", ft_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.L", to_l, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.R", ul_r, 0.0, -0.8, frame)
        _set_rot_deg(arm_obj, "LowerLeg.R", ll_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.R", ft_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.R", to_r, 0.0, 0.0, frame)

        # Opposing arm pendulum with 12% forearm/wrist phase lag
        # Note: rx < 0 swings upper/lower arm FORWARD (+Y); rx > 0 swings BACKWARD (-Y)
        arm_lag = 0.24 * math.pi
        ua_l_rx = 20.0 * math.cos(phi) - 2.0
        ua_r_rx = 20.0 * math.cos(phi_r) - 2.0
        la_l_rx = -20.0 - 11.0 * max(0.0, -math.cos(phi - arm_lag))
        la_r_rx = -20.0 - 11.0 * max(0.0, -math.cos(phi_r - arm_lag))

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, -2.5 * math.cos(phi), -1.8, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 2.5 * math.cos(phi_r), 1.8, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", ua_l_rx, 7.0, -arm_adduct_deg + 1.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", ua_r_rx, -7.0, arm_adduct_deg - 1.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", la_l_rx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", la_r_rx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", 5.0 * math.cos(phi - arm_lag), -6.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", 5.0 * math.cos(phi_r - arm_lag), 6.0, 0.0, frame)

        _pose_relaxed_fingers(arm_obj, 1.0 + 0.08 * math.sin(phi), frame)

    walk_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, walk_frames, allow_airborne_Lift=True)
    assert walk_min_z >= -0.005, f"Walk ground penetration: min_z={walk_min_z:.5f}"

    hand_l_ys: list[float] = []
    for f in range(25):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        hand_l_ys.append(float(arm_obj.pose.bones["Hand.L"].tail.y))
    assert max(hand_l_ys) - min(hand_l_ys) > 0.12, (
        f"Expected natural Walk Hand.L swing range > 0.12m, got [{min(hand_l_ys):.3f}, {max(hand_l_ys):.3f}]"
    )

    # ---- 3. WalkBack (frames 0..24, 1.0s backward retro-gait cycle) ----
    _begin_action("WalkBack")
    for frame in walk_frames:
        # Reverse phase traversal for backward stepping
        phi = -2.0 * math.pi * (frame / 24.0)
        phi_r = phi + math.pi
        _reset_pose(arm_obj)

        h_loc = hips_inv @ mathutils.Vector((0.008 * math.sin(phi), 0.0, -0.006 * math.cos(2.0 * phi)))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)

        hip_yaw = 3.5 * math.cos(phi)
        _set_rot_deg(arm_obj, "Hips", 0.0, hip_yaw, 2.0 * math.sin(phi), frame)
        _set_rot_deg(arm_obj, "Spine", -2.8, -hip_yaw * 0.45, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", -2.2, -hip_yaw * 0.55, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", 2.5, hip_yaw * 0.3, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 2.0, hip_yaw * 0.2, 0.0, frame)

        for s, p, lat_s in (("L", phi, 0.8), ("R", phi_r, -0.8)):
            swing = max(0.0, -math.sin(p))
            ul = -15.0 * math.cos(p) + 1.0
            ll = 9.0 + 32.0 * (swing ** 1.3)
            ft = 4.0 * math.cos(p) + 12.0 * swing
            _set_rot_deg(arm_obj, f"UpperLeg.{s}", ul, 0.0, lat_s, frame)
            _set_rot_deg(arm_obj, f"LowerLeg.{s}", ll, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Foot.{s}", ft, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Toe.{s}", 8.0 * swing, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -1.8, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 1.8, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", 14.0 * math.cos(phi) - 4.0, 8.0, -arm_adduct_deg + 1.5, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", 14.0 * math.cos(phi_r) - 4.0, -8.0, arm_adduct_deg - 1.5, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -24.0 - 7.0 * max(0.0, -math.cos(phi)), 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -24.0 - 7.0 * max(0.0, -math.cos(phi_r)), 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", -2.0, -6.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", -2.0, 6.0, 0.0, frame)
        _pose_relaxed_fingers(arm_obj, 1.0, frame)

    wb_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, walk_frames, allow_airborne_Lift=True)
    assert wb_min_z >= -0.005, f"WalkBack ground penetration: min_z={wb_min_z:.5f}"

    # ---- 4 & 5. StrafeLeft & StrafeRight (frames 0..24, 1.0s lateral sidestep loops) ----
    for action_name, dir_sign in (("StrafeLeft", 1.0), ("StrafeRight", -1.0)):
        _begin_action(action_name)
        for frame in walk_frames:
            phi = 2.0 * math.pi * (frame / 24.0)
            lead_phase = phi if dir_sign > 0.0 else (phi + math.pi)
            trail_phase = lead_phase + math.pi
            _reset_pose(arm_obj)

            h_loc = hips_inv @ mathutils.Vector((0.014 * dir_sign * math.sin(phi), 0.0, -0.007 * math.cos(2.0 * phi)))
            _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)
            hip_roll = 3.0 * dir_sign * math.sin(phi)
            _set_rot_deg(arm_obj, "Hips", 0.0, 0.0, hip_roll, frame)
            _set_rot_deg(arm_obj, "Spine", -1.5, 0.0, -hip_roll * 0.55, frame)
            _set_rot_deg(arm_obj, "Chest", -1.2, 0.0, -hip_roll * 0.55, frame)
            _set_rot_deg(arm_obj, "Neck", 1.4, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, "Head", 1.2, 0.0, 0.0, frame)

            # Strict outward-only abduction (rz >= 0 on .L, rz <= 0 on .R) prevents shin crossing
            l_abduct = 2.0 + 11.0 * max(0.0, math.sin(lead_phase))
            r_abduct = -(2.0 + 11.0 * max(0.0, math.sin(trail_phase)))
            l_lift = max(0.0, math.sin(lead_phase))
            r_lift = max(0.0, math.sin(trail_phase))

            _set_rot_deg(arm_obj, "UpperLeg.L", -5.0 - 8.0 * l_lift, 0.0, l_abduct, frame)
            _set_rot_deg(arm_obj, "LowerLeg.L", 10.0 + 24.0 * l_lift, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, "Foot.L", -4.0 + 10.0 * l_lift, 0.0, -0.5 * l_abduct, frame)
            _set_rot_deg(arm_obj, "Toe.L", 6.0 * l_lift, 0.0, 0.0, frame)

            _set_rot_deg(arm_obj, "UpperLeg.R", -5.0 - 8.0 * r_lift, 0.0, r_abduct, frame)
            _set_rot_deg(arm_obj, "LowerLeg.R", 10.0 + 24.0 * r_lift, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, "Foot.R", -4.0 + 10.0 * r_lift, 0.0, -0.5 * r_abduct, frame)
            _set_rot_deg(arm_obj, "Toe.R", 6.0 * r_lift, 0.0, 0.0, frame)

            _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -1.5, frame)
            _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 1.5, frame)
            _set_rot_deg(arm_obj, "UpperArm.L", -7.0 + 4.0 * math.cos(lead_phase), 8.0, -arm_adduct_deg + 3.0 + 2.5 * l_lift, frame)
            _set_rot_deg(arm_obj, "UpperArm.R", -7.0 + 4.0 * math.cos(trail_phase), -8.0, arm_adduct_deg - 3.0 - 2.5 * r_lift, frame)
            _set_rot_deg(arm_obj, "LowerArm.L", -28.0 - 5.0 * l_lift, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, "LowerArm.R", -28.0 - 5.0 * r_lift, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, "Hand.L", -3.0, -6.0, 0.0, frame)
            _set_rot_deg(arm_obj, "Hand.R", -3.0, 6.0, 0.0, frame)
            _pose_relaxed_fingers(arm_obj, 1.02, frame)

        st_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, walk_frames, allow_airborne_Lift=True)
        assert st_min_z >= -0.005, f"{action_name} ground penetration: min_z={st_min_z:.5f}"

    # ---- 6. Run (frames 0..16, 0.67s brisk jog/run cycle) ----
    _begin_action("Run")
    run_frames = list(range(0, 17, 2))
    for frame in run_frames:
        phi = 2.0 * math.pi * (frame / 16.0)
        phi_r = phi + math.pi
        _reset_pose(arm_obj)

        h_loc = hips_inv @ mathutils.Vector((0.012 * math.sin(phi), 0.0, -0.016 * math.cos(2.0 * phi)))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)

        hip_yaw = 6.5 * math.cos(phi)
        _set_rot_deg(arm_obj, "Hips", 0.0, hip_yaw, 3.2 * math.sin(phi), frame)
        _set_rot_deg(arm_obj, "Spine", -4.5, -hip_yaw * 0.5, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", -4.0, -hip_yaw * 0.7, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", 4.5, hip_yaw * 0.4, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 3.5, hip_yaw * 0.3, 0.0, frame)

        for s, p, lat_s in (("L", phi, 1.0), ("R", phi_r, -1.0)):
            swing = max(0.0, -math.sin(p))
            ul = -32.0 * math.cos(p) - 4.0
            ll = 14.0 + 58.0 * (swing ** 1.25)
            ft = -8.0 * math.cos(p) + 20.0 * swing
            _set_rot_deg(arm_obj, f"UpperLeg.{s}", ul, 0.0, lat_s, frame)
            _set_rot_deg(arm_obj, f"LowerLeg.{s}", ll, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Foot.{s}", ft, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Toe.{s}", 18.0 * max(0.0, -math.cos(p)), 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, -4.0 * math.cos(phi), -2.0, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 4.0 * math.cos(phi_r), 2.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", 32.0 * math.cos(phi) - 6.0, 10.0, -arm_adduct_deg + 2.5, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", 32.0 * math.cos(phi_r) - 6.0, -10.0, arm_adduct_deg - 2.5, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -56.0 - 16.0 * max(0.0, -math.cos(phi)), 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -56.0 - 16.0 * max(0.0, -math.cos(phi_r)), 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", -4.0, -8.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", -4.0, 8.0, 0.0, frame)
        _pose_relaxed_fingers(arm_obj, 1.35, frame)

    run_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, run_frames, allow_airborne_Lift=True)
    assert run_min_z >= -0.005, f"Run ground penetration: min_z={run_min_z:.5f}"
    run_worst_cam_d = 1e9
    for f in range(0, 17):
        bpy.context.scene.frame_set(f)
        f_min_z, _, f_cam_d = _eval_body_clearance(body_obj, sprint_cam_pt)
        run_worst_cam_d = min(run_worst_cam_d, f_cam_d)
        assert f_min_z >= -0.005, f"Run f={f} ground penetration: min_z={f_min_z:.4f}"
        assert f_cam_d >= 0.065, f"Run f={f} near-plane clip risk: cam_dist={f_cam_d:.4f}m"
    print(f"RUN_CLEARANCE_OK[male={is_male_rig}]: min_z={run_min_z:.4f}m, min_cam_dist={run_worst_cam_d:.4f}m")

    # ---- 7. CrouchIdle (frames 0..48, 2.0s grounded deep-flexion crouch breathing loop) ----
    _begin_action("CrouchIdle")
    crouch_idle_frames = list(range(0, 49, 4))
    for frame in crouch_idle_frames:
        phi = 2.0 * math.pi * (frame / 48.0)
        breath = 0.5 * (1.0 - math.cos(phi))
        sway = math.sin(phi)
        _reset_pose(arm_obj)

        h_loc = hips_inv @ mathutils.Vector((0.003 * sway, 0.0, 0.0))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)
        _set_rot_deg(arm_obj, "Hips", 0.0, 0.6 * sway, 0.7 * sway, frame)
        _set_rot_deg(arm_obj, "Spine", -7.0 - 0.8 * breath, -0.4 * sway, -0.4 * sway, frame)
        _set_rot_deg(arm_obj, "Chest", -5.0 - 1.0 * breath, -0.4 * sway, -0.3 * sway, frame)
        _set_rot_deg(arm_obj, "Neck", 8.0 + 0.8 * breath, 0.3 * sway, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 4.0 + 0.5 * breath, 0.0, 0.0, frame)

        ul_ci = -98.0 - 1.2 * breath
        ll_ci = 152.0 + 1.8 * breath
        ft_ci = -(ul_ci + ll_ci)
        _set_rot_deg(arm_obj, "UpperLeg.L", ul_ci, 0.0, 4.5 + max(0.0, 0.5 * sway), frame)
        _set_rot_deg(arm_obj, "LowerLeg.L", ll_ci, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.L", ft_ci, 0.0, -2.0, frame)
        _set_rot_deg(arm_obj, "Toe.L", 0.0, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.R", ul_ci, 0.0, -4.5 + min(0.0, 0.5 * sway), frame)
        _set_rot_deg(arm_obj, "LowerLeg.R", ll_ci, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.R", ft_ci, 0.0, 2.0, frame)
        _set_rot_deg(arm_obj, "Toe.R", 0.0, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -2.0 - 0.5 * breath, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 2.0 + 0.5 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", -20.0 + 0.8 * sway, 10.0, -arm_adduct_deg + 4.5, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", -20.0 - 0.8 * sway, -10.0, arm_adduct_deg - 4.5, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -38.0 - 1.5 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -38.0 - 1.5 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", -4.0 + 1.0 * breath, -8.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", -4.0 + 1.0 * breath, 8.0, 0.0, frame)
        _pose_relaxed_fingers(arm_obj, 1.05 + 0.08 * breath, frame)

    ci_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, crouch_idle_frames, allow_airborne_Lift=False)
    assert ci_min_z >= -0.005, f"CrouchIdle ground penetration: min_z={ci_min_z:.5f}"
    for f in range(0, 49, 4):
        bpy.context.scene.frame_set(f)
        f_min_z, f_max_z, f_cam_d = _eval_body_clearance(body_obj, crouch_cam_pt)
        assert f_min_z >= -0.005, f"CrouchIdle f={f} min_z={f_min_z:.4f}"
        assert f_max_z <= crouch_eye_z - 0.05, (
            f"CrouchIdle f={f} collar max_z={f_max_z:.4f} too close to crouch_eye_z={crouch_eye_z:.4f}"
        )
        assert f_cam_d >= 0.065, f"CrouchIdle f={f} near-plane clip risk: cam_dist={f_cam_d:.4f}m"
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    crouch_hips_drop = rest_hips_z - float((arm_obj.matrix_world @ arm_obj.pose.bones["Hips"].head).z)
    assert crouch_hips_drop >= 0.42, f"Expected CrouchIdle Hips drop >= 0.42m, got {crouch_hips_drop:.4f}m"

    # ---- 8. CrouchWalk (frames 0..24, 1.0s low-pelvis flexed-knee crouch gait) ----
    _begin_action("CrouchWalk")
    crouch_walk_frames = list(range(0, 25, 2))
    for frame in crouch_walk_frames:
        phi = 2.0 * math.pi * (frame / 24.0)
        phi_r = phi + math.pi
        _reset_pose(arm_obj)

        lat_x = 0.012 * math.sin(phi)
        bob_z = -0.006 * math.cos(2.0 * phi)
        h_loc = hips_inv @ mathutils.Vector((lat_x, 0.0, bob_z))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)

        hip_yaw = 4.0 * math.cos(phi)
        hip_roll = 2.0 * math.sin(phi)
        _set_rot_deg(arm_obj, "Hips", 0.0, hip_yaw, hip_roll, frame)
        _set_rot_deg(arm_obj, "Spine", -7.5, -hip_yaw * 0.45, -hip_roll * 0.5, frame)
        _set_rot_deg(arm_obj, "Chest", -5.5, -hip_yaw * 0.65, -hip_roll * 0.5, frame)
        _set_rot_deg(arm_obj, "Neck", 8.5, hip_yaw * 0.35, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 4.5, hip_yaw * 0.25, 0.0, frame)

        for s, p, lat_s, foot_rz in (("L", phi, 5.0, -2.0), ("R", phi_r, -5.0, 2.0)):
            swing = max(0.0, -math.sin(p))
            ul = -100.0 - 9.0 * math.cos(p)
            ll = 152.0 + 10.0 * (swing ** 1.25)
            ft = -(ul + ll) * 0.95 + 8.0 * swing
            to = 10.0 * max(0.0, -math.cos(p))
            _set_rot_deg(arm_obj, f"UpperLeg.{s}", ul, 0.0, lat_s, frame)
            _set_rot_deg(arm_obj, f"LowerLeg.{s}", ll, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Foot.{s}", ft, 0.0, foot_rz, frame)
            _set_rot_deg(arm_obj, f"Toe.{s}", to, 0.0, 0.0, frame)

        arm_lag = 0.20 * math.pi
        ua_l_rx = -18.0 + 12.0 * math.cos(phi)
        ua_r_rx = -18.0 + 12.0 * math.cos(phi_r)
        la_l_rx = -38.0 - 8.0 * max(0.0, -math.cos(phi - arm_lag))
        la_r_rx = -38.0 - 8.0 * max(0.0, -math.cos(phi_r - arm_lag))

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, -2.0 * math.cos(phi), -2.0, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 2.0 * math.cos(phi_r), 2.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", ua_l_rx, 10.0, -arm_adduct_deg + 4.5, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", ua_r_rx, -10.0, arm_adduct_deg - 4.5, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", la_l_rx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", la_r_rx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", -3.0 + 3.0 * math.cos(phi - arm_lag), -8.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", -3.0 + 3.0 * math.cos(phi_r - arm_lag), 8.0, 0.0, frame)
        _pose_relaxed_fingers(arm_obj, 1.08 + 0.06 * math.sin(phi), frame)

    cw_min_z = _ground_action_frames(arm_obj, body_obj, hips_inv, crouch_walk_frames, allow_airborne_Lift=False)
    assert cw_min_z >= -0.005, f"CrouchWalk ground penetration: min_z={cw_min_z:.5f}"
    for f in range(0, 25, 2):
        bpy.context.scene.frame_set(f)
        f_min_z, f_max_z, f_cam_d = _eval_body_clearance(body_obj, crouch_cam_pt)
        assert f_min_z >= -0.005, f"CrouchWalk f={f} min_z={f_min_z:.4f}"
        assert f_max_z <= crouch_eye_z - 0.045, (
            f"CrouchWalk f={f} collar max_z={f_max_z:.4f} too close to crouch_eye_z={crouch_eye_z:.4f}"
        )
        assert f_cam_d >= 0.065, f"CrouchWalk f={f} near-plane clip risk: cam_dist={f_cam_d:.4f}m"

    # ---- 9. Jump (frames 0..24, 1.0s mid-air athletic ~20-30 deg knee/hip tuck & balanced arms) ----
    _begin_action("Jump")
    jump_frames = list(range(0, 25, 4))
    for frame in jump_frames:
        phi = 2.0 * math.pi * (frame / 24.0)
        poise = math.sin(phi)
        _reset_pose(arm_obj)

        h_loc = hips_inv @ mathutils.Vector((0.0, 0.0, 0.035 + 0.006 * math.cos(phi)))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)
        _set_rot_deg(arm_obj, "Hips", 0.0, 1.2 * poise, 0.6 * poise, frame)
        _set_rot_deg(arm_obj, "Spine", -2.0, -0.6 * poise, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", -1.5, -0.6 * poise, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", 2.0, 0.4 * poise, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 1.5, 0.2 * poise, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.L", -27.0 - 2.0 * poise, 0.0, 2.5, frame)
        _set_rot_deg(arm_obj, "LowerLeg.L", 44.0 + 3.0 * poise, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.L", 18.0 + 1.5 * poise, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.L", 10.0, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.R", -22.0 + 2.0 * poise, 0.0, -2.5, frame)
        _set_rot_deg(arm_obj, "LowerLeg.R", 36.0 - 3.0 * poise, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.R", 16.0 - 1.5 * poise, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.R", 10.0, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -1.8, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 1.8, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", -18.0 - 2.0 * poise, 9.0, -arm_adduct_deg + 5.5, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", -18.0 + 2.0 * poise, -9.0, arm_adduct_deg - 5.5, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -38.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -38.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", -3.0, -7.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", -3.0, 7.0, 0.0, frame)
        _pose_relaxed_fingers(arm_obj, 1.15, frame)

    for f in range(0, 25, 4):
        bpy.context.scene.frame_set(f)
        j_min_z, _, j_cam_d = _eval_body_clearance(body_obj, standing_cam_pt)
        assert j_min_z >= -0.005, f"Jump ground penetration at f={f}: min_z={j_min_z:.5f}"
        assert j_cam_d >= 0.065, f"Jump near-plane clip risk at f={f}: cam_dist={j_cam_d:.4f}m"

    # Push all 9 actions onto muted NLA tracks so glTF exporter emits each clip cleanly
    for act in actions_created:
        trk = arm_obj.animation_data.nla_tracks.new()
        trk.name = act.name
        trk.mute = True
        strip = trk.strips.new(act.name, int(act.frame_range[0]), act)
        slots = getattr(act, "slots", None)
        if slots:
            strip.action_slot = slots[0]

    arm_obj.animation_data.action = None
    _reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()


def _frame_3d_viewports_on_character(height: float) -> None:
    cam_pos = mathutils.Vector((1.35, 2.35, height * 0.68))
    target = mathutils.Vector((0.0, 0.0, height * 0.51))
    rot_quat = (target - cam_pos).to_track_quat("-Z", "Y")
    dist = (cam_pos - target).length
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != "VIEW_3D":
                continue
            for space in area.spaces:
                if space.type != "VIEW_3D":
                    continue
                space.clip_start = 0.02
                space.clip_end = 250.0
                r3d = getattr(space, "region_3d", None)
                if r3d is not None:
                    r3d.view_perspective = "PERSP"
                    r3d.view_location = target
                    r3d.view_distance = dist
                    r3d.view_rotation = rot_quat


def _export_glb(glb_out: Path) -> None:
    glb_out.parent.mkdir(parents=True, exist_ok=True)
    desired_kwargs = {
        "filepath": str(glb_out),
        "export_format": "GLB",
        "export_yup": True,
        "export_apply": True,
        "export_def_bones": True,
        "export_skins": True,
        "export_materials": "EXPORT",
        "export_animations": True,
        "export_animation_mode": "ACTIONS",
        "export_anim_single_armature": True,
        "export_rest_position_armature": True,
        "export_anim_slide_to_zero": True,
    }
    supported_props = set(bpy.ops.export_scene.gltf.get_rna_type().properties.keys())
    filtered_kwargs = {k: v for k, v in desired_kwargs.items() if k in supported_props}
    bpy.ops.export_scene.gltf(**filtered_kwargs)
    print(f"EXPORTED_GLB={glb_out}")


def build_character(spec: CharacterSpec) -> None:
    """Execute the deterministic adaptation, rigging, animation, and GLB export for one CharacterSpec."""
    assert spec.source_blend.is_file(), f"Missing staged source .blend: {spec.source_blend}"
    bpy.ops.wm.open_mainfile(filepath=str(spec.source_blend))

    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = 24

    src_mesh_obj = bpy.data.objects["Empty_Mesh"]
    rig_obj = bpy.data.objects["rig"]

    verts_co, faces_rev, vert_weights, joints = _extract_source_mesh_and_joints(src_mesh_obj, rig_obj)
    ring20, head_face_set = _find_20_vert_collar_partition(verts_co, faces_rev, spec.target_collar_head_faces)

    head_faces = [f for idx, f in enumerate(faces_rev) if idx in head_face_set]
    body_faces = [f for idx, f in enumerate(faces_rev) if idx not in head_face_set]

    # Purge all original Rigify objects, widget meshes, materials, actions, armatures, and images
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for coll in (
        bpy.data.meshes,
        bpy.data.materials,
        bpy.data.armatures,
        bpy.data.actions,
        bpy.data.images,
        bpy.data.cameras,
        bpy.data.lights,
        bpy.data.texts,
    ):
        for item in list(coll):
            coll.remove(item)

    mat = _create_clay_material(spec.material_name, spec.base_color)
    arm_obj = _build_armature(joints)

    body_obj = _build_split_mesh_object(
        mesh_name="BodyMesh",
        verts_co=verts_co,
        selected_faces=body_faces,
        vert_weights=vert_weights,
        ring20_global=ring20,
        cap_z_offset=-0.005,
        reverse_cap=False,
        head_only_weights=False,
        mat=mat,
        arm_obj=arm_obj,
    )
    head_obj = _build_split_mesh_object(
        mesh_name="HeadMesh",
        verts_co=verts_co,
        selected_faces=head_faces,
        vert_weights=vert_weights,
        ring20_global=ring20,
        cap_z_offset=0.005,
        reverse_cap=True,
        head_only_weights=True,
        mat=mat,
        arm_obj=arm_obj,
    )

    _build_animations(arm_obj, body_obj)

    ext_imgs = [
        i for i in bpy.data.images
        if i.type not in ("RENDER_RESULT", "COMPOSITING")
        and i.name not in ("Render Result", "Viewer Node")
    ]
    assert len(ext_imgs) == 0, f"Unexpected external images in {spec.key}: {ext_imgs}"

    crown_z = max(p.z for p in verts_co)
    _frame_3d_viewports_on_character(crown_z)

    spec.master_blend_out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(spec.master_blend_out), compress=False)
    print(
        f"SAVED_BLEND[{spec.key}]={spec.master_blend_out} "
        f"(height={crown_z:.4f}m, body_polys={len(body_obj.data.polygons)}, head_polys={len(head_obj.data.polygons)})"
    )

    _export_glb(spec.runtime_glb_out)


def _parse_only_filter() -> str | None:
    if "--" not in sys.argv:
        return None
    user_args = sys.argv[sys.argv.index("--") + 1 :]
    if "--only" in user_args:
        idx = user_args.index("--only")
        if idx + 1 < len(user_args):
            return user_args[idx + 1].strip().lower()
    return None


def main() -> None:
    only = _parse_only_filter()
    specs = [FEMALE_SPEC, MALE_SPEC]
    if only is not None:
        specs = [s for s in specs if s.key == only]
        assert specs, f"Unknown --only target '{only}'; expected 'female' or 'male'"
    for spec in specs:
        build_character(spec)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
