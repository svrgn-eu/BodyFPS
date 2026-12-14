"""Multi-view orthographic template-traced Blender 5.3 female base mesh builder for BodyFPS.

Constructs a 100% all-quad, strict 2-manifold low-poly female base mesh directly fitted to
the four orthographic blueprint views and hand close-up in `./img/`:
  - `img/Front View.jpg`  (coronal X-Z silhouette, circular breasts, V-inguinal pelvis, patella loop, calf step, 13.5 deg toe-out)
  - `img/Side View.jpg`   (sagittal Y-Z profile: chin shelf, +0.158m bust, 8.6cm lumbar-to-glute S-curve, forward knee slant, calf peak)
  - `img/Back View.jpg`   (posterior X-Z silhouette, latissimus V-taper, diagonal gluteal cheek flow, circular olecranon elbow loop)
  - `img/Top View.jpg`    (transverse X-Y profile: shoulder alignment, 22.7 deg forward forearm/hand curve, sleek parallel fingers + thumb)
  - `img/Hand Detail.jpg` (sleek 4-column metacarpal palm, horizontal 3-phalanx fingers & angled thumb)

Outputs:
  - Tier-1 master: `res/models/FemaleBaseMesh.blend` (uncompressed BLENDER-v306, compatible with Blender 3.6 - 5.3)
  - Tier-2 runtime: `src/Runtime/assets/models/MdlFemaleBase.glb`
"""

from __future__ import annotations

import math
import os
import subprocess
import sys
from collections import deque
from pathlib import Path

import bmesh
import bpy
import mathutils


REPO_ROOT = Path(__file__).resolve().parents[2]
BLEND_OUT = REPO_ROOT / "res" / "models" / "FemaleBaseMesh.blend"
GLB_OUT = REPO_ROOT / "src" / "Runtime" / "assets" / "models" / "MdlFemaleBase.glb"
BLENDER_36_EXE = Path(r"C:\Program Files\Blender Foundation\Blender 3.6\blender.exe")

# Semantic region tags stored in bm.verts.layers.int["region"]
REG_TORSO = 1
REG_NECK = 2
REG_ARM_L = 3
REG_ARM_R = 4
REG_PALM_L = 5
REG_PALM_R = 6
REG_THUMB_L = 7
REG_INDEX_L = 8
REG_MIDDLE_L = 9
REG_RING_L = 10
REG_PINKY_L = 11
REG_THUMB_R = 12
REG_INDEX_R = 13
REG_MIDDLE_R = 14
REG_RING_R = 15
REG_PINKY_R = 16
REG_LEG_L = 17
REG_LEG_R = 18
REG_FOOT_L = 19
REG_FOOT_R = 20

# Canonical anatomical joint centers (1.70m, ~7.5-head adult female canon + Front View.jpg hip/limb proportions):
NECK_BASE_POS = (0.0, -0.014, 1.410)
NECK_TOP_POS = (0.0, -0.008, 1.480)
HEAD_TOP_POS = (0.0, 0.004, 1.700)

SHOULDER_HEAD_L = (0.042, -0.004, 1.388)
UPPER_ARM_HEAD_L = (0.154, -0.006, 1.384)
ELBOW_POS_L = (0.405, -0.008, 1.378)
WRIST_POS_L = (0.620, +0.040, 1.387)
HAND_FWD_DIR_L = mathutils.Vector((0.922, 0.386, 0.010)).normalized()

HIP_JOINT_L = (0.092, 0.018, 0.878)
KNEE_JOINT_L = (0.084, 0.020, 0.492)
ANKLE_JOINT_L = (0.090, -0.008, 0.090)
BALL_JOINT_L = (0.118, 0.108, 0.018)
TOE_TIP_JOINT_L = (0.130, 0.168, 0.010)


def _smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 <= edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def _lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * max(0.0, min(1.0, t))


def _clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = 24


def _create_clay_material() -> bpy.types.Material:
    mat = bpy.data.materials.new(name="MatFemaleClay")
    if getattr(mat, "node_tree", None) is None:
        mat.use_nodes = True
    nt = mat.node_tree
    bsdf = None
    for node in nt.nodes:
        if node.type == "BSDF_PRINCIPLED":
            bsdf = node
            break
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.74, 0.72, 0.71, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.84
    if "IOR" in bsdf.inputs:
        bsdf.inputs["IOR"].default_value = 1.45
    return mat


def _assert_clean_all_quad_manifold(bm: bmesh.types.BMesh, mesh_name: str) -> None:
    """Verify 100% pure quads, strict 2-manifold, outward normals, 1 island, and X-mirror symmetry."""
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    non_quads = [(f.index, len(f.verts)) for f in bm.faces if len(f.verts) != 4]
    wire_edges = [e.index for e in bm.edges if e.is_wire]
    boundary_edges = [e.index for e in bm.edges if e.is_boundary]
    gt2_edges = [e.index for e in bm.edges if len(e.link_faces) > 2]
    zero_len_edges = [e.index for e in bm.edges if e.calc_length() < 1e-6]
    degen_faces = [f.index for f in bm.faces if f.calc_area() < 1e-8]
    loose_verts = [v.index for v in bm.verts if len(v.link_edges) == 0]

    assert not non_quads, f"{mesh_name}: expected 100% quads, found non-quads: {non_quads[:8]}"
    assert not wire_edges, f"{mesh_name}: wire edges: {wire_edges[:8]}"
    assert not boundary_edges, f"{mesh_name}: boundary edges: {boundary_edges[:8]}"
    assert not gt2_edges, f"{mesh_name}: >2-face edges: {gt2_edges[:8]}"
    assert not zero_len_edges, f"{mesh_name}: zero-length edges: {zero_len_edges[:8]}"
    assert not degen_faces, f"{mesh_name}: degenerate faces: {degen_faces[:8]}"
    assert not loose_verts, f"{mesh_name}: loose vertices: {loose_verts[:8]}"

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
    assert islands == 1, f"{mesh_name}: expected 1 island, got {islands}"

    signed_vol = float(bm.calc_volume(signed=True))
    assert signed_vol > 0.0, f"{mesh_name}: expected positive signed volume, got {signed_vol}"

    orig_normals = [f.normal.copy() for f in bm.faces]
    bm_chk = bm.copy()
    bmesh.ops.recalc_face_normals(bm_chk, faces=list(bm_chk.faces))
    bm_chk.faces.ensure_lookup_table()
    flipped = sum(1 for on, cf in zip(orig_normals, bm_chk.faces) if on.dot(cf.normal) < 0.0)
    bm_chk.free()
    assert flipped == 0, f"{mesh_name}: {flipped} faces flipped relative to recalc_face_normals"

    coords = [v.co for v in bm.verts]
    kd = mathutils.kdtree.KDTree(len(coords))
    for i, c in enumerate(coords):
        kd.insert(c, i)
    kd.balance()
    max_sym_err = 0.0
    for p in coords:
        _, _, dist = kd.find(mathutils.Vector((-p.x, p.y, p.z)))
        if dist > max_sym_err:
            max_sym_err = dist
    assert max_sym_err < 1e-4, f"{mesh_name}: X-mirror symmetry error {max_sym_err:.6f} m >= 1e-4 m"


def _unwrap_object_uvs(obj: bpy.types.Object) -> None:
    mesh = obj.data
    if "UVMap" not in mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    mesh.uv_layers.active = mesh.uv_layers["UVMap"]

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.012)
    bpy.ops.uv.pack_islands(margin=0.012)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")

    mesh.calc_loop_triangles()

    def _uv_stats() -> tuple[int, int]:
        uv_l = mesh.uv_layers["UVMap"]
        z_cnt, f_cnt = 0, 0
        for lt in mesh.loop_triangles:
            uvs = [(float(uv_l.data[li].uv.x), float(uv_l.data[li].uv.y)) for li in lt.loops]
            area2 = (uvs[1][0] - uvs[0][0]) * (uvs[2][1] - uvs[0][1]) - (uvs[1][1] - uvs[0][1]) * (uvs[2][0] - uvs[0][0])
            if abs(area2) < 1e-9:
                z_cnt += 1
            elif area2 < 0.0:
                f_cnt += 1
        return z_cnt, f_cnt

    zero_area, flipped = _uv_stats()
    if zero_area > 0 or flipped > 0:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.unwrap(method="CONFORMAL", margin=0.012)
        bpy.ops.uv.pack_islands(margin=0.012)
        bpy.ops.object.mode_set(mode="OBJECT")
        bpy.ops.object.select_all(action="DESELECT")
        mesh.calc_loop_triangles()
        zero_area, flipped = _uv_stats()

    uv_layer = mesh.uv_layers["UVMap"]
    for uv_elem in uv_layer.data:
        u_scaled = 0.02 + 0.46 * float(uv_elem.uv.x)
        uv_elem.uv.x = u_scaled
        u, v = float(uv_elem.uv.x), float(uv_elem.uv.y)
        assert math.isfinite(u) and math.isfinite(v), f"{obj.name}: non-finite UV ({u}, {v})"
        assert 0.0 <= u <= 1.0 and 0.0 <= v <= 1.0, f"{obj.name}: OOB UV ({u}, {v})"
    assert zero_area == 0, f"{obj.name}: {zero_area} zero-area UV tris"
    assert flipped == 0, f"{obj.name}: {flipped} flipped UV tris"


def _divide_bmesh_positive_x_half(bm: bmesh.types.BMesh, mesh_name: str) -> int:
    """Slice validated full symmetric BMesh along X=0, keeping only the +X editable half for MirrorModifier."""
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    full_poly_count = len(bm.faces)

    for v in bm.verts:
        if abs(v.co.x) <= 1e-5:
            v.co.x = 0.0

    straddling = [
        f.index
        for f in bm.faces
        if min(v.co.x for v in f.verts) < -1e-6 and max(v.co.x for v in f.verts) > 1e-6
    ]
    assert not straddling, f"{mesh_name}: faces straddling X=0 mirror plane: {straddling[:8]}"

    neg_faces = [f for f in bm.faces if f.calc_center_median().x < 0.0]
    assert len(neg_faces) * 2 == full_poly_count, (
        f"{mesh_name}: asymmetric face split ({len(neg_faces)} neg vs {full_poly_count} total)"
    )
    bmesh.ops.delete(bm, geom=neg_faces, context="FACES")

    neg_verts = [v for v in bm.verts if v.co.x < -1e-6]
    if neg_verts:
        bmesh.ops.delete(bm, geom=neg_verts, context="VERTS")

    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    non_quads = [f.index for f in bm.faces if len(f.verts) != 4]
    assert not non_quads, f"{mesh_name} (+X half): non-quad faces: {non_quads[:8]}"

    bad_boundary = [
        e.index
        for e in bm.edges
        if e.is_boundary and (abs(e.verts[0].co.x) > 1e-6 or abs(e.verts[1].co.x) > 1e-6)
    ]
    assert not bad_boundary, f"{mesh_name} (+X half): off-centerline boundary edges: {bad_boundary[:8]}"
    assert len(bm.faces) * 2 == full_poly_count
    return full_poly_count


def _assert_mirror_evaluated_mesh(
    obj: bpy.types.Object,
    arm_obj: bpy.types.Object,
    expected_full_polys: int,
) -> None:
    """Prove the live Mirror modifier welds 100% of centerline edges and mirrors .L->.R deform weights."""
    arm_mods = [m for m in obj.modifiers if m.type == "ARMATURE"]
    for m in arm_mods:
        m.show_viewport = False
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = obj.evaluated_get(deps)
    eval_mesh = eval_obj.to_mesh()
    try:
        assert len(eval_mesh.polygons) == expected_full_polys, (
            f"{obj.name}: Mirror poly count {len(eval_mesh.polygons)} != expected {expected_full_polys}"
        )
        non_quads = [p.index for p in eval_mesh.polygons if len(p.vertices) != 4]
        assert not non_quads, f"{obj.name}: Mirror non-quads: {non_quads[:8]}"

        edge_face_counts: dict[tuple[int, int], int] = {}
        for poly in eval_mesh.polygons:
            vs = list(poly.vertices)
            for idx_v in range(len(vs)):
                a, b = vs[idx_v], vs[(idx_v + 1) % len(vs)]
                key = (a, b) if a < b else (b, a)
                edge_face_counts[key] = edge_face_counts.get(key, 0) + 1
        non_manifold_edges = [k for k, cnt in edge_face_counts.items() if cnt != 2]
        assert not non_manifold_edges, (
            f"{obj.name}: Mirror left {len(non_manifold_edges)} unmerged/non-manifold edges: {non_manifold_edges[:8]}"
        )

        deform_set = {b.name for b in arm_obj.data.bones if b.use_deform}
        vg_map = {vg.index: vg.name for vg in obj.vertex_groups}
        for v in eval_mesh.vertices:
            w_sum = sum(float(g.weight) for g in v.groups if vg_map.get(g.group, "") in deform_set)
            assert abs(w_sum - 1.0) <= 1e-3, (
                f"{obj.name}: Mirror vertex {v.index} at {tuple(v.co)} deform weight sum={w_sum:.5f}"
            )
    finally:
        eval_obj.to_mesh_clear()
        for m in arm_mods:
            m.show_viewport = True
        bpy.context.view_layer.update()


def _finalize_bmesh_to_object(
    bm: bmesh.types.BMesh,
    name: str,
    mat: bpy.types.Material,
    arm_obj: bpy.types.Object,
    collar_verts: set[bmesh.types.BMVert],
    reg_layer: bmesh.types.BMLayerItem | None = None,
) -> tuple[bpy.types.Object, set[int], list[int], int]:
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    _assert_clean_all_quad_manifold(bm, name)

    collar_layer = bm.verts.layers.int.new("is_collar")
    for v in bm.verts:
        v[collar_layer] = 1 if v in collar_verts else 0

    expected_full_polys = _divide_bmesh_positive_x_half(bm, name)
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    seam_vert_indices = {v.index for v in bm.verts if int(v[collar_layer]) == 1}
    vert_regions = [int(v[reg_layer]) for v in bm.verts] if reg_layer is not None else []

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    invalid_fixed = mesh.validate(verbose=True)
    assert not invalid_fixed, f"{name}: failed mesh.validate()"

    for poly in mesh.polygons:
        poly.use_smooth = False

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    obj.parent = arm_obj

    _unwrap_object_uvs(obj)

    mirror_mod = obj.modifiers.new(name="Mirror", type="MIRROR")
    mirror_mod.use_axis = (True, False, False)
    mirror_mod.use_bisect_axis = (False, False, False)
    mirror_mod.use_clip = True
    mirror_mod.use_mirror_merge = True
    mirror_mod.merge_threshold = 0.0005
    mirror_mod.use_mirror_vertex_groups = True
    mirror_mod.use_mirror_u = True
    mirror_mod.show_viewport = True
    mirror_mod.show_render = True
    mirror_mod.show_in_editmode = True
    mirror_mod.show_on_cage = False

    arm_mod = obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True
    return obj, seam_vert_indices, vert_regions, expected_full_polys


def _cap_16_grid_quads(
    bm: bmesh.types.BMesh,
    ring16: list[bmesh.types.BMVert],
    z_mid: float,
    z_center: float,
    y_shift: float,
    rx_inner: float,
    yf_inner: float,
    yb_inner: float,
    reverse: bool,
    reg_layer: bmesh.types.BMLayerItem | None = None,
    reg_tag: int = REG_TORSO,
) -> list[bmesh.types.BMVert]:
    """Cap a 16-vert ring (k=0 +Y, k=4 +X, k=8 -Y, k=12 -X) with a 4x4 all-quad grid."""
    grid: list[list[bmesh.types.BMVert | None]] = [[None] * 5 for _ in range(5)]
    top_k = [14, 15, 0, 1, 2]
    right_k = [6, 5, 4, 3, 2]
    bot_k = [10, 9, 8, 7, 6]
    left_k = [10, 11, 12, 13, 14]
    for ix in range(5):
        grid[ix][4] = ring16[top_k[ix]]
        grid[ix][0] = ring16[bot_k[ix]]
    for iy in range(5):
        grid[4][iy] = ring16[right_k[iy]]
        grid[0][iy] = ring16[left_k[iy]]

    interior_verts: list[bmesh.types.BMVert] = []
    for ix in (1, 2, 3):
        ux = (ix - 2) / 2.0
        for iy in (1, 2, 3):
            uy = (iy - 2) / 2.0
            r2 = ux * ux + uy * uy
            pz = z_center if r2 == 0.0 else (z_mid + (z_center - z_mid) * (1.0 - 0.5 * r2))
            px = ux * rx_inner * (0.62 if r2 > 0 else 0.0)
            if uy >= 0.0:
                py = y_shift + uy * yf_inner * 0.62
            else:
                py = y_shift + uy * (-yb_inner) * 0.62
            if abs(ux) == 1.0 and abs(uy) == 1.0:
                px *= 0.80
                py = y_shift + (py - y_shift) * 0.80
            v = bm.verts.new((px, py, pz))
            if reg_layer is not None:
                v[reg_layer] = reg_tag
            grid[ix][iy] = v
            interior_verts.append(v)

    for ix in range(4):
        for iy in range(4):
            v00 = grid[ix][iy]
            v10 = grid[ix + 1][iy]
            v11 = grid[ix + 1][iy + 1]
            v01 = grid[ix][iy + 1]
            assert v00 is not None and v10 is not None and v11 is not None and v01 is not None
            if reverse:
                bm.faces.new((v00, v01, v11, v10))
            else:
                bm.faces.new((v00, v10, v11, v01))
    return interior_verts


def _cap_8_grid_quads(
    bm: bmesh.types.BMesh,
    ring8: list[bmesh.types.BMVert],
    center_co: mathutils.Vector,
    reverse: bool,
    reg_layer: bmesh.types.BMLayerItem | None = None,
    reg_tag: int = REG_TORSO,
) -> bmesh.types.BMVert:
    """Cap an 8-vert perimeter with 4 pure quads (2x2 grid)."""
    cv = bm.verts.new(center_co)
    if reg_layer is not None:
        cv[reg_layer] = reg_tag
    quads = [
        (ring8[7], ring8[0], ring8[1], cv),
        (cv, ring8[1], ring8[2], ring8[3]),
        (cv, ring8[3], ring8[4], ring8[5]),
        (ring8[7], cv, ring8[5], ring8[6]),
    ]
    for q in quads:
        if reverse:
            bm.faces.new((q[0], q[3], q[2], q[1]))
        else:
            bm.faces.new(q)
    return cv


def _inset_rounded_joint_cap(
    bm: bmesh.types.BMesh,
    patch_verts: set[bmesh.types.BMVert],
    radius_a: float,
    radius_b: float,
    normal_push: float,
    reg_layer: bmesh.types.BMLayerItem,
    reg_tag: int,
) -> None:
    """Inset a 2x2 (4-quad) joint patch and round the inner 8-vert loop into a crisp anatomical cap."""
    faces = [f for f in bm.faces if set(f.verts).issubset(patch_verts)]
    if len(faces) != 4:
        return
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    # Find center vertex shared by all 4 faces
    shared = set(faces[0].verts)
    for f in faces[1:]:
        shared &= set(f.verts)
    if len(shared) != 1:
        return
    center_v = next(iter(shared))
    outer_verts = patch_verts - {center_v}

    res = bmesh.ops.inset_region(bm, faces=faces, thickness=0.008, depth=0.0, use_even_offset=True)
    all_patch_faces = list(faces) + list(res.get("faces", []))
    inner_ring = {v for f in faces for v in f.verts if v != center_v and v not in outer_verts}

    # Orthonormal tangent plane at center_v
    avg_n = sum((f.normal for f in faces), mathutils.Vector()).normalized()
    up_ref = mathutils.Vector((0.0, 0.0, 1.0))
    if abs(avg_n.dot(up_ref)) > 0.92:
        up_ref = mathutils.Vector((1.0, 0.0, 0.0))
    t_b = (up_ref - avg_n * up_ref.dot(avg_n)).normalized()
    t_a = t_b.cross(avg_n).normalized()

    c_pos = center_v.co.copy()
    for iv in inner_ring:
        rel = iv.co - c_pos
        da = rel.dot(t_a)
        db = rel.dot(t_b)
        ang = math.atan2(db, da)
        iv.co = c_pos + t_a * (math.cos(ang) * radius_a) + t_b * (math.sin(ang) * radius_b) + avg_n * (normal_push * 0.65)
    center_v.co = c_pos + avg_n * normal_push

    for f in all_patch_faces:
        for v in f.verts:
            v[reg_layer] = reg_tag


def _neck_collar_point(theta: float) -> tuple[float, float, float]:
    """Flush 16-vert submental neck collar at Z=1.482m occluded in Front View by the clean 7.5-head chin tip (Z=1.475m)."""
    sx = math.sin(theta)
    cy = math.cos(theta)
    rx = 0.0445
    yf = 0.0400
    yb = -0.0560
    yc = -0.0080
    x = rx * sx
    if cy >= 0.0:
        y = yc + (yf - yc) * cy
    else:
        y = yc + (yc - yb) * cy
    z = 1.482 + 0.002 * cy
    return (x, y, z)


def _build_head_mesh(mat: bpy.types.Material, arm_obj: bpy.types.Object) -> bpy.types.Object:
    """Create smooth, blank 7.5-head (22.5cm, Z=1.475..1.700m) featureless mannequin HeadMesh with clean jawline."""
    bm = bmesh.new()
    n_seg = 16

    # (z_base, rx, y_front, y_back, chin_x_taper, flat_face_s, z_front_drop, z_back_lift)
    rings_spec = [
        (1.482, 0.0445, 0.0400, -0.0560, 1.00, 0.00,  0.000, 0.000), # H0: submental collar behind chin
        (1.497, 0.0505, 0.1005, -0.0580, 0.66, 0.72, -0.022, 0.005), # H1: clean oval chin tip at Z=1.475m (1.700/0.225 = 7.56 heads!)
        (1.528, 0.0615, 0.1115, -0.0680, 0.84, 0.84, -0.006, 0.004), # H2: smooth gonial jaw taper
        (1.564, 0.0715, 0.1160, -0.0805, 0.93, 0.88,  0.000, 0.002), # H3: smooth blank mid-face mannequin plane / lower occiput
        (1.602, 0.0768, 0.1135, -0.0870, 0.97, 0.82,  0.000, 0.000), # H4: smooth brow / temple / occiput apex (zero sockets/ears!)
        (1.640, 0.0725, 0.1055, -0.0825, 0.99, 0.42,  0.000, 0.000), # H5: upper forehead / parietal vault
        (1.675, 0.0585, 0.0830, -0.0635, 1.00, 0.12,  0.000, 0.000), # H6: smooth upper cranium dome rim
    ]

    rings: list[list[bmesh.types.BMVert]] = []
    for r_idx, (z, rx, yf, yb, chin_taper, flat_s, z_f_drop, z_b_lift) in enumerate(rings_spec):
        ring: list[bmesh.types.BMVert] = []
        yc = 0.5 * (yf + yb) * 0.35
        for k in range(n_seg):
            theta = k * (2.0 * math.pi / n_seg)
            if r_idx == 0:
                px, py, pz = _neck_collar_point(theta)
                ring.append(bm.verts.new((px, py, pz)))
                continue

            sx = math.sin(theta)
            cy = math.cos(theta)
            x = rx * sx
            if cy >= 0.0:
                y = yc + (yf - yc) * (cy ** 0.88)
                if cy > 0.30:
                    x *= chin_taper + (1.0 - chin_taper) * (1.0 - cy)
                if flat_s > 0.0 and cy > 0.42:
                    plane_y = yf - 0.008 * (x / max(rx, 1e-4)) ** 2
                    y = _lerp(y, plane_y, flat_s * ((cy - 0.42) / 0.58))
                pz = z + z_f_drop * cy
            else:
                y = yc - (yc - yb) * ((-cy) ** 0.92)
                pz = z + z_b_lift * (-cy)
            ring.append(bm.verts.new((x, y, pz)))
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        r0, r1 = rings[r_idx], rings[r_idx + 1]
        for k in range(n_seg):
            kn = (k + 1) % n_seg
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))

    h0_interior = _cap_16_grid_quads(
        bm, rings[0],
        z_mid=1.490, z_center=1.494, y_shift=-0.008,
        rx_inner=0.034, yf_inner=0.035, yb_inner=-0.037,
        reverse=True,
    )
    _cap_16_grid_quads(
        bm, rings[-1],
        z_mid=1.694, z_center=1.700, y_shift=0.008,
        rx_inner=0.048, yf_inner=0.066, yb_inner=-0.059,
        reverse=False,
    )

    bm.edges.ensure_lookup_table()
    h0_set = set(rings[0])
    back_set = {r[8] for r in rings}
    for e in bm.edges:
        v0, v1 = e.verts[0], e.verts[1]
        if (v0 in h0_set and v1 in h0_set) or (v0 in back_set and v1 in back_set):
            e.seam = True

    collar_verts = set(rings[0]) | set(h0_interior)
    head_obj, seam_vert_indices, _, expected_head_polys = _finalize_bmesh_to_object(
        bm, "HeadMesh", mat, arm_obj, collar_verts=collar_verts
    )

    vg_head = head_obj.vertex_groups.new(name="Head")
    vg_neck = head_obj.vertex_groups.new(name="Neck")
    for v in head_obj.data.vertices:
        if v.index in seam_vert_indices:
            vg_head.add([v.index], 0.70, "REPLACE")
            vg_neck.add([v.index], 0.30, "REPLACE")
        else:
            vg_head.add([v.index], 1.0, "REPLACE")

    _assert_mirror_evaluated_mesh(head_obj, arm_obj, expected_head_polys)
    return head_obj


def _sculpt_natural_teardrop_bust(
    bm: bmesh.types.BMesh,
    perimeter_8: list[bmesh.types.BMVert],
    apex_v_old: bmesh.types.BMVert,
    side_sgn: float,
    reg_layer: bmesh.types.BMLayerItem,
) -> None:
    """Sculpt an anatomical gravity-sloped teardrop all-quad breast wrapped around the thoracic ribcage."""
    bmesh.ops.delete(bm, geom=[apex_v_old], context="VERTS")

    # perimeter_8 order around each breast (blueprint-traced from Front View.jpg, Side View.jpg & Top View.jpg):
    # 0: upper-medial (10:30), 1: upper-mid (12:00), 2: upper-lateral / axillary tail (1:30),
    # 3: mid-lateral (3:00), 4: lower-lateral IMF (4:30), 5: lower-mid IMF (6:00),
    # 6: lower-medial IMF (7:30), 7: mid-medial cleavage border (9:00)
    # Proportional C-cup teardrop bust integrated smoothly into upper torso topology:
    perim_coords = [
        (0.0240, +0.1110, 1.3140),  # 0: 10:30 upper-medial pectoral arch
        (0.0750, +0.1165, 1.3240),  # 1: 12:00 smooth ski-slope upper pole entry
        (0.1220, +0.0780, 1.3130),  # 2: 1:30 axillary tail flowing into anterior armpit fold
        (0.1315, +0.0905, 1.2740),  # 3: 3:00 lateral base on mid-chest ribcage line
        (0.1145, +0.1055, 1.2155),  # 4: 4:30 outer inframammary crease
        (0.0735, +0.1215, 1.2110),  # 5: 6:00 horizontal dark-shaded IMF shelf tucked onto ribcage
        (0.0110, +0.1345, 1.2160),  # 6: 7:30 medial IMF V-convergence at lower sternum
        (0.0155, +0.1205, 1.2700),  # 7: 9:00 soft sternal cleavage border
    ]
    for pv, (px, py, pz) in zip(perimeter_8, perim_coords):
        pv.co = mathutils.Vector((side_sgn * px, py, pz))

    mid_coords = [
        (0.0390, +0.1415, 1.2950),  # 0: 10:30 upper-medial slope
        (0.0785, +0.1425, 1.3010),  # 1: 12:00 collinear ~42 deg upper-pole ramp
        (0.1135, +0.1235, 1.2940),  # 2: 1:30 upper-outer pectoral curve
        (0.1230, +0.1355, 1.2725),  # 3: 3:00 rounded lateral C-cup swell
        (0.1070, +0.1395, 1.2345),  # 4: 4:30 rounded lower-outer curve
        (0.0790, +0.1510, 1.2285),  # 5: 6:00 gravity-settled lower teardrop belly overhanging IMF
        (0.0480, +0.1560, 1.2440),  # 6: 7:30 full rounded lower-front teardrop belly
        (0.0365, +0.1495, 1.2700),  # 7: 9:00 smooth medial cleavage dome
    ]
    outer_ring: list[bmesh.types.BMVert] = []
    for px, py, pz in mid_coords:
        vo = bm.verts.new((side_sgn * px, py, pz))
        vo[reg_layer] = REG_TORSO
        outer_ring.append(vo)

    # Smooth ~11mm-radius rounded crown cap (proportional C-cup projection Y=+0.1605m, zero sharp pointiness!)
    apex_co = mathutils.Vector((side_sgn * 0.0805, +0.1605, 1.2765))
    areola_coords = [
        (0.0725, +0.1578, 1.2845),  # 0
        (0.0805, +0.1575, 1.2880),  # 1
        (0.0885, +0.1560, 1.2845),  # 2
        (0.0920, +0.1558, 1.2765),  # 3
        (0.0885, +0.1568, 1.2685),  # 4
        (0.0805, +0.1585, 1.2650),  # 5
        (0.0725, +0.1582, 1.2685),  # 6
        (0.0690, +0.1578, 1.2765),  # 7
    ]
    inner_ring: list[bmesh.types.BMVert] = []
    for px, py, pz in areola_coords:
        vi = bm.verts.new((side_sgn * px, py, pz))
        vi[reg_layer] = REG_TORSO
        inner_ring.append(vi)

    for i in range(8):
        inext = (i + 1) % 8
        bm.faces.new((perimeter_8[i], perimeter_8[inext], outer_ring[inext], outer_ring[i]))
        bm.faces.new((outer_ring[i], outer_ring[inext], inner_ring[inext], inner_ring[i]))

    _cap_8_grid_quads(bm, inner_ring, apex_co, reverse=True, reg_layer=reg_layer, reg_tag=REG_TORSO)


def _add_1to3_quad_fan(
    bm: bmesh.types.BMesh,
    va: bmesh.types.BMVert,
    vb: bmesh.types.BMVert,
    vc0: bmesh.types.BMVert,
    vc1: bmesh.types.BMVert,
    vc2: bmesh.types.BMVert,
    vc3: bmesh.types.BMVert,
    reg_layer: bmesh.types.BMLayerItem,
    reg_tag: int,
) -> None:
    vp1 = bm.verts.new(va.co.lerp(vc1.co, 0.52))
    vp2 = bm.verts.new(vb.co.lerp(vc2.co, 0.52))
    vp1[reg_layer] = reg_tag
    vp2[reg_layer] = reg_tag
    bm.faces.new((va, vb, vp2, vp1))
    bm.faces.new((va, vp1, vc1, vc0))
    bm.faces.new((vp1, vp2, vc2, vc1))
    bm.faces.new((vp2, vb, vc3, vc2))


def _loft_quad_finger(
    bm: bmesh.types.BMesh,
    base_face: bmesh.types.BMFace,
    ring_frames: list[tuple[mathutils.Vector, mathutils.Vector, mathutils.Vector, float, float]],
    reg_layer: bmesh.types.BMLayerItem,
    reg_tag: int,
) -> list[list[bmesh.types.BMVert]]:
    ring0 = list(base_face.verts)
    assert len(ring0) == 4
    bmesh.ops.delete(bm, geom=[base_face], context="FACES_ONLY")

    _, lat0, dor0, _, _ = ring_frames[0]
    c_base = sum((v.co for v in ring0), mathutils.Vector()) / 4.0
    target_dirs = [lat0 + dor0, -lat0 + dor0, -lat0 - dor0, lat0 - dor0]

    ordered_base = ring0[:]
    best_score = -1e9
    for cand in (ring0, list(reversed(ring0))):
        for sh in range(4):
            rotated = cand[sh:] + cand[:sh]
            score = sum((rotated[i].co - c_base).normalized().dot(target_dirs[i].normalized()) for i in range(4))
            if score > best_score:
                best_score = score
                ordered_base = rotated

    rings = [ordered_base]
    prev_r = ordered_base
    for center, lat_u, dor_u, hw, ht in ring_frames:
        pts = [
            center + lat_u * hw + dor_u * ht,
            center - lat_u * hw + dor_u * ht,
            center - lat_u * hw - dor_u * (ht * 0.92),
            center + lat_u * hw - dor_u * (ht * 0.92),
        ]
        nxt_r: list[bmesh.types.BMVert] = []
        for pt in pts:
            nv = bm.verts.new(pt)
            nv[reg_layer] = reg_tag
            nxt_r.append(nv)
        for i in range(4):
            inext = (i + 1) % 4
            bm.faces.new((prev_r[i], prev_r[inext], nxt_r[inext], nxt_r[i]))
        rings.append(nxt_r)
        prev_r = nxt_r

    bm.faces.new(prev_r)
    return rings


def _build_arm_and_hand(
    bm: bmesh.types.BMesh,
    socket_loop: list[bmesh.types.BMVert],
    side: str,
    reg_layer: bmesh.types.BMLayerItem,
) -> tuple[list[bmesh.types.BMVert], list[bmesh.types.BMVert], list[tuple[bmesh.types.BMVert, bmesh.types.BMVert]]]:
    """Build T-pose arm aligned to overlay_front.png & overlay_top.png + circular elbow loop + sleek 5-finger hand."""
    sgn = 1.0 if side == "L" else -1.0
    reg_arm = REG_ARM_L if side == "L" else REG_ARM_R
    reg_palm = REG_PALM_L if side == "L" else REG_PALM_R
    finger_regs = (
        (REG_INDEX_L, REG_MIDDLE_L, REG_RING_L, REG_PINKY_L, REG_THUMB_L)
        if side == "L"
        else (REG_INDEX_R, REG_MIDDLE_R, REG_RING_R, REG_PINKY_R, REG_THUMB_R)
    )

    oct_dirs = [
        (0.7071, 0.7071),   # 0: top-front
        (0.0000, 1.0000),   # 1: top-mid
        (-0.7071, 0.7071),  # 2: top-back
        (-1.0000, 0.0000),  # 3: mid-back
        (-0.7071, -0.7071), # 4: bot-back
        (0.0000, -1.0000),  # 5: bot-mid (seam)
        (0.7071, -0.7071),  # 6: bot-front
        (1.0000, 0.0000),   # 7: mid-front
    ]

    # Toned feminine upper/lower arm with dedicated shoulder, 3-ring elbow, and 2-ring wrist deformation loops!
    # (ax, y_mid, z_mid, ry_half, rz_half)
    arm_stations = [
        (0.176, -0.006, 1.382, 0.0430, 0.0450),  # A0: Shoulder/axilla deformation support loop
        (0.222, -0.007, 1.381, 0.0395, 0.0365),  # A1: Distal deltoid taper
        (0.295, -0.007, 1.379, 0.0365, 0.0325),  # A2: Toned bicep / tricep mid-shaft
        (0.372, -0.008, 1.378, 0.0345, 0.0335),  # A3: Proximal elbow deformation loop
        (0.405, -0.008, 1.378, 0.0340, 0.0375),  # A4: Elbow joint center (olecranon)
        (0.440, -0.002, 1.378, 0.0380, 0.0365),  # A5: Distal elbow / brachioradialis loop
        (0.502, +0.011, 1.380, 0.0335, 0.0300),  # A6: Toned mid-forearm taper
        (0.562, +0.025, 1.384, 0.0265, 0.0220),  # A7: Distal forearm
        (0.598, +0.034, 1.386, 0.0235, 0.0180),  # A8: Proximal wrist deformation loop
        (0.620, +0.040, 1.387, 0.0220, 0.0165),  # A9: Wrist joint ring
    ]

    arm_rings: list[list[bmesh.types.BMVert]] = [socket_loop]
    prev_ring = socket_loop
    for s_idx, (ax, ym, zm, ry, rz) in enumerate(arm_stations):
        ring: list[bmesh.types.BMVert] = []
        for k_oct, (wy, wz) in enumerate(oct_dirs):
            py = ym + wy * ry
            pz = zm + wz * rz
            if s_idx == 4 and k_oct == 3:
                py -= 0.004
            v = bm.verts.new((sgn * ax, py, pz))
            v[reg_layer] = reg_arm
            ring.append(v)
        for i in range(8):
            inext = (i + 1) % 8
            bm.faces.new((prev_ring[i], prev_ring[inext], ring[inext], ring[i]))
        arm_rings.append(ring)
        prev_ring = ring

    # Compact circular Olecranon Elbow Loop matching Back View.jpg bullseye!
    elbow_patch_verts = {
        arm_rings[4][2], arm_rings[4][3], arm_rings[4][4],
        arm_rings[5][2], arm_rings[5][3], arm_rings[5][4],
        arm_rings[6][2], arm_rings[6][3], arm_rings[6][4],
    }
    _inset_rounded_joint_cap(bm, elbow_patch_verts, radius_a=0.017, radius_b=0.016, normal_push=0.003, reg_layer=reg_layer, reg_tag=reg_arm)

    wrist_ring = arm_rings[-1]
    wrist_c = mathutils.Vector((sgn * WRIST_POS_L[0], WRIST_POS_L[1], WRIST_POS_L[2]))

    # 22.7-degree forward hand angle matching overlay_top.png Red silhouette + horizontal z matching overlay_front.png!
    hand_dir = mathutils.Vector((sgn * HAND_FWD_DIR_L.x, HAND_FWD_DIR_L.y, HAND_FWD_DIR_L.z)).normalized()
    h_dorsal = mathutils.Vector((0.0, -0.010, 1.000)).normalized()
    h_dorsal = (h_dorsal - hand_dir * h_dorsal.dot(hand_dir)).normalized()
    h_radial = h_dorsal.cross(hand_dir).normalized()
    if h_radial.y < 0.0:
        h_radial = -h_radial

    def _make_palm_ring_10(center: mathutils.Vector, half_w: float, half_t: float, rad_shift: float = 0.0) -> list[bmesh.types.BMVert]:
        ys = [half_w * t + rad_shift for t in (1.0, 0.5, 0.0, -0.5, -1.0)]
        d_verts: list[bmesh.types.BMVert] = []
        p_verts: list[bmesh.types.BMVert] = []
        for idx, y_off in enumerate(ys):
            arch = 1.0 - 0.14 * (abs(idx - 2) / 2.0) ** 2
            dv = bm.verts.new(center + h_radial * y_off + h_dorsal * (half_t * arch))
            dv[reg_layer] = reg_palm
            d_verts.append(dv)
        for y_off in reversed(ys):
            pv = bm.verts.new(center + h_radial * y_off - h_dorsal * (half_t * 0.88))
            pv[reg_layer] = reg_palm
            p_verts.append(pv)
        return d_verts + p_verts

    pb_c = wrist_c + hand_dir * 0.023
    pm_c = wrist_c + hand_dir * 0.048
    kn_c = wrist_c + hand_dir * 0.074
    pb_ring = _make_palm_ring_10(pb_c, half_w=0.027, half_t=0.012, rad_shift=0.002)
    pm_ring = _make_palm_ring_10(pm_c, half_w=0.032, half_t=0.0105, rad_shift=0.004)
    kn_ring = _make_palm_ring_10(kn_c, half_w=0.034, half_t=0.0085, rad_shift=0.003)

    w = wrist_ring
    bm.faces.new((w[0], w[1], pb_ring[1], pb_ring[0]))
    _add_1to3_quad_fan(bm, w[1], w[2], pb_ring[1], pb_ring[2], pb_ring[3], pb_ring[4], reg_layer, reg_palm)
    bm.faces.new((w[2], w[3], pb_ring[5], pb_ring[4]))
    bm.faces.new((w[3], w[4], pb_ring[6], pb_ring[5]))
    bm.faces.new((w[4], w[5], pb_ring[7], pb_ring[6]))
    bm.faces.new((w[5], w[6], pb_ring[8], pb_ring[7]))
    bm.faces.new((w[6], w[7], pb_ring[9], pb_ring[8]))
    bm.faces.new((w[7], w[0], pb_ring[0], pb_ring[9]))

    for rA, rB in ((pb_ring, pm_ring), (pm_ring, kn_ring)):
        for i in range(10):
            inext = (i + 1) % 10
            bm.faces.new((rA[i], rA[inext], rB[inext], rB[i]))

    thumb_quad = None
    for f in bm.faces:
        if set(f.verts) == {pb_ring[0], pb_ring[9], pm_ring[9], pm_ring[0]}:
            thumb_quad = f
            break

    knuckle_quads = [
        bm.faces.new((kn_ring[0], kn_ring[1], kn_ring[8], kn_ring[9])),
        bm.faces.new((kn_ring[1], kn_ring[2], kn_ring[7], kn_ring[8])),
        bm.faces.new((kn_ring[2], kn_ring[3], kn_ring[6], kn_ring[7])),
        bm.faces.new((kn_ring[3], kn_ring[4], kn_ring[5], kn_ring[6])),
    ]

    palm_faces = [f for f in bm.faces if any(v[reg_layer] == reg_palm for v in f.verts)]
    bmesh.ops.recalc_face_normals(bm, faces=palm_faces)

    bmesh.ops.inset_individual(bm, faces=knuckle_quads, thickness=0.0015, depth=0.0, use_even_offset=True)
    for f in knuckle_quads:
        for v in f.verts:
            v[reg_layer] = reg_palm

    hand_seam_pairs: list[tuple[bmesh.types.BMVert, bmesh.types.BMVert]] = []
    # Split palm into flat dorsal + palmar UV islands along radial, ulnar, and knuckle perimeter (matches 342d8ebc42.webp!)
    hand_seam_pairs.append((w[0], pb_ring[0]))
    hand_seam_pairs.append((pm_ring[0], kn_ring[0]))
    hand_seam_pairs.append((w[3], pb_ring[5]))
    hand_seam_pairs.append((pb_ring[5], pm_ring[5]))
    hand_seam_pairs.append((pm_ring[5], kn_ring[5]))
    for idx_k in range(10):
        hand_seam_pairs.append((kn_ring[idx_k], kn_ring[(idx_k + 1) % 10]))

    def _mark_finger_seams(f_rings: list[list[bmesh.types.BMVert]]) -> None:
        base = f_rings[0]
        for idx_v in range(4):
            hand_seam_pairs.append((base[idx_v], base[(idx_v + 1) % 4]))
        for idx_r in range(len(f_rings) - 1):
            hand_seam_pairs.append((f_rings[idx_r][2], f_rings[idx_r + 1][2]))
        tip = f_rings[-1]
        hand_seam_pairs.append((tip[1], tip[2]))
        hand_seam_pairs.append((tip[2], tip[3]))
        hand_seam_pairs.append((tip[3], tip[0]))

    # Horizontal sleek fingers matching Front View.jpg (z_mid ~1.391m) & Top View.jpg (total span 1.558m < 1.700m!)
    finger_specs = [
        (knuckle_quads[0], finger_regs[0], 0.084, +3.5, 0.0066, 0.0056),  # Index
        (knuckle_quads[1], finger_regs[1], 0.094, +0.8, 0.0070, 0.0058),  # Middle (reaches X = +-0.778m!)
        (knuckle_quads[2], finger_regs[2], 0.086, -2.2, 0.0066, 0.0056),  # Ring
        (knuckle_quads[3], finger_regs[3], 0.068, -6.0, 0.0056, 0.0050),  # Pinky
    ]
    for b_face, f_reg, tot_l, splay_deg, b_hw, b_ht in finger_specs:
        b_center = sum((v.co for v in b_face.verts), mathutils.Vector()) / 4.0
        sp_rad = math.radians(splay_deg)
        f_horiz = (hand_dir * math.cos(sp_rad) + h_radial * math.sin(sp_rad)).normalized()
        f_lat = h_dorsal.cross(f_horiz).normalized()
        if f_lat.dot(h_radial) < 0.0:
            f_lat = -f_lat

        # Nearly horizontal straight extension (-0.5, -1.5, -2.5 deg) matching Front View.jpg!
        p1 = b_center + (f_horiz * math.cos(math.radians(0.5)) - h_dorsal * math.sin(math.radians(0.5))) * (tot_l * 0.42)
        p2 = p1 + (f_horiz * math.cos(math.radians(1.5)) - h_dorsal * math.sin(math.radians(1.5))) * (tot_l * 0.31)
        p3 = p2 + (f_horiz * math.cos(math.radians(2.5)) - h_dorsal * math.sin(math.radians(2.5))) * (tot_l * 0.22)
        p4 = p3 + (f_horiz * math.cos(math.radians(3.0)) - h_dorsal * math.sin(math.radians(3.0))) * (tot_l * 0.05)

        frames = [
            (p1, f_lat, h_dorsal, b_hw * 0.92, b_ht * 0.90),
            (p2, f_lat, h_dorsal, b_hw * 0.80, b_ht * 0.78),
            (p3, f_lat, h_dorsal, b_hw * 0.66, b_ht * 0.62),
            (p4, f_lat, h_dorsal, b_hw * 0.44, b_ht * 0.42),
        ]
        f_rings = _loft_quad_finger(bm, b_face, frames, reg_layer, f_reg)
        _mark_finger_seams(f_rings)

    assert thumb_quad is not None and thumb_quad.is_valid
    t_c0 = sum((v.co for v in thumb_quad.verts), mathutils.Vector()) / 4.0
    # Sleeker thumb adduction (~28 deg from index) matching BOTH overlay_top.png & overlay_front.png!
    t_dir1 = (hand_dir * 0.72 + h_radial * 0.58 - h_dorsal * 0.38).normalized()
    t_dir2 = (hand_dir * 0.84 + h_radial * 0.44 - h_dorsal * 0.31).normalized()
    t_dor = (h_dorsal - t_dir2 * h_dorsal.dot(t_dir2)).normalized()
    t_lat = t_dor.cross(t_dir2).normalized()
    if t_lat.dot(hand_dir) < 0.0:
        t_lat = -t_lat

    tp1 = t_c0 + t_dir1 * 0.025
    tp2 = tp1 + t_dir2 * 0.022
    tp3 = tp2 + t_dir2 * 0.017
    tp4 = tp3 + t_dir2 * 0.004
    t_frames = [
        (tp1, t_lat, t_dor, 0.0084, 0.0078),
        (tp2, t_lat, t_dor, 0.0072, 0.0066),
        (tp3, t_lat, t_dor, 0.0058, 0.0054),
        (tp4, t_lat, t_dor, 0.0038, 0.0036),
    ]
    t_rings = _loft_quad_finger(bm, thumb_quad, t_frames, reg_layer, finger_regs[4])
    _mark_finger_seams(t_rings)

    arm_seam_verts = [r[5] for r in arm_rings]
    return arm_seam_verts, wrist_ring, hand_seam_pairs


def _build_leg_and_foot(
    bm: bmesh.types.BMesh,
    top_loop: list[bmesh.types.BMVert],
    side: str,
    reg_layer: bmesh.types.BMLayerItem,
) -> tuple[list[bmesh.types.BMVert], list[bmesh.types.BMVert], list[bmesh.types.BMVert]]:
    """Build 12-col leg with diagonal upper-thigh flow, compact circular patella cap, calf step, & 13.5 deg toe-out foot."""
    sgn = 1.0 if side == "L" else -1.0
    reg_leg = REG_LEG_L if side == "L" else REG_LEG_R
    reg_foot = REG_FOOT_L if side == "L" else REG_FOOT_R

    ang_base = [math.radians(a) for a in (330, 0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300)]

    # (z_mid, x_in, x_out, y_front, y_back, z_outer_tilt)
    # Adapted directly to Front View.jpg (Z=0.842m crotch arch, Z=0.758m upper-thigh loop, toned thigh/knee/calf/ankle)
    # with dedicated 3-ring hip, knee, and ankle deformation edge loops!
    leg_stations = [
        (0.829, 0.0095, 0.1695, +0.1080, -0.0840, +0.006),  # L0: Groin / sub-trochanter hip-joint deformation loop!
        (0.758, 0.0095, 0.1675, +0.1060, -0.0680,  0.000),  # L1: Horizontal upper-thigh loop (Front View.jpg Z=0.758m!)
        (0.654, 0.0245, 0.1475, +0.0955, -0.0500,  0.000),  # L2: Toned mid-thigh taper (Front View.jpg Z=0.654m!)
        (0.578, 0.0280, 0.1335, +0.0845, -0.0390,  0.000),  # L3: Distal quadriceps / hamstring taper
        (0.526, 0.0335, 0.1285, +0.0775, -0.0340,  0.000),  # L4: Supra-patellar knee deformation loop
        (0.492, 0.0365, 0.1285, +0.0720, -0.0385,  0.000),  # L5: Patella knee joint center
        (0.456, 0.0360, 0.1355, +0.0580, -0.0495,  0.000),  # L6: Infra-patellar knee deformation loop
        (0.405, 0.0345, 0.1408, +0.0430, -0.0735,  0.000),  # L7: Toned upper gastrocnemius calf peak
        (0.352, 0.0345, 0.1380, +0.0375, -0.0715,  0.000),  # L8: Lower gastrocnemius belly
        (0.275, 0.0565, 0.1265, +0.0325, -0.0600,  0.000),  # L9: Soleus taper
        (0.225, 0.0615, 0.1210, +0.0295, -0.0535,  0.000),  # L10: Achilles/soleus transition
        (0.180, 0.0610, 0.1165, +0.0270, -0.0490,  0.000),  # L11: Slender lower shin
        (0.132, 0.0585, 0.1235, +0.0275, -0.0455,  0.000),  # L12: Proximal ankle deformation loop
        (0.102, 0.0620, 0.1275, +0.0345, -0.0450,  0.000),  # L13: Malleolus ankle joint center
        (0.078, 0.0680, 0.1310, +0.0510, -0.0450,  0.000),  # L14: Distal ankle / talus deformation loop
    ]

    leg_rings: list[list[bmesh.types.BMVert]] = [top_loop]
    prev_ring = top_loop
    for z, x_in, x_out, yf, yb, z_tilt in leg_stations:
        cx = 0.5 * (x_in + x_out)
        rx = 0.5 * (x_out - x_in)
        cy = 0.5 * (yf + yb)
        ry = 0.5 * (yf - yb)
        ring: list[bmesh.types.BMVert] = []
        for j in range(12):
            ang = ang_base[j]
            sa = math.sin(ang)   # +1 outer, -1 inner
            ca = math.cos(ang)   # +1 front, -1 back
            sx_e = math.copysign(abs(sa) ** 0.92, sa)
            cy_e = math.copysign(abs(ca) ** 0.92, ca)
            px = sgn * (cx + rx * sx_e)
            py = cy + ry * cy_e
            pz = z + z_tilt * sa
            v = bm.verts.new((px, py, pz))
            v[reg_layer] = reg_leg
            ring.append(v)

        for j in range(12):
            jn = (j + 1) % 12
            bm.faces.new((prev_ring[j], prev_ring[jn], ring[jn], ring[j]))
        leg_rings.append(ring)
        prev_ring = ring

    # Compact circular Patella Knee Cap centered on 3-ring knee loops L4..L6 (leg_rings[5..7])!
    patella_verts = {
        leg_rings[5][0], leg_rings[5][1], leg_rings[5][2],
        leg_rings[6][0], leg_rings[6][1], leg_rings[6][2],
        leg_rings[7][0], leg_rings[7][1], leg_rings[7][2],
    }
    _inset_rounded_joint_cap(bm, patella_verts, radius_a=0.018, radius_b=0.019, normal_push=0.0032, reg_layer=reg_layer, reg_tag=reg_leg)

    # 13.5-deg toe-out anatomical foot aligned to toned ankle center (x=0.096m)
    toe_out_rad = math.radians(13.5)
    f_fwd = mathutils.Vector((sgn * math.sin(toe_out_rad), math.cos(toe_out_rad), 0.0)).normalized()
    f_out = mathutils.Vector((sgn * math.cos(toe_out_rad), -math.sin(toe_out_rad), 0.0)).normalized()
    heel_anchor = mathutils.Vector((sgn * 0.096, -0.006, 0.0))

    def _foot_pt(fwd_m: float, out_m: float, z_m: float) -> tuple[float, float, float]:
        p = heel_anchor + f_fwd * fwd_m + f_out * out_m
        return (float(p.x), float(p.y), z_m)

    instep_local = [
        (+0.068, -0.015, 0.058),
        (+0.072, +0.001, 0.061),
        (+0.066, +0.018, 0.054),
        (+0.038, +0.033, 0.044),
        (+0.004, +0.032, 0.038),
        (-0.024, +0.028, 0.036),
        (-0.044, +0.018, 0.037),
        (-0.051, +0.000, 0.039),
        (-0.044, -0.018, 0.037),
        (-0.024, -0.027, 0.036),
        (+0.004, -0.027, 0.040),
        (+0.038, -0.025, 0.049),
    ]
    instep: list[bmesh.types.BMVert] = []
    for fm, om, zm in instep_local:
        v = bm.verts.new(_foot_pt(fm, om, zm))
        v[reg_layer] = reg_foot
        instep.append(v)
    for j in range(12):
        jn = (j + 1) % 12
        bm.faces.new((prev_ring[j], prev_ring[jn], instep[jn], instep[j]))

    sole_local = [
        (+0.072, -0.016, 0.000),
        (+0.076, +0.001, 0.000),
        (+0.070, +0.020, 0.000),
        (+0.040, +0.035, 0.000),
        (+0.004, +0.034, 0.000),
        (-0.025, +0.029, 0.000),
        (-0.045, +0.019, 0.000),
        (-0.052, +0.000, 0.000),
        (-0.045, -0.019, 0.000),
        (-0.025, -0.028, 0.000),
        (+0.004, -0.027, 0.000),
        (+0.040, -0.027, 0.000),
    ]
    sole: list[bmesh.types.BMVert] = []
    for fm, om, zm in sole_local:
        v = bm.verts.new(_foot_pt(fm, om, zm))
        v[reg_layer] = reg_foot
        sole.append(v)

    bm.faces.new((sole[1], sole[2], sole[11], sole[0]))
    bm.faces.new((sole[2], sole[3], sole[10], sole[11]))
    bm.faces.new((sole[3], sole[4], sole[9], sole[10]))
    bm.faces.new((sole[4], sole[5], sole[8], sole[9]))
    bm.faces.new((sole[5], sole[6], sole[7], sole[8]))

    for j in (3, 4, 5, 6, 7, 8, 9, 10):
        jn = (j + 1) % 12
        bm.faces.new((instep[j], instep[jn], sole[jn], sole[j]))

    ff_loop = [
        instep[11], instep[0], instep[1], instep[2], instep[3],
        sole[3], sole[2], sole[1], sole[0], sole[11],
    ]

    ball_local = [
        (+0.128, -0.032, 0.030),
        (+0.132, -0.014, 0.035),
        (+0.132, +0.007, 0.035),
        (+0.128, +0.027, 0.030),
        (+0.120, +0.044, 0.023),
        (+0.120, +0.044, 0.000),
        (+0.128, +0.027, 0.000),
        (+0.132, +0.007, 0.000),
        (+0.132, -0.014, 0.000),
        (+0.128, -0.032, 0.000),
    ]
    ball: list[bmesh.types.BMVert] = []
    for fm, om, zm in ball_local:
        v = bm.verts.new(_foot_pt(fm, om, zm))
        v[reg_layer] = reg_foot
        ball.append(v)
    for i in range(10):
        inext = (i + 1) % 10
        bm.faces.new((ff_loop[i], ff_loop[inext], ball[inext], ball[i]))

    toe_local = [
        (+0.175, -0.028, 0.015),
        (+0.181, -0.010, 0.019),
        (+0.179, +0.008, 0.018),
        (+0.171, +0.025, 0.015),
        (+0.159, +0.039, 0.012),
        (+0.159, +0.039, 0.000),
        (+0.171, +0.025, 0.000),
        (+0.179, +0.008, 0.000),
        (+0.181, -0.010, 0.000),
        (+0.175, -0.028, 0.000),
    ]
    toe: list[bmesh.types.BMVert] = []
    for fm, om, zm in toe_local:
        v = bm.verts.new(_foot_pt(fm, om, zm))
        v[reg_layer] = reg_foot
        toe.append(v)
    for i in range(10):
        inext = (i + 1) % 10
        bm.faces.new((ball[i], ball[inext], toe[inext], toe[i]))

    bm.faces.new((toe[0], toe[1], toe[8], toe[9]))
    bm.faces.new((toe[1], toe[2], toe[7], toe[8]))
    bm.faces.new((toe[2], toe[3], toe[6], toe[7]))
    bm.faces.new((toe[3], toe[4], toe[5], toe[6]))

    inner_seam_verts = [r[10] for r in leg_rings] + [instep[10], sole[10]]
    sole_ring_verts = sole + ball[5:] + toe[5:]
    return inner_seam_verts, leg_rings[-1], sole_ring_verts


def _build_body_mesh(mat: bpy.types.Material, arm_obj: bpy.types.Object) -> bpy.types.Object:
    """Create 16-col 100%-quad BodyMesh with unbroken clavicle loop, circular breasts, V-bikini pelvis, & diagonal glutes."""
    bm = bmesh.new()
    reg_layer = bm.verts.layers.int.new("region")

    # 15 rings (T0..T14): T3..T5 host the shoulder sockets, T6..T8 host the circular breasts (leaving T5->T6 as an
    # UNBROKEN upper-pectoral row across the chest just like Front View.jpg!), and T11..T14 sculpt the V-bikini & glutes!
    # (z_lat, rx, yf, yb, z_front_off, z_back_off, spine_groove, glute_cheek_push, reg_tag)
    torso_rings_spec = [
        # Neck (T0..T2): T0 shares exact 0.0mm seam with 7.5-head HeadMesh H0 at Z=1.482m!
        (1.4820, 0.0445, +0.0400, -0.0560,  0.000,  0.000, 0.000, 0.000, REG_NECK),   # T0: flush submental collar
        (1.4500, 0.0475, +0.0380, -0.0635, -0.002, +0.002, 0.001, 0.000, REG_NECK),   # T1: mid cervical deformation loop
        (1.4180, 0.0725, +0.0410, -0.0760, -0.004, +0.004, 0.002, 0.000, REG_NECK),   # T2: neck base / trapezius root
        # Clavicles & Shoulder Socket (T3..T5)
        (1.4180, 0.1550, +0.0620, -0.0850, -0.024, -0.006, 0.004, 0.000, REG_TORSO),  # T3: acromion / manubrium top
        (1.3820, 0.1570, +0.0830, -0.0910, -0.017, -0.004, 0.005, 0.000, REG_TORSO),  # T4: mid shoulder socket / upper pectoral
        (1.3410, 0.1535, +0.1010, -0.0930, -0.002, -0.002, 0.006, 0.000, REG_TORSO),  # T5: unbroken supra-mammary pectoral arch
        # Chest, Ribcage Grid, & Proportional C-Cup Teardrop Breasts (T6..T8)
        (1.3180, 0.1440, +0.1040, -0.0900, -0.002, -0.012, 0.006, 0.000, REG_TORSO),  # T6: upper breast rim / upper latissimus
        (1.2810, 0.1330, +0.1140, -0.0865, -0.012, -0.003, 0.006, 0.000, REG_TORSO),  # T7: mid-chest / nipple-level ribcage
        (1.2250, 0.1145, +0.1345, -0.0580, -0.009, +0.010, 0.005, 0.000, REG_TORSO),  # T8: IMF crease / lower latissimus
        # Ribcage, Natural Hourglass Waist, & High Iliac Taper (T9..T12)
        (1.1900, 0.1060, +0.1350, -0.0435, -0.002, +0.005, 0.005, 0.000, REG_TORSO),  # T9: sub-mammary ribcage loop
        (1.1550, 0.1000, +0.1345, -0.0297,  0.000,  0.000, 0.005, 0.000, REG_TORSO),  # T10: lower ribcage loop
        (1.1220, 0.0975, +0.1325, -0.0195, -0.002,  0.000, 0.005, 0.000, REG_TORSO),  # T11: narrowest waist (19.5cm, WHR 0.57!)
        (1.0780, 0.1085, +0.1305, -0.0380, -0.002, -0.002, 0.006, 0.000, REG_TORSO),  # T12: high iliac taper (Front View.jpg Z=1.078m!)
        # Pelvis: Oblique Front View.jpg Inguinal & Gluteal V-Loops (T13..T15 -> Z=0.840m 50%-height crotch arch!)
        (1.0400, 0.1320, +0.1275, -0.0760, -0.076, -0.045, 0.010, 0.008, REG_TORSO),  # T13: oblique bikini-top / iliac-crest V-loop
        (0.9660, 0.1555, +0.1180, -0.0920, -0.056, -0.030, 0.014, 0.018, REG_TORSO),  # T14: upper-hip flare / pubic-bar / upper-glute loop
        (0.8960, 0.1685, +0.0950, -0.0860, -0.034, -0.034, 0.016, 0.020, REG_TORSO),  # T15: trochanter peak / inguinal-V / glute-peak loop!
    ]

    t_rings: list[list[bmesh.types.BMVert]] = []
    for r_idx, (z_lat, rx, yf, yb, zf_off, zb_off, s_grv, g_push, r_tag) in enumerate(torso_rings_spec):
        ring_v: list[bmesh.types.BMVert] = []
        if r_idx == 0:
            for k in range(16):
                px, py, pz = _neck_collar_point(k * (2.0 * math.pi / 16.0))
                v = bm.verts.new((px, py, pz))
                v[reg_layer] = REG_NECK
                ring_v.append(v)
            t_rings.append(ring_v)
            continue

        yc = (0.48 * yf + 0.22 * yb) if r_idx in (5, 6, 7, 8, 9, 10) else 0.25 * (yf + yb)
        for k in range(16):
            theta = k * (2.0 * math.pi / 16.0)
            sx = math.sin(theta)
            cy = math.cos(theta)
            px = rx * sx
            if cy >= 0.0:
                py = yc + (yf - yc) * (cy ** 0.90)
                pz = z_lat + zf_off * (cy ** 1.35)
            else:
                py = yc - (yc - yb) * ((-cy) ** 0.92)
                pz = z_lat + zb_off * ((-cy) ** 1.35)

            if s_grv != 0.0 and cy < -0.55:
                py += s_grv * (((-cy - 0.55) / 0.45) ** 1.6)

            if g_push != 0.0 and cy < -0.15 and abs(sx) > 0.16:
                cheek = math.sin(min(1.0, (-cy - 0.15) / 0.72) * math.pi * 0.5) * math.sin(min(1.0, abs(sx) / 0.88) * math.pi)
                py -= g_push * max(0.0, cheek)

            v = bm.verts.new((px, py, pz))
            v[reg_layer] = r_tag
            ring_v.append(v)
        t_rings.append(ring_v)

    t0_cap_interior = _cap_16_grid_quads(
        bm, t_rings[0],
        z_mid=1.474, z_center=1.470, y_shift=-0.008,
        rx_inner=0.034, yf_inner=0.035, yb_inner=-0.037,
        reverse=False,
        reg_layer=reg_layer, reg_tag=REG_NECK,
    )

    # Connect T0..T15 with 100% pure quads, skipping ONLY the 2x2 shoulder sockets (r in 3,4; k in 3,4,11,12)!
    for r in range(len(t_rings) - 1):
        r0, r1 = t_rings[r], t_rings[r + 1]
        for k in range(16):
            if r in (3, 4) and k in (3, 4, 11, 12):
                continue
            kn = (k + 1) % 16
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))

    bmesh.ops.delete(bm, geom=[t_rings[4][4], t_rings[4][12]], context="VERTS")

    # Sculpt shoulder socket, aligned chest columns, AND exact Front View.jpg oblique inguinal & gluteal-fold hip V-loops!
    t_rings[13][0].co = mathutils.Vector((0.0, +0.1280, 0.9640))
    t_rings[13][8].co = mathutils.Vector((0.0, -0.0760, 0.9950))
    t_rings[14][0].co = mathutils.Vector((0.0, +0.1180, 0.9100))
    t_rings[14][8].co = mathutils.Vector((0.0, -0.0810, 0.9360))
    t_rings[15][0].co = mathutils.Vector((0.0, +0.0920, 0.8620))
    t_rings[15][8].co = mathutils.Vector((0.0, -0.0650, 0.8620))

    for sgn, k1, k2, k_f, k_m, k_b, k6, k7 in ((1.0, 1, 2, 3, 4, 5, 6, 7), (-1.0, 15, 14, 13, 12, 11, 10, 9)):
        t_rings[2][k1].co.x = sgn * 0.0130
        t_rings[2][k2].co.x = sgn * 0.0520

        t_rings[3][k1].co = mathutils.Vector((sgn * 0.0125, +0.0620, 1.3940))
        t_rings[3][k2].co = mathutils.Vector((sgn * 0.0620, +0.0640, 1.3970))
        t_rings[3][k_f].co = mathutils.Vector((sgn * 0.1420, +0.0320, 1.4160))
        t_rings[3][k_m].co = mathutils.Vector((sgn * 0.1520, -0.0050, 1.4280))
        t_rings[3][k_b].co = mathutils.Vector((sgn * 0.1460, -0.0420, 1.4160))

        t_rings[4][k1].co = mathutils.Vector((sgn * 0.0145, +0.0830, 1.3640))
        t_rings[4][k2].co = mathutils.Vector((sgn * 0.0660, +0.0850, 1.3670))
        t_rings[4][k_f].co = mathutils.Vector((sgn * 0.1440, +0.0420, 1.3850))
        t_rings[4][k_b].co = mathutils.Vector((sgn * 0.1490, -0.0500, 1.3850))

        t_rings[5][k1].co = mathutils.Vector((sgn * 0.0205, +0.1020, 1.3350))
        t_rings[5][k2].co = mathutils.Vector((sgn * 0.0720, +0.1060, 1.3410))
        t_rings[5][k_f].co = mathutils.Vector((sgn * 0.1340, +0.0460, 1.3420))
        t_rings[5][k_m].co = mathutils.Vector((sgn * 0.1540, +0.0080, 1.3400))
        t_rings[5][k_b].co = mathutils.Vector((sgn * 0.1470, -0.0360, 1.3440))

        t_rings[9][k1].co = mathutils.Vector((sgn * 0.0180, +0.1348, 1.1890))
        t_rings[9][k2].co = mathutils.Vector((sgn * 0.0700, +0.1310, 1.1880))
        t_rings[9][k_f].co = mathutils.Vector((sgn * 0.0990, +0.0920, 1.1890))

        t_rings[10][k1].co = mathutils.Vector((sgn * 0.0260, +0.1340, 1.1550))
        t_rings[10][k2].co = mathutils.Vector((sgn * 0.0680, +0.1275, 1.1550))
        t_rings[10][k_f].co = mathutils.Vector((sgn * 0.0940, +0.0880, 1.1550))

        # T12: High iliac waist taper (Z=1.078m in Front View.jpg)
        t_rings[12][k1].co = mathutils.Vector((sgn * 0.0350, +0.1285, 1.0770))
        t_rings[12][k2].co = mathutils.Vector((sgn * 0.0800, +0.1140, 1.0780))
        t_rings[12][k_f].co = mathutils.Vector((sgn * 0.1040, +0.0640, 1.0790))
        t_rings[12][k_m].co = mathutils.Vector((sgn * 0.1085, -0.0020, 1.0800))

        # T13: Oblique bikini-top / iliac-crest V-ring (ASIS at X=0.102, Z=0.994 -> lateral crest at X=0.132, Z=1.042!)
        t_rings[13][k1].co = mathutils.Vector((sgn * 0.0320, +0.1255, 0.9680))
        t_rings[13][k2].co = mathutils.Vector((sgn * 0.1020, +0.1020, 0.9940))
        t_rings[13][k_f].co = mathutils.Vector((sgn * 0.1260, +0.0540, 1.0340))
        t_rings[13][k_m].co = mathutils.Vector((sgn * 0.1320, -0.0040, 1.0420))
        t_rings[13][k_b].co = mathutils.Vector((sgn * 0.1240, -0.0580, 1.0320))
        t_rings[13][k6].co = mathutils.Vector((sgn * 0.0960, -0.0880, 0.9950))
        t_rings[13][k7].co = mathutils.Vector((sgn * 0.0340, -0.0820, 0.9920))

        # T14: Smooth lateral upper-hip flare (Z=0.968m) sweeping diagonally down to Front View.jpg pubic bar (Z=0.910m) & upper glute!
        t_rings[14][k1].co = mathutils.Vector((sgn * 0.0210, +0.1165, 0.9100))
        t_rings[14][k2].co = mathutils.Vector((sgn * 0.0560, +0.1135, 0.9120))
        t_rings[14][k_f].co = mathutils.Vector((sgn * 0.1420, +0.0640, 0.9620))
        t_rings[14][k_m].co = mathutils.Vector((sgn * 0.1555, -0.0040, 0.9680))
        t_rings[14][k_b].co = mathutils.Vector((sgn * 0.1430, -0.0680, 0.9600))
        t_rings[14][k6].co = mathutils.Vector((sgn * 0.0740, -0.1085, 0.9320))
        t_rings[14][k7].co = mathutils.Vector((sgn * 0.0210, -0.0920, 0.9340))

        # T15: Greater trochanter corner (Z=0.896m, X=0.1685m) + inguinal groin V-crease + lower gluteus maximus peak (Y=-0.110m)!
        t_rings[15][k1].co = mathutils.Vector((sgn * 0.0170, +0.0950, 0.8640))
        t_rings[15][k2].co = mathutils.Vector((sgn * 0.0760, +0.1060, 0.8760))
        t_rings[15][k_f].co = mathutils.Vector((sgn * 0.1500, +0.0660, 0.8920))
        t_rings[15][k_m].co = mathutils.Vector((sgn * 0.1685, -0.0030, 0.8960))
        t_rings[15][k_b].co = mathutils.Vector((sgn * 0.1510, -0.0720, 0.8900))
        t_rings[15][k6].co = mathutils.Vector((sgn * 0.0820, -0.1100, 0.8780))
        t_rings[15][k7].co = mathutils.Vector((sgn * 0.0220, -0.0840, 0.8620))

    # Sculpt 100%-quad proportional C-cup teardrop breasts on T6..T8
    t6, t7, t8 = t_rings[6], t_rings[7], t_rings[8]
    perim_L = [t6[1], t6[2], t6[3], t7[3], t8[3], t8[2], t8[1], t7[1]]
    perim_R = [t6[15], t6[14], t6[13], t7[13], t8[13], t8[14], t8[15], t7[15]]
    _sculpt_natural_teardrop_bust(bm, perim_L, t7[2], +1.0, reg_layer)
    _sculpt_natural_teardrop_bust(bm, perim_R, t7[14], -1.0, reg_layer)

    # Build horizontal T-pose arms + 5-finger hands
    t3, t4, t5 = t_rings[3], t_rings[4], t_rings[5]
    socket_L = [t3[3], t3[4], t3[5], t4[5], t5[5], t5[4], t5[3], t4[3]]
    socket_R = [t3[13], t3[12], t3[11], t4[11], t5[11], t5[12], t5[13], t4[13]]
    arm_seam_L, wrist_L, hand_seams_L = _build_arm_and_hand(bm, socket_L, "L", reg_layer)
    arm_seam_R, wrist_R, hand_seams_R = _build_arm_and_hand(bm, socket_R, "R", reg_layer)

    # Pelvis bifurcation at T15 along the classical Z=0.840m 50%-height perineal saddle (matching Front View.jpg!)
    t14 = t_rings[15]
    c_ant = bm.verts.new((0.0, +0.058, 0.843))
    c_mid = bm.verts.new((0.0, +0.012, 0.838))
    c_post = bm.verts.new((0.0, -0.034, 0.842))
    for cv in (c_ant, c_mid, c_post):
        cv[reg_layer] = REG_TORSO

    leg_loop_L = [t14[0], t14[1], t14[2], t14[3], t14[4], t14[5], t14[6], t14[7], t14[8], c_post, c_mid, c_ant]
    leg_loop_R = [t14[0], t14[15], t14[14], t14[13], t14[12], t14[11], t14[10], t14[9], t14[8], c_post, c_mid, c_ant]

    leg_seam_L, ankle_L, sole_L = _build_leg_and_foot(bm, leg_loop_L, "L", reg_layer)
    leg_seam_R, ankle_R, sole_R = _build_leg_and_foot(bm, leg_loop_R, "R", reg_layer)

    bm.edges.ensure_lookup_table()
    back_spine_set = {r[8] for r in t_rings} | {c_ant, c_mid, c_post}
    collar_rim_set = set(t_rings[0])
    neck_base_set = set(t_rings[2])
    bust_l_set, bust_r_set = set(perim_L), set(perim_R)
    sock_l_set, sock_r_set = set(socket_L), set(socket_R)
    wrist_l_set, wrist_r_set = set(wrist_L), set(wrist_R)
    leg_l_set, leg_r_set = set(leg_loop_L), set(leg_loop_R)
    ankle_l_set, ankle_r_set = set(ankle_L), set(ankle_R)
    sole_l_set, sole_r_set = set(sole_L), set(sole_R)
    arm_sl_set, arm_sr_set = set(arm_seam_L), set(arm_seam_R)
    leg_sl_set, leg_sr_set = set(leg_seam_L), set(leg_seam_R)

    hand_edge_set: set[frozenset[bmesh.types.BMVert]] = {
        frozenset((va, vb)) for va, vb in (hand_seams_L + hand_seams_R)
    }

    for e in bm.edges:
        v0, v1 = e.verts[0], e.verts[1]
        if (
            (v0 in back_spine_set and v1 in back_spine_set)
            or (v0 in collar_rim_set and v1 in collar_rim_set)
            or (v0 in neck_base_set and v1 in neck_base_set)
            or (v0 in bust_l_set and v1 in bust_l_set)
            or (v0 in bust_r_set and v1 in bust_r_set)
            or (v0 in sock_l_set and v1 in sock_l_set)
            or (v0 in sock_r_set and v1 in sock_r_set)
            or (v0 in wrist_l_set and v1 in wrist_l_set)
            or (v0 in wrist_r_set and v1 in wrist_r_set)
            or (v0 in leg_l_set and v1 in leg_l_set)
            or (v0 in leg_r_set and v1 in leg_r_set)
            or (v0 in ankle_l_set and v1 in ankle_l_set)
            or (v0 in ankle_r_set and v1 in ankle_r_set)
            or (v0 in sole_l_set and v1 in sole_l_set)
            or (v0 in sole_r_set and v1 in sole_r_set)
            or (v0 in arm_sl_set and v1 in arm_sl_set)
            or (v0 in arm_sr_set and v1 in arm_sr_set)
            or (v0 in leg_sl_set and v1 in leg_sl_set)
            or (v0 in leg_sr_set and v1 in leg_sr_set)
            or (frozenset((v0, v1)) in hand_edge_set)
        ):
            e.seam = True

    collar_verts = set(t_rings[0]) | set(t0_cap_interior)
    body_obj, seam_vert_indices, vert_regions, expected_body_polys = _finalize_bmesh_to_object(
        bm, "BodyMesh", mat, arm_obj, collar_verts=collar_verts, reg_layer=reg_layer
    )

    _assign_body_weights(body_obj, vert_regions, seam_vert_indices, arm_obj)
    _assert_mirror_evaluated_mesh(body_obj, arm_obj, expected_body_polys)
    return body_obj


def _project_t(pt: mathutils.Vector, p0: mathutils.Vector, p1: mathutils.Vector) -> float:
    seg = p1 - p0
    len_sq = seg.length_squared
    if len_sq < 1e-8:
        return 0.0
    return float((pt - p0).dot(seg) / len_sq)


def _assign_body_weights(
    body_obj: bpy.types.Object,
    vert_regions: list[int],
    seam_vert_indices: set[int],
    arm_obj: bpy.types.Object,
) -> None:
    bone_names = [
        "Hips", "Spine", "Chest", "Neck", "Head",
        "Shoulder.L", "UpperArm.L", "LowerArm.L", "Hand.L",
        "Thumb.L", "Index.L", "Middle.L", "Ring.L", "Pinky.L",
        "Shoulder.R", "UpperArm.R", "LowerArm.R", "Hand.R",
        "Thumb.R", "Index.R", "Middle.R", "Ring.R", "Pinky.R",
        "UpperLeg.L", "LowerLeg.L", "Foot.L", "Toe.L",
        "UpperLeg.R", "LowerLeg.R", "Foot.R", "Toe.R",
    ]
    vgroups = {bname: body_obj.vertex_groups.new(name=bname) for bname in bone_names}
    bones = arm_obj.data.bones

    for v in body_obj.data.vertices:
        reg = vert_regions[v.index]
        p = v.co
        x, y, z = float(p.x), float(p.y), float(p.z)
        ax = abs(x)
        s_lr = "L" if x >= 0.0 else "R"
        weights: dict[str, float] = {}

        if v.index in seam_vert_indices:
            weights["Head"] = 0.70
            weights["Neck"] = 0.30
        elif reg == REG_NECK:
            if z < 1.430:
                t = _smoothstep(1.405, 1.430, z)
                weights["Chest"] = 1.0 - t
                weights["Neck"] = t
            else:
                h_w = _smoothstep(1.430, 1.480, z) * 0.30
                weights["Neck"] = 1.0 - h_w
                if h_w > 1e-4:
                    weights["Head"] = h_w
        elif reg == REG_TORSO:
            if z <= 0.915:
                z_leg = 1.0 - _smoothstep(0.740, 0.915, z)
                lat_gate = _smoothstep(0.015, 0.085, ax)
                leg_w = z_leg * lat_gate * 0.62
                weights["Hips"] = 1.0 - leg_w
                if leg_w > 1e-4:
                    weights[f"UpperLeg.{s_lr}"] = leg_w
            elif z < 1.055:
                t = _smoothstep(0.960, 1.055, z)
                weights["Hips"] = 1.0 - t
                weights["Spine"] = t
            elif z < 1.145:
                weights["Spine"] = 1.0
            elif z < 1.245:
                t = _smoothstep(1.145, 1.245, z)
                weights["Spine"] = 1.0 - t
                weights["Chest"] = t
            else:
                if ax > 0.115 and z >= 1.320:
                    s_t = _smoothstep(0.115, 0.156, ax) * 0.46
                    weights["Chest"] = 1.0 - s_t
                    weights[f"Shoulder.{s_lr}"] = s_t
                elif z >= 1.400 and ax < 0.095:
                    t = _smoothstep(1.398, 1.430, z) * 0.50
                    weights["Chest"] = 1.0 - t
                    weights["Neck"] = t
                else:
                    weights["Chest"] = 1.0

        elif reg in (REG_ARM_L, REG_ARM_R):
            s = "L" if reg == REG_ARM_L else "R"
            b_ua = bones[f"UpperArm.{s}"]
            b_la = bones[f"LowerArm.{s}"]
            t_ua = _project_t(p, b_ua.head_local, b_ua.tail_local)
            t_la = _project_t(p, b_la.head_local, b_la.tail_local)
            if t_ua < 0.16:
                w = _smoothstep(-0.08, 0.16, t_ua)
                weights[f"Shoulder.{s}"] = 1.0 - w
                weights[f"UpperArm.{s}"] = w
            elif t_ua < 0.84:
                weights[f"UpperArm.{s}"] = 1.0
            elif t_la < 0.16:
                w = _smoothstep(0.84, 1.14, t_ua)
                weights[f"UpperArm.{s}"] = 1.0 - w
                weights[f"LowerArm.{s}"] = w
            elif t_la < 0.88:
                weights[f"LowerArm.{s}"] = 1.0
            else:
                w = _smoothstep(0.88, 1.04, t_la)
                weights[f"LowerArm.{s}"] = 1.0 - w
                weights[f"Hand.{s}"] = w

        elif reg in (REG_PALM_L, REG_PALM_R):
            s = "L" if reg == REG_PALM_L else "R"
            b_h = bones[f"Hand.{s}"]
            t_h = _project_t(p, b_h.head_local, b_h.tail_local)
            if t_h < 0.25:
                w = _smoothstep(-0.08, 0.25, t_h)
                weights[f"LowerArm.{s}"] = 1.0 - w
                weights[f"Hand.{s}"] = w
            else:
                weights[f"Hand.{s}"] = 1.0

        elif reg in (
            REG_THUMB_L, REG_INDEX_L, REG_MIDDLE_L, REG_RING_L, REG_PINKY_L,
            REG_THUMB_R, REG_INDEX_R, REG_MIDDLE_R, REG_RING_R, REG_PINKY_R,
        ):
            fmap = {
                REG_THUMB_L: ("Thumb.L", "Hand.L"),
                REG_INDEX_L: ("Index.L", "Hand.L"),
                REG_MIDDLE_L: ("Middle.L", "Hand.L"),
                REG_RING_L: ("Ring.L", "Hand.L"),
                REG_PINKY_L: ("Pinky.L", "Hand.L"),
                REG_THUMB_R: ("Thumb.R", "Hand.R"),
                REG_INDEX_R: ("Index.R", "Hand.R"),
                REG_MIDDLE_R: ("Middle.R", "Hand.R"),
                REG_RING_R: ("Ring.R", "Hand.R"),
                REG_PINKY_R: ("Pinky.R", "Hand.R"),
            }
            fname, hname = fmap[reg]
            b_f = bones[fname]
            t_f = _project_t(p, b_f.head_local, b_f.tail_local)
            w_f = 0.42 + 0.58 * _smoothstep(-0.10, 0.30, t_f)
            weights[fname] = w_f
            if 1.0 - w_f > 1e-4:
                weights[hname] = 1.0 - w_f

        elif reg in (REG_LEG_L, REG_LEG_R):
            s = "L" if reg == REG_LEG_L else "R"
            if z > 0.720:
                z_leg = 1.0 - _smoothstep(0.720, 0.915, z)
                lat_gate = _smoothstep(0.015, 0.085, ax)
                leg_w = max(0.35, z_leg * (0.45 + 0.55 * lat_gate))
                weights[f"UpperLeg.{s}"] = leg_w
                if 1.0 - leg_w > 1e-4:
                    weights["Hips"] = 1.0 - leg_w
            elif z > 0.555:
                weights[f"UpperLeg.{s}"] = 1.0
            elif z > 0.430:
                t = _smoothstep(0.430, 0.555, z)
                weights[f"UpperLeg.{s}"] = t
                weights[f"LowerLeg.{s}"] = 1.0 - t
            elif z > 0.125:
                weights[f"LowerLeg.{s}"] = 1.0
            else:
                t = _smoothstep(0.068, 0.125, z)
                weights[f"LowerLeg.{s}"] = t
                weights[f"Foot.{s}"] = 1.0 - t

        elif reg in (REG_FOOT_L, REG_FOOT_R):
            s = "L" if reg == REG_FOOT_L else "R"
            b_ft = bones[f"Foot.{s}"]
            t_ft = _project_t(p, b_ft.head_local, b_ft.tail_local)
            if z > 0.044 and t_ft < 0.45:
                t = _smoothstep(0.036, 0.062, z) * 0.40
                weights[f"LowerLeg.{s}"] = t
                weights[f"Foot.{s}"] = 1.0 - t
            elif t_ft < 0.88:
                weights[f"Foot.{s}"] = 1.0
            else:
                t = _smoothstep(0.88, 1.18, t_ft)
                weights[f"Foot.{s}"] = 1.0 - t
                weights[f"Toe.{s}"] = t

        cleaned = {k: val for k, val in weights.items() if val > 1e-4}
        total = sum(cleaned.values())
        assert total > 1e-6, f"Unweighted vertex {v.index} at {v.co} reg={reg}"
        for k, val in cleaned.items():
            vgroups[k].add([v.index], val / total, "REPLACE")


def _build_armature() -> bpy.types.Object:
    arm_data = bpy.data.armatures.new(name="Armature")
    arm_obj = bpy.data.objects.new(name="Armature", object_data=arm_data)
    bpy.context.collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_data.edit_bones

    def _add_bone(
        name: str,
        head: tuple[float, float, float],
        tail: tuple[float, float, float],
        parent_name: str | None,
        connect: bool,
        roll_target: tuple[float, float, float],
    ) -> None:
        eb = ebones.new(name)
        eb.head = mathutils.Vector(head)
        eb.tail = mathutils.Vector(tail)
        eb.use_deform = True
        if parent_name is not None:
            eb.parent = ebones[parent_name]
            eb.use_connect = connect
        eb.align_roll(mathutils.Vector(roll_target))

    _add_bone("Hips", (0.0, 0.008, 0.875), (0.0, 0.025, 1.010), None, False, (0.0, -1.0, 0.0))
    _add_bone("Spine", (0.0, 0.025, 1.010), (0.0, 0.032, 1.165), "Hips", True, (0.0, -1.0, 0.0))
    _add_bone("Chest", (0.0, 0.032, 1.165), NECK_BASE_POS, "Spine", True, (0.0, -1.0, 0.0))
    _add_bone("Neck", NECK_BASE_POS, NECK_TOP_POS, "Chest", True, (0.0, -1.0, 0.0))
    _add_bone("Head", NECK_TOP_POS, HEAD_TOP_POS, "Neck", True, (0.0, -1.0, 0.0))

    for s, sgn in (("L", 1.0), ("R", -1.0)):
        sh_h = (sgn * SHOULDER_HEAD_L[0], SHOULDER_HEAD_L[1], SHOULDER_HEAD_L[2])
        ua_h = (sgn * UPPER_ARM_HEAD_L[0], UPPER_ARM_HEAD_L[1], UPPER_ARM_HEAD_L[2])
        el_p = (sgn * ELBOW_POS_L[0], ELBOW_POS_L[1], ELBOW_POS_L[2])
        wr_p = (sgn * WRIST_POS_L[0], WRIST_POS_L[1], WRIST_POS_L[2])

        wrist_v = mathutils.Vector(wr_p)
        h_dir = mathutils.Vector((sgn * HAND_FWD_DIR_L.x, HAND_FWD_DIR_L.y, HAND_FWD_DIR_L.z)).normalized()
        h_dorsal = mathutils.Vector((0.0, -0.010, 1.000)).normalized()
        h_dorsal = (h_dorsal - h_dir * h_dorsal.dot(h_dir)).normalized()
        h_radial = h_dorsal.cross(h_dir).normalized()
        if h_radial.y < 0.0:
            h_radial = -h_radial
        hand_tail = wrist_v + h_dir * 0.070

        _add_bone(f"Shoulder.{s}", sh_h, ua_h, "Chest", False, (0.0, -1.0, 0.0))
        _add_bone(f"UpperArm.{s}", ua_h, el_p, f"Shoulder.{s}", True, (0.0, -1.0, 0.0))
        _add_bone(f"LowerArm.{s}", el_p, wr_p, f"UpperArm.{s}", True, (0.0, -1.0, 0.0))
        _add_bone(f"Hand.{s}", wr_p, tuple(hand_tail), f"LowerArm.{s}", True, (0.0, -1.0, 0.0))

        t_head = wrist_v + h_dir * 0.032 + h_radial * 0.026 - h_dorsal * 0.004
        t_tail = t_head + (h_dir * 0.68 + h_radial * 0.65 - h_dorsal * 0.30).normalized() * 0.056
        _add_bone(f"Thumb.{s}", tuple(t_head), tuple(t_tail), f"Hand.{s}", False, (0.0, -1.0, 0.0))

        kn_c = wrist_v + h_dir * 0.074
        for fname, rad_off, flen, sp_deg in (
            ("Index", +0.025, 0.082, +3.5),
            ("Middle", +0.009, 0.092, +0.8),
            ("Ring", -0.008, 0.084, -2.2),
            ("Pinky", -0.024, 0.066, -6.0),
        ):
            sp = math.radians(sp_deg)
            f_dir = (h_dir * math.cos(sp) + h_radial * math.sin(sp) - h_dorsal * 0.03).normalized()
            fh = kn_c + h_radial * rad_off
            ft = fh + f_dir * flen
            _add_bone(f"{fname}.{s}", tuple(fh), tuple(ft), f"Hand.{s}", False, (0.0, -1.0, 0.0))

        hp = (sgn * HIP_JOINT_L[0], HIP_JOINT_L[1], HIP_JOINT_L[2])
        kn = (sgn * KNEE_JOINT_L[0], KNEE_JOINT_L[1], KNEE_JOINT_L[2])
        ak = (sgn * ANKLE_JOINT_L[0], ANKLE_JOINT_L[1], ANKLE_JOINT_L[2])
        bl = (sgn * BALL_JOINT_L[0], BALL_JOINT_L[1], BALL_JOINT_L[2])
        tp = (sgn * TOE_TIP_JOINT_L[0], TOE_TIP_JOINT_L[1], TOE_TIP_JOINT_L[2])

        _add_bone(f"UpperLeg.{s}", hp, kn, "Hips", False, (0.0, -1.0, 0.0))
        _add_bone(f"LowerLeg.{s}", kn, ak, f"UpperLeg.{s}", True, (0.0, -1.0, 0.0))
        _add_bone(f"Foot.{s}", ak, bl, f"LowerLeg.{s}", True, (0.0, 0.0, 1.0))
        _add_bone(f"Toe.{s}", bl, tp, f"Foot.{s}", True, (0.0, 0.0, 1.0))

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


def _build_animations(arm_obj: bpy.types.Object, body_obj: bpy.types.Object) -> None:
    arm_obj.animation_data_create()
    rest_hand_l_y = arm_obj.data.bones["Hand.L"].tail_local.y

    act_idle = bpy.data.actions.new(name="Idle")
    act_idle.use_fake_user = True
    arm_obj.animation_data.action = act_idle

    for frame, breath in ((0, 0.0), (24, 1.0), (48, 0.0)):
        _reset_pose(arm_obj)
        _set_loc(arm_obj, "Hips", 0.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Spine", 1.0 - 0.6 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", -1.8 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", 1.0 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 0.0, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -5.0 - 0.5 * breath, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 5.0 + 0.5 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", -4.0, 12.0, -64.0 - 0.8 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", -4.0, -12.0, 64.0 + 0.8 * breath, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -24.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -24.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", 0.0, -6.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", 0.0, 6.0, 0.0, frame)

        for s in ("L", "R"):
            _set_rot_deg(arm_obj, f"UpperLeg.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"LowerLeg.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Foot.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Toe.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Thumb.{s}", 0.0, 0.0, -10.0 if s == "L" else 10.0, frame)
            _set_rot_deg(arm_obj, f"Index.{s}", 0.0, 0.0, -12.0 if s == "L" else 12.0, frame)
            _set_rot_deg(arm_obj, f"Middle.{s}", 0.0, 0.0, -15.0 if s == "L" else 15.0, frame)
            _set_rot_deg(arm_obj, f"Ring.{s}", 0.0, 0.0, -18.0 if s == "L" else 18.0, frame)
            _set_rot_deg(arm_obj, f"Pinky.{s}", 0.0, 0.0, -22.0 if s == "L" else 22.0, frame)

        if frame == 0:
            bpy.context.view_layer.update()
            hand_l_pose = arm_obj.pose.bones["Hand.L"].tail
            assert hand_l_pose.y > rest_hand_l_y + 0.03, (
                f"Expected Idle Hand.L tail forward of rest ({rest_hand_l_y:.3f}), got {hand_l_pose.y:.3f}"
            )
            assert 0.72 <= hand_l_pose.z <= 1.08, (
                f"Expected Idle Hand.L tail Z near hip level [0.72, 1.08], got {hand_l_pose.z:.3f}"
            )

    act_walk = bpy.data.actions.new(name="Walk")
    act_walk.use_fake_user = True
    arm_obj.animation_data.action = act_walk

    hips_inv = arm_obj.data.bones["Hips"].matrix_local.to_3x3().inverted()
    walk_keys = [
        (0,  -0.010,  4.5, -5.5, -20.0,  8.0,  -2.0,  0.0,  16.0, 16.0, 16.0, 14.0,  24.0, -10.0, -18.0, -30.0),
        (6,   0.005,  0.0,  0.0,   0.0,  4.0,   4.0,  0.0, -16.0, 40.0, 28.0,  0.0,   2.0, -18.0,   2.0, -18.0),
        (12, -0.010, -4.5,  5.5,  16.0, 16.0,  16.0, 14.0, -20.0,  8.0, -2.0,  0.0, -18.0, -30.0,  24.0, -10.0),
        (18,  0.005,  0.0,  0.0, -16.0, 40.0,  28.0,  0.0,   0.0,  4.0,  4.0,  0.0,   2.0, -18.0,   2.0, -18.0),
        (24, -0.010,  4.5, -5.5, -20.0,  8.0,  -2.0,  0.0,  16.0, 16.0, 16.0, 14.0,  24.0, -10.0, -18.0, -30.0),
    ]

    for (frame, hz, hy, cy, ul_l, ll_l, ft_l, to_l, ul_r, ll_r, ft_r, to_r, ua_lx, la_lx, ua_rx, la_rx) in walk_keys:
        _reset_pose(arm_obj)
        h_loc = hips_inv @ mathutils.Vector((0.0, 0.0, hz))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)
        _set_rot_deg(arm_obj, "Hips", 0.0, hy, 0.0, frame)
        _set_rot_deg(arm_obj, "Spine", 1.5, cy * 0.4, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", 1.2, cy * 0.6, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", -1.2, -cy * 0.5, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", -1.2, -cy * 0.5, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.L", ul_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerLeg.L", ll_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.L", ft_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.L", to_l, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.R", ul_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerLeg.R", ll_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.R", ft_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.R", to_r, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -5.0, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 5.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", ua_lx, 8.0, -63.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", la_lx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", ua_rx, -8.0, 63.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", la_rx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", 0.0, -6.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", 0.0, 6.0, 0.0, frame)

        for s in ("L", "R"):
            _set_rot_deg(arm_obj, f"Thumb.{s}", 0.0, 0.0, -8.0 if s == "L" else 8.0, frame)
            _set_rot_deg(arm_obj, f"Index.{s}", 0.0, 0.0, -10.0 if s == "L" else 10.0, frame)
            _set_rot_deg(arm_obj, f"Middle.{s}", 0.0, 0.0, -13.0 if s == "L" else 13.0, frame)
            _set_rot_deg(arm_obj, f"Ring.{s}", 0.0, 0.0, -16.0 if s == "L" else 16.0, frame)
            _set_rot_deg(arm_obj, f"Pinky.{s}", 0.0, 0.0, -20.0 if s == "L" else 20.0, frame)

    walk_min_z = 999.0
    hand_l_ys: list[float] = []
    for f in range(25):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        eval_obj = body_obj.evaluated_get(deps)
        eval_mesh = eval_obj.to_mesh()
        try:
            f_min_z = min((body_obj.matrix_world @ v.co).z for v in eval_mesh.vertices)
            if f_min_z < walk_min_z:
                walk_min_z = f_min_z
        finally:
            eval_obj.to_mesh_clear()
        hand_l_ys.append(float(arm_obj.pose.bones["Hand.L"].tail.y))

    assert walk_min_z >= -0.005, f"Walk ground penetration: min_z={walk_min_z:.5f} m < -0.005 m"
    assert min(hand_l_ys) < -0.02 and max(hand_l_ys) > 0.14, (
        f"Expected Walk Hand.L Y to swing across Y=0: [{min(hand_l_ys):.3f}, {max(hand_l_ys):.3f}]"
    )
    print(f"WALK_VERIFY_OK min_z={walk_min_z:.5f} hand_y=[{min(hand_l_ys):.3f}, {max(hand_l_ys):.3f}]")

    for act in (act_idle, act_walk):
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


def _frame_3d_viewports_on_character() -> None:
    cam_pos = mathutils.Vector((1.35, 2.35, 1.15))
    target = mathutils.Vector((0.0, 0.0, 0.86))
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
    if bpy.context.active_object is not None and getattr(bpy.context.active_object, "mode", "OBJECT") != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in bpy.data.objects:
        if getattr(obj, "mode", "OBJECT") != "OBJECT":
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.mode_set(mode="OBJECT")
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


def main() -> None:
    user_args: list[str] = []
    if "--" in sys.argv:
        user_args = sys.argv[sys.argv.index("--") + 1 :]
    blend_only = "--blend-only" in user_args
    export_glb_only = "--export-glb-only" in user_args
    allow_modern_blend = "--allow-modern-blend" in user_args

    if export_glb_only:
        assert BLEND_OUT.is_file(), f"Missing master .blend file: {BLEND_OUT}"
        bpy.ops.wm.open_mainfile(filepath=str(BLEND_OUT))
        _export_glb(GLB_OUT)
        return

    if bpy.app.version >= (4, 0, 0) and not allow_modern_blend and BLENDER_36_EXE.is_file():
        clean_env = {
            k: v
            for k, v in os.environ.items()
            if k != "OCIO" and not k.startswith("BLENDER_") and not k.startswith("PYTHON")
        }
        cmd = [
            str(BLENDER_36_EXE),
            "--background",
            "--python-exit-code",
            "1",
            "--python",
            str(Path(__file__).resolve()),
            "--",
            "--blend-only",
        ]
        subprocess.run(cmd, cwd=str(REPO_ROOT), env=clean_env, check=True)
        if not blend_only:
            bpy.ops.wm.open_mainfile(filepath=str(BLEND_OUT))
            _export_glb(GLB_OUT)
        return

    _clear_scene()
    mat = _create_clay_material()
    arm_obj = _build_armature()
    _head_obj = _build_head_mesh(mat, arm_obj)
    body_obj = _build_body_mesh(mat, arm_obj)
    _build_animations(arm_obj, body_obj)
    _frame_3d_viewports_on_character()

    bpy.ops.object.select_all(action="DESELECT")
    body_obj.select_set(True)
    bpy.context.view_layer.objects.active = body_obj

    BLEND_OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_OUT), compress=False)
    print(f"SAVED_BLEND={BLEND_OUT} (blender={bpy.app.version_string}, compress=False)")

    if not blend_only:
        _export_glb(GLB_OUT)


if __name__ == "__main__":
    main()
