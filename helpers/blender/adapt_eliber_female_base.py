"""Deterministic Blender 5.3 adaptation of Lowpolymesh_Eliber.blend for BodyFPS.

Reads `img/Rigged Base Mesh/Lowpolymesh_Eliber.blend` strictly read-only,
adapts scale/orientation/symmetry, silhouette/proportions/topology, Head/Body
collar split with recessed manifold caps, clean [0, 1] UVs, untextured
MatFemaleClay material, 31-bone BodyFPS Armature with deterministic normalized
weights, and Idle/Walk slotted NLA actions, then writes:
  - Tier-1 master: res/models/FemaleBaseMesh.blend (compress=False)
  - Tier-2 runtime: src/Runtime/assets/models/MdlFemaleBase.glb

Attribution:
  Adapted from "Rigged Base Mesh" (BlendSwap #78150) by Eliber, licensed under
  Creative Commons Attribution 3.0 (CC-BY 3.0).

Usage:
  blender.exe --background --python helpers/blender/adapt_eliber_female_base.py
"""

from __future__ import annotations

import math
import sys
from collections import deque
from pathlib import Path

import bmesh
import bpy
import mathutils


REPO_ROOT = Path(__file__).resolve().parents[2]
ELIBER_SRC = REPO_ROOT / "img" / "Rigged Base Mesh" / "Lowpolymesh_Eliber.blend"
BLEND_OUT = REPO_ROOT / "res" / "models" / "FemaleBaseMesh.blend"
GLB_OUT = REPO_ROOT / "src" / "Runtime" / "assets" / "models" / "MdlFemaleBase.glb"

# Semantic region tags preserved across mesh reshaping
SEM_TORSO = 1
SEM_NECK = 2
SEM_HEAD = 3
SEM_SHOULDER = 4
SEM_UPPER_ARM = 5
SEM_LOWER_ARM = 6
SEM_PALM = 7
SEM_THUMB = 8
SEM_INDEX = 9
SEM_MIDDLE = 10
SEM_RING = 11
SEM_PINKY = 12
SEM_UPPER_LEG = 13
SEM_LOWER_LEG = 14
SEM_FOOT = 15

TARGET_HEIGHT_M = 1.70


def _smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 <= edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def _lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * max(0.0, min(1.0, t))


def _orthonormal_frame(axis: mathutils.Vector) -> tuple[mathutils.Vector, mathutils.Vector, mathutils.Vector]:
    """Return (axis_n, fwd_perp, up_perp) matching generate_female_base.py."""
    ax = axis.normalized()
    ref_fwd = mathutils.Vector((0.0, 1.0, 0.0))
    up_perp = ax.cross(ref_fwd)
    if up_perp.length < 1e-4:
        up_perp = ax.cross(mathutils.Vector((1.0, 0.0, 0.0)))
    up_perp.normalize()
    if up_perp.z < 0.0:
        up_perp = -up_perp
    fwd_perp = up_perp.cross(ax).normalized()
    if fwd_perp.y < 0.0:
        fwd_perp = -fwd_perp
    return ax, fwd_perp, up_perp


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
    bsdf.inputs["Base Color"].default_value = (0.72, 0.70, 0.69, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.85
    if "IOR" in bsdf.inputs:
        bsdf.inputs["IOR"].default_value = 1.45
    return mat


def _catmull_rom_y(z: float, pts: list[tuple[float, float]]) -> float:
    """Evaluate smooth C1 piecewise Catmull-Rom / cubic-hermite curve for sagittal profile."""
    if z <= pts[0][0]:
        return pts[0][1]
    if z >= pts[-1][0]:
        return pts[-1][1]
    for i in range(len(pts) - 1):
        z0, y0 = pts[i]
        z1, y1 = pts[i + 1]
        if z0 <= z <= z1:
            t = (z - z0) / max(z1 - z0, 1e-6)
            # Smoothstep blend between linear segments for monotonic overshoot-free C1 curve
            s = t * t * (3.0 - 2.0 * t)
            return y0 + (y1 - y0) * s
    return pts[-1][1]


def _classify_eliber_vertex(v_idx: int, mesh_obj: bpy.types.Object, vg_names: dict[int, str], p_norm: mathutils.Vector) -> int:
    """Determine semantic tag: use Eliber vgroups ONLY for 5 fingers/palm, and clean geometric bounds for limbs/torso."""
    ax = abs(float(p_norm.x))
    z = float(p_norm.z)

    # Finger & palm separation from Eliber's vgroups (strictly restricted to hand x > 0.62)
    if ax > 0.62 and z > 1.25:
        v = mesh_obj.data.vertices[v_idx]
        priority_groups: list[tuple[float, str]] = []
        for g in v.groups:
            gname = vg_names.get(g.group, "")
            if g.weight > 0.05 and gname:
                priority_groups.append((float(g.weight), gname))
        priority_groups.sort(reverse=True)
        for _, gname in priority_groups:
            low = gname.lower()
            if "thumb" in low:
                return SEM_THUMB
            if "index" in low or "intex" in low:
                return SEM_INDEX
            if "middle" in low:
                return SEM_MIDDLE
            if "ring" in low:
                return SEM_RING
            if "little" in low:
                return SEM_PINKY
        return SEM_PALM

    if z >= 1.471:
        return SEM_HEAD
    if z >= 1.405 and ax < 0.115:
        return SEM_NECK
    if ax >= 0.45 and z > 1.25:
        return SEM_LOWER_ARM
    if ax >= 0.215 and z > 1.25:
        return SEM_UPPER_ARM
    if ax >= 0.175 and z > 1.28:
        return SEM_SHOULDER
    if z < 0.095:
        return SEM_FOOT
    if z < 0.46:
        return SEM_LOWER_LEG
    if z < 0.77:
        return SEM_UPPER_LEG
    return SEM_TORSO


def _neck_collar_point_8(k: int) -> mathutils.Vector:
    """Shared 8-vert anatomical collar ring (k=0 at +Y front, CCW around +Z)."""
    theta = k * (2.0 * math.pi / 8.0)
    sx = math.sin(theta)
    cy = math.cos(theta)
    rx = 0.043
    yf = 0.048
    yb = -0.036
    yc = 0.006
    x = rx * sx
    y = (yc + (yf - yc) * cy) if cy >= 0.0 else (yc + (yc - yb) * cy)
    z = 1.464 - 0.005 * cy
    return mathutils.Vector((x, y, z))


def _cap_8_grid_quads(
    bm: bmesh.types.BMesh,
    ring8: list[bmesh.types.BMVert],
    z_center: float,
    y_center: float,
    reverse: bool,
    sem_layer: bmesh.types.BMLayerItem | None = None,
    sem_tag: int = SEM_TORSO,
    collar_layer: bmesh.types.BMLayerItem | None = None,
) -> list[bmesh.types.BMVert]:
    """Cap an 8-vert ring (k=0 at +Y front, CCW: 0:+Y, 1:+X+Y, 2:+X, 3:+X-Y, 4:-Y, 5:-X-Y, 6:-X, 7:-X+Y) with 4 pure quads."""
    c_vert = bm.verts.new((0.0, y_center, z_center))
    if sem_layer is not None:
        c_vert[sem_layer] = sem_tag
    if collar_layer is not None:
        c_vert[collar_layer] = 1

    # 2x2 grid corners: TL=ring8[7], T=ring8[0], TR=ring8[1], R=ring8[2], BR=ring8[3], B=ring8[4], BL=ring8[5], L=ring8[6]
    quads = [
        (ring8[6], c_vert, ring8[0], ring8[7]),
        (c_vert, ring8[2], ring8[1], ring8[0]),
        (ring8[5], ring8[4], c_vert, ring8[6]),
        (ring8[4], ring8[3], ring8[2], c_vert),
    ]
    for q in quads:
        if reverse:
            bm.faces.new((q[0], q[3], q[2], q[1]))
        else:
            bm.faces.new(q)
    return [c_vert]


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
) -> list[bmesh.types.BMVert]:
    """Cap a 16-vert ring (k=0 +Y, CCW around +Z: k=4 +X, k=8 -Y, k=12 -X) with a 4x4 all-quad grid."""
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
                px *= 0.78
                py = y_shift + (py - y_shift) * 0.78
            v = bm.verts.new((px, py, pz))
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


def _assert_clean_manifold_and_symmetry(bm: bmesh.types.BMesh, mesh_name: str) -> None:
    """Verify strict 2-manifold, non-degenerate, outward-normal, and X-mirror symmetry."""
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    wire_edges = [e.index for e in bm.edges if e.is_wire]
    boundary_edges = [e.index for e in bm.edges if e.is_boundary]
    gt2_edges = [e.index for e in bm.edges if len(e.link_faces) > 2]
    zero_len_edges = [e.index for e in bm.edges if e.calc_length() < 1e-6]
    degen_faces = [f.index for f in bm.faces if f.calc_area() < 1e-8]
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

    orig_normals = [f.normal.copy() for f in bm.faces]
    bm_chk = bm.copy()
    bmesh.ops.recalc_face_normals(bm_chk, faces=list(bm_chk.faces))
    bm_chk.faces.ensure_lookup_table()
    flipped = sum(1 for on, cf in zip(orig_normals, bm_chk.faces) if on.dot(cf.normal) < 0.0)
    bm_chk.free()
    assert flipped == 0, f"{mesh_name}: {flipped} faces flipped relative to recalc_face_normals"

    coords = [v.co for v in bm.verts]
    max_sym_err = 0.0
    for p in coords:
        target = mathutils.Vector((-p.x, p.y, p.z))
        err = min((q - target).length for q in coords)
        if err > max_sym_err:
            max_sym_err = err
    assert max_sym_err < 1e-4, f"{mesh_name}: X-mirror symmetry error {max_sym_err:.6f} m >= 1e-4 m"


def _unwrap_object_uvs(obj: bpy.types.Object) -> None:
    """Unwrap UVs cleanly into [0, 1] UVMap with zero degenerate or flipped UV triangles."""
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

    mesh.update()
    uv_layer = mesh.uv_layers["UVMap"]
    mesh.calc_loop_triangles()

    def _uv_stats() -> tuple[int, int]:
        uv_l = mesh.uv_layers["UVMap"]
        z_cnt = 0
        f_cnt = 0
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
        # Fallback: conformal unwrap or smart UV project guarantees non-overlapping, unflipped [0, 1] islands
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

    if zero_area > 0 or flipped > 0:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.015)
        bpy.ops.uv.pack_islands(margin=0.012)
        bpy.ops.object.mode_set(mode="OBJECT")
        bpy.ops.object.select_all(action="DESELECT")
        mesh.calc_loop_triangles()
        zero_area, flipped = _uv_stats()

    for uv_elem in uv_layer.data:
        u, v = float(uv_elem.uv.x), float(uv_elem.uv.y)
        assert math.isfinite(u) and math.isfinite(v), f"{obj.name}: non-finite UV ({u}, {v})"
        assert 0.0 <= u <= 1.0 and 0.0 <= v <= 1.0, f"{obj.name}: OOB UV ({u}, {v})"

    assert zero_area == 0, f"{obj.name}: found {zero_area} zero-area UV triangles"
    assert flipped == 0, f"{obj.name}: found {flipped} flipped UV triangles"


def _build_head_mesh_from_collar(
    mat: bpy.types.Material,
    arm_obj: bpy.types.Object,
) -> bpy.types.Object:
    """Build smooth 1:7.5 oval HeadMesh anchored directly to the shared 8-vert Eliber neck collar."""
    bm = bmesh.new()

    # H0: exact 8-vert collar ring (k=0 +Y, CCW around +Z)
    h0 = [bm.verts.new(_neck_collar_point_8(k)) for k in range(8)]

    # Cap H0 bottom with recessed 2x2 all-quad dish strictly INSIDE HeadMesh (Z >= 1.475)
    h0_cap = _cap_8_grid_quads(bm, h0, z_center=1.477, y_center=0.006, reverse=True)

    # H1..H6: 16-vert ~1:7.5 oval cranium rings (chin ~1.475..1.700 = 0.225m, width ~0.148m)
    # (z_base, rx, yf, yb, yc, chin_x_taper, flat_face_s, z_slope)
    rings_spec = [
        (1.484, 0.052, 0.068, -0.048, 0.006, 0.78, 0.55, -0.009),  # H1: delicate 1:7.5 chin & jawline
        (1.522, 0.064, 0.082, -0.072, 0.003, 0.88, 0.88, -0.004),  # H2: lower face / cheeks
        (1.568, 0.073, 0.085, -0.090, 0.000, 0.94, 0.96, 0.000),   # H3: eye line (~1.57m) / occiput
        (1.612, 0.074, 0.081, -0.092, -0.003, 0.98, 0.90, 0.000),  # H4: forehead
        (1.655, 0.064, 0.065, -0.080, -0.005, 1.00, 0.25, 0.000),  # H5: upper cranium
        (1.686, 0.038, 0.038, -0.050, -0.005, 1.00, 0.00, 0.000),  # H6: upper crown
    ]

    rings16: list[list[bmesh.types.BMVert]] = []
    for z, rx, yf, yb, yc, chin_taper, flat_s, z_slope in rings_spec:
        ring: list[bmesh.types.BMVert] = []
        for k in range(16):
            theta = k * (2.0 * math.pi / 16.0)
            sx = math.sin(theta)
            cy = math.cos(theta)
            x = rx * sx
            if cy >= 0.0:
                y = yc + (yf - yc) * cy
                if cy > 0.35:
                    x *= chin_taper + (1.0 - chin_taper) * (1.0 - cy)
                if flat_s > 0.0 and cy > 0.45:
                    plane_y = yf - 0.005 * (x / max(rx, 1e-4)) ** 2
                    y = y * (1.0 - flat_s) + plane_y * flat_s
            else:
                y = yc + (yc - yb) * cy
            pz = z + z_slope * cy
            ring.append(bm.verts.new((x, y, pz)))
        rings16.append(ring)

    # Pure-quad 8 -> 16 transition from h0 (8 verts) to rings16[0] (16 verts)
    h1 = rings16[0]

    def _add_1to3_quad_fan(va: bmesh.types.BMVert, vb: bmesh.types.BMVert, vc0: bmesh.types.BMVert, vc1: bmesh.types.BMVert, vc2: bmesh.types.BMVert, vc3: bmesh.types.BMVert) -> None:
        p1 = va.co.lerp(vc1.co, 0.50)
        p2 = vb.co.lerp(vc2.co, 0.50)
        # Smooth submental curve (avoid flat horizontal shelf under the chin)
        for p in (p1, p2):
            if p.y > 0.025:
                p.y -= 0.003
                p.z -= 0.002
            else:
                p.z += 0.002
        vp1 = bm.verts.new(p1)
        vp2 = bm.verts.new(p2)
        bm.faces.new((va, vb, vp2, vp1))
        bm.faces.new((va, vp1, vc1, vc0))
        bm.faces.new((vp1, vp2, vc2, vc1))
        bm.faces.new((vp2, vb, vc3, vc2))

    # Map H0[0..7] -> H1[0..15]:
    # 0->0, (0,1)->0..3, 1->3, (1,2)->3..4, 2->4, (2,3)->4..5, 3->5, (3,4)->5..8,
    # 4->8, (4,5)->8..11, 5->11, (5,6)->11..12, 6->12, (6,7)->12..13, 7->13, (7,0)->13..0
    _add_1to3_quad_fan(h0[0], h0[1], h1[0], h1[1], h1[2], h1[3])
    bm.faces.new((h0[1], h0[2], h1[4], h1[3]))
    bm.faces.new((h0[2], h0[3], h1[5], h1[4]))
    _add_1to3_quad_fan(h0[3], h0[4], h1[5], h1[6], h1[7], h1[8])
    _add_1to3_quad_fan(h0[4], h0[5], h1[8], h1[9], h1[10], h1[11])
    bm.faces.new((h0[5], h0[6], h1[12], h1[11]))
    bm.faces.new((h0[6], h0[7], h1[13], h1[12]))
    _add_1to3_quad_fan(h0[7], h0[0], h1[13], h1[14], h1[15], h1[0])

    # Connect rings16[0..5]
    for r_idx in range(len(rings16) - 1):
        r0 = rings16[r_idx]
        r1 = rings16[r_idx + 1]
        for k in range(16):
            kn = (k + 1) % 16
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))

    # Cap crown H6 with 4x4 all-quad dome up to Z = 1.700
    _cap_16_grid_quads(
        bm, rings16[-1],
        z_mid=1.695, z_center=1.700, y_shift=-0.005,
        rx_inner=0.030, yf_inner=0.030, yb_inner=-0.034,
        reverse=False,
    )

    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    _assert_clean_manifold_and_symmetry(bm, "HeadMesh")

    # Mark UV seams: collar rim + back sagittal seam
    bm.edges.ensure_lookup_table()
    h0_set = set(h0)
    back_set = {h0[4]} | {r[8] for r in rings16}
    for e in bm.edges:
        v0, v1 = e.verts[0], e.verts[1]
        if (v0 in h0_set and v1 in h0_set) or (v0 in back_set and v1 in back_set):
            e.seam = True

    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    collar_vert_indices = {v.index for v in h0} | {v.index for v in h0_cap}

    mesh = bpy.data.meshes.new("HeadMesh")
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = False

    head_obj = bpy.data.objects.new("HeadMesh", mesh)
    bpy.context.collection.objects.link(head_obj)
    head_obj.data.materials.append(mat)
    head_obj.parent = arm_obj
    _unwrap_object_uvs(head_obj)

    arm_mod = head_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True

    vg_head = head_obj.vertex_groups.new(name="Head")
    vg_neck = head_obj.vertex_groups.new(name="Neck")
    for v in head_obj.data.vertices:
        if v.index in collar_vert_indices:
            vg_head.add([v.index], 0.70, "REPLACE")
            vg_neck.add([v.index], 0.30, "REPLACE")
        else:
            vg_head.add([v.index], 1.0, "REPLACE")

    return head_obj


def _reshape_eliber_body(bm: bmesh.types.BMesh, sem_layer: bmesh.types.BMLayerItem, collar_layer: bmesh.types.BMLayerItem) -> None:
    """Reshape Eliber's BodyMesh proportions, silhouette, stance, bust, and A-pose arms."""
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # 1. Insert clean 100%-quad horizontal loops across iliac crest (cuts=2) and mid-waist (cuts=1)
    # BEFORE building mirror_pairs or reshaping, so all new vertices are tracked symmetrically.
    def _walk_quad_ring(start_edge: bmesh.types.BMEdge) -> tuple[list[bmesh.types.BMEdge], bool]:
        ring = [start_edge]
        visited_faces: set[bmesh.types.BMFace] = set()
        cur_e = start_edge
        while True:
            next_f = None
            for f in cur_e.link_faces:
                if f not in visited_faces:
                    next_f = f
                    break
            if next_f is None or len(next_f.verts) != 4:
                return ring, False
            visited_faces.add(next_f)
            v_set = set(cur_e.verts)
            opp = [e for e in next_f.edges if len(set(e.verts) & v_set) == 0]
            if not opp:
                return ring, False
            cur_e = opp[0]
            if cur_e == start_edge:
                return ring, True
            ring.append(cur_e)

    def _find_v(x: float, y: float, z: float) -> bmesh.types.BMVert:
        return min(bm.verts, key=lambda v: (v.co - mathutils.Vector((x, y, z))).length)

    def _get_edge(va: bmesh.types.BMVert, vb: bmesh.types.BMVert) -> bmesh.types.BMEdge:
        for e in va.link_edges:
            if e.other_vert(va) == vb:
                return e
        raise RuntimeError(f"Missing edge between {va.index} and {vb.index}")

    # 1a) Iliac closed ring (12 edges around Z in [0.933, 1.020], cuts=2 -> 2 clean loops)
    iliac_fe = [
        e for e in bm.edges
        if abs(e.verts[0].co.x) < 1e-3 and abs(e.verts[1].co.x) < 1e-3
        and e.verts[0].co.y > 0.05 and e.verts[1].co.y > 0.05
        and 0.92 <= min(v.co.z for v in e.verts) <= 0.95
    ][0]
    iliac_ring, iliac_closed = _walk_quad_ring(iliac_fe)
    assert iliac_closed and len(iliac_ring) == 12, f"Expected 12-edge closed iliac ring, got {len(iliac_ring)}"
    bmesh.ops.subdivide_edges(bm, edges=iliac_ring, cuts=2)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # 1b) Waist band cut (Z in [1.02, 1.14]): split 8 vertical edges + 3-quad corner split on back poles (100% quads!)
    v_66 = _find_v(0.0, 0.115, 1.020)
    v_542 = _find_v(0.0, 0.108, 1.138)
    v_456 = _find_v(0.104, 0.089, 1.019)
    v_1536 = _find_v(0.100, 0.093, 1.147)
    v_60 = _find_v(0.139, 0.000, 1.018)
    v_1328 = _find_v(0.123, 0.000, 1.125)
    v_613 = _find_v(0.133, -0.057, 1.001)
    v_1537 = _find_v(0.065, -0.051, 1.127)
    v_557 = _find_v(0.066, -0.084, 0.976)
    v_32 = _find_v(0.110, -0.084, 0.956)
    v_65 = _find_v(0.0, -0.084, 0.983)
    v_1315 = _find_v(0.0, -0.055, 1.129)
    v_1085 = _find_v(-0.104, 0.089, 1.019)
    v_1535 = _find_v(-0.100, 0.093, 1.147)
    v_59 = _find_v(-0.139, 0.000, 1.018)
    v_571 = _find_v(-0.123, 0.000, 1.125)
    v_476 = _find_v(-0.133, -0.057, 1.001)
    v_1538 = _find_v(-0.065, -0.051, 1.127)
    v_1126 = _find_v(-0.066, -0.084, 0.976)
    v_2 = _find_v(-0.110, -0.084, 0.956)

    f_pos_pole = [f for f in v_32.link_faces if set(f.verts) == {v_32, v_613, v_1537, v_557}][0]
    f_neg_pole = [f for f in v_2.link_faces if set(f.verts) == {v_2, v_1126, v_1538, v_476}][0]
    waist_edges = [
        _get_edge(v_66, v_542),
        _get_edge(v_456, v_1536),
        _get_edge(v_60, v_1328),
        _get_edge(v_613, v_1537),
        _get_edge(v_557, v_1537),
        _get_edge(v_65, v_1315),
        _get_edge(v_1126, v_1538),
        _get_edge(v_476, v_1538),
        _get_edge(v_59, v_571),
        _get_edge(v_1085, v_1535),
    ]
    bmesh.ops.delete(bm, geom=[f_pos_pole, f_neg_pole], context="FACES_ONLY")
    bmesh.ops.subdivide_edges(bm, edges=waist_edges, cuts=1)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    v_613 = _find_v(0.133, -0.057, 1.001)
    v_1537 = _find_v(0.065, -0.051, 1.127)
    v_557 = _find_v(0.066, -0.084, 0.976)
    v_32 = _find_v(0.110, -0.084, 0.956)
    v_476 = _find_v(-0.133, -0.057, 1.001)
    v_1538 = _find_v(-0.065, -0.051, 1.127)
    v_1126 = _find_v(-0.066, -0.084, 0.976)
    v_2 = _find_v(-0.110, -0.084, 0.956)

    def _mid_between(va: bmesh.types.BMVert, vb: bmesh.types.BMVert) -> bmesh.types.BMVert:
        for e in va.link_edges:
            c = e.other_vert(va)
            if any(e2.other_vert(c) == vb for e2 in c.link_edges):
                return c
        raise RuntimeError("Midpoint vertex not found after waist subdivide")

    c_613 = _mid_between(v_613, v_1537)
    c_557 = _mid_between(v_557, v_1537)
    m_pos = bm.verts.new((v_32.co + v_1537.co) * 0.5)
    bm.faces.new((v_1537, c_613, m_pos, c_557))
    bm.faces.new((c_613, v_613, v_32, m_pos))
    bm.faces.new((c_557, m_pos, v_32, v_557))

    c_476 = _mid_between(v_476, v_1538)
    c_1126 = _mid_between(v_1126, v_1538)
    m_neg = bm.verts.new((v_2.co + v_1538.co) * 0.5)
    bm.faces.new((v_1538, c_1126, m_neg, c_476))
    bm.faces.new((c_1126, v_1126, v_2, m_neg))
    bm.faces.new((c_476, m_neg, v_2, v_476))

    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    for v in bm.verts:
        if v[sem_layer] == 0:
            v[sem_layer] = SEM_TORSO
            v[collar_layer] = 0

    # 1c) Identify pectoral 2x2 centers and inset pectoral quads BEFORE building mirror_pairs

    pec_center_pos = None
    pec_center_neg = None
    for v in bm.verts:
        if 1.25 < v.co.z < 1.31 and 0.08 < v.co.x < 0.12 and v.co.y > 0.08:
            pec_center_pos = v
        elif 1.25 < v.co.z < 1.31 and -0.12 < v.co.x < -0.08 and v.co.y > 0.08:
            pec_center_neg = v
    assert pec_center_pos is not None and pec_center_neg is not None, "Could not locate pectoral center vertices"

    # Inset each 2x2 pectoral patch once to create concentric quad breast rings (100% quads)
    pec_data: list[tuple[float, bmesh.types.BMVert, set[bmesh.types.BMVert], set[bmesh.types.BMVert]]] = []
    for sign_tag, center_v in ((1.0, pec_center_pos), (-1.0, pec_center_neg)):
        pec_faces = list(center_v.link_faces)
        assert len(pec_faces) == 4, f"Expected 4 pectoral faces around center vert, got {len(pec_faces)}"
        bmesh.ops.inset_region(
            bm,
            faces=pec_faces,
            thickness=0.020,
            depth=0.0,
            use_even_offset=True,
            use_boundary=False,
            use_outset=False,
        )
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    for sign_tag, center_v in ((1.0, pec_center_pos), (-1.0, pec_center_neg)):
        inner_faces = list(center_v.link_faces)
        inner_ring = {fv for f in inner_faces for fv in f.verts if fv != center_v}
        for iv in inner_ring:
            iv[sem_layer] = SEM_TORSO
            iv[collar_layer] = 0
        outer_ring = {
            fv
            for iv in inner_ring
            for f in iv.link_faces
            for fv in f.verts
            if fv != center_v and fv not in inner_ring
        }
        pec_data.append((sign_tag, center_v, inner_ring, outer_ring))

    # 2. Precompute exact 1-to-1 mirror vertex pairs across all vertices (including new breast rings)
    midline_verts: list[bmesh.types.BMVert] = []
    pos_verts_init: list[bmesh.types.BMVert] = []
    neg_verts_init: list[bmesh.types.BMVert] = []
    for v in bm.verts:
        if abs(v.co.x) < 0.005:
            v.co.x = 0.0
            midline_verts.append(v)
        elif v.co.x > 0.0:
            pos_verts_init.append(v)
        else:
            neg_verts_init.append(v)

    assert len(pos_verts_init) == len(neg_verts_init), (
        f"Asymmetric vertex counts: +X={len(pos_verts_init)} vs -X={len(neg_verts_init)}"
    )
    kd_neg = mathutils.kdtree.KDTree(len(neg_verts_init))
    for i, nv in enumerate(neg_verts_init):
        kd_neg.insert(nv.co, i)
    kd_neg.balance()

    mirror_pairs: list[tuple[bmesh.types.BMVert, bmesh.types.BMVert]] = []
    used_neg_idx: set[int] = set()
    for pv in pos_verts_init:
        _, idx, dist = kd_neg.find(mathutils.Vector((-pv.co.x, pv.co.y, pv.co.z)))
        assert idx not in used_neg_idx and dist < 0.01, f"Failed mirror match for {pv.co} (dist={dist})"
        used_neg_idx.add(idx)
        nv = neg_verts_init[idx]
        ax = 0.5 * (pv.co.x - nv.co.x)
        ay = 0.5 * (pv.co.y + nv.co.y)
        az = 0.5 * (pv.co.z + nv.co.z)
        pv.co = mathutils.Vector((ax, ay, az))
        nv.co = mathutils.Vector((-ax, ay, az))
        nv[sem_layer] = pv[sem_layer]
        nv[collar_layer] = pv[collar_layer]
        mirror_pairs.append((pv, nv))

    # 3. Identify the 8 shared neck collar vertices
    collar_verts = [v for v in bm.verts if v[collar_layer] == 1]
    assert len(collar_verts) == 8, f"Expected 8 collar verts, got {len(collar_verts)}"
    collar_ccw = [
        min(collar_verts, key=lambda v: (v.co.xy - mathutils.Vector((math.sin(k * math.pi / 4.0) * 0.05, math.cos(k * math.pi / 4.0) * 0.05))).length)
        for k in range(8)
    ]
    assert len(set(collar_ccw)) == 8, "Collar ring ordering failed"

    # 4. Reshape torso, neck, pelvis, legs, and feet (arms pre-rotation)
    for v in bm.verts:
        if v[collar_layer] == 1:
            continue
        sem = v[sem_layer]
        x, y, z = float(v.co.x), float(v.co.y), float(v.co.z)
        ax = abs(x)
        sx = 1.0 if x >= 0.0 else -1.0

        # A) Arm & Hand pre-A-pose reshaping (along horizontal X axis before lowering arm)
        if sem in (SEM_UPPER_ARM, SEM_LOWER_ARM, SEM_PALM, SEM_THUMB, SEM_INDEX, SEM_MIDDLE, SEM_RING, SEM_PINKY) or (ax > 0.185 and z > 1.28):
            # Scale down oversized hands (x > 0.635) around wrist (0.635, 0.0, 1.368)
            wrist_x = 0.635
            wrist_z = 1.368
            if ax > wrist_x:
                dx = ax - wrist_x
                dy = y - 0.002
                dz = z - wrist_z
                # Hand length 0.70x (~23cm -> 16.2cm), width 0.76x, thickness 0.80x
                ax_new = wrist_x + dx * 0.70
                y = 0.002 + dy * 0.76
                z = wrist_z + dz * 0.80
                ax = ax_new
                x = sx * ax

            # Slenderize arm tube and set anatomical female lengths:
            # Shoulder socket 0.182 -> Elbow 0.437 (UpperArm ~0.285m from 0.152) -> Wrist 0.672 (LowerArm ~0.235m)
            if ax >= 0.215:
                if ax <= 0.448:
                    t_u = (ax - 0.215) / (0.448 - 0.215)
                    ax_mapped = 0.182 + t_u * (0.437 - 0.182)
                elif ax <= 0.635:
                    t_l = (ax - 0.448) / (0.635 - 0.448)
                    ax_mapped = 0.437 + t_l * (0.672 - 0.437)
                else:
                    ax_mapped = 0.672 + (ax - 0.635)
                x = sx * ax_mapped

                # Radial arm slendering (bicep/tricep, forearm swell, slim wrist)
                c_y = -0.006 if ax_mapped < 0.44 else _lerp(-0.006, 0.0, (ax_mapped - 0.44) / 0.23)
                c_z = 1.364
                if ax_mapped <= 0.672:
                    r_scale_y = 0.82 if ax_mapped < 0.44 else (0.86 if ax_mapped < 0.56 else 0.74)
                    r_scale_z = 0.84 if ax_mapped < 0.44 else (0.88 if ax_mapped < 0.56 else 0.76)
                    y = c_y + (y - c_y) * r_scale_y
                    z = c_z + (z - c_z) * r_scale_z
            else:
                # Shoulder socket ring (0.185..0.215): pull inward from 0.20 to 0.156 and slope top down cleanly
                x = sx * _lerp(0.146, 0.182, (ax - 0.185) / 0.030)
                y = -0.006 + (y + 0.006) * 0.88
                z = 1.348 + (z - 1.360) * 0.72

            v.co = mathutils.Vector((x, y, z))
            continue

        # B) Neck rings (1.405 <= z < 1.471, |x| < 0.12) matching 1.464 collar split
        if z >= 1.405 and ax < 0.115:
            t_neck = (z - 1.405) / (1.471 - 1.405)
            rx_target = _lerp(0.056, 0.043, t_neck)
            rx_orig = _lerp(0.088, 0.052, t_neck)
            x *= rx_target / max(rx_orig, 1e-4)
            yc = _lerp(-0.002, 0.006, t_neck)
            y = yc + y * _lerp(0.86, 0.76, t_neck)
            z = _lerp(1.406, 1.458, t_neck)
            v.co = mathutils.Vector((x, y, z))
            continue

        # C) Torso & Pelvis (0.765 <= z <= 1.430, |x| <= 0.195)
        if z >= 0.765:
            # 1) Smooth hourglass width profile (X) across new waist & iliac rings
            # Target half-widths: 1.14->0.111, 1.07->0.101 (narrow waist), 1.02->0.108, 0.99->0.121, 0.96->0.138, 0.91->0.158, 0.84->0.170
            width_scale = _catmull_rom_y(
                z,
                [
                    (0.765, 0.94),
                    (0.840, 0.97),
                    (0.910, 0.95),
                    (0.960, 0.88),
                    (0.990, 0.82),
                    (1.020, 0.78),
                    (1.075, 0.77),
                    (1.140, 0.90),
                    (1.260, 0.88),
                    (1.360, 0.82),
                    (1.420, 0.80),
                ],
            )
            x *= width_scale
            if z >= 1.32 and ax > 0.060:
                z -= 0.022 * ((ax - 0.060) / 0.11) ** 1.15

            # 2) Smooth C1 sagittal profile (Y): clear upper sternum, tapered waist, smooth planar S-curve back, rounded glutes
            if y >= 0.0:
                y_front_scale = _catmull_rom_y(
                    z,
                    [
                        (0.765, 0.82),
                        (0.880, 0.79),
                        (0.970, 0.71),
                        (1.030, 0.64),
                        (1.090, 0.68),
                        (1.150, 0.74),
                        (1.280, 0.72),
                        (1.385, 0.68),
                    ],
                )
                y *= y_front_scale
            else:
                # Smooth planar elliptic back cross-section (eliminates glute spike & mid-back diagonal quad twist)
                y_back_center = _catmull_rom_y(
                    z,
                    [
                        (0.770, -0.072),
                        (0.820, -0.092),
                        (0.875, -0.104),
                        (0.930, -0.098),
                        (0.985, -0.078),
                        (1.045, -0.058),
                        (1.100, -0.059),
                        (1.155, -0.064),
                        (1.275, -0.076),
                        (1.385, -0.058),
                    ],
                )
                half_w = _catmull_rom_y(
                    z,
                    [
                        (0.770, 0.165),
                        (0.875, 0.168),
                        (0.960, 0.135),
                        (1.030, 0.103),
                        (1.140, 0.112),
                        (1.280, 0.128),
                        (1.385, 0.135),
                    ],
                )
                u_lat = min(1.0, abs(x) / max(half_w, 1e-4))
                # Gentle rounded elliptic back depth across X (never pulling midline sharply away from flanks)
                ellip = math.sqrt(max(0.18, 1.0 - 0.72 * (u_lat ** 2)))
                y_ellip = y_back_center * ellip
                # Blend 75% toward smooth elliptic S-curve, preserving 25% of Eliber's organic shading
                y = _lerp(y * 0.85, y_ellip, 0.78)

            v.co = mathutils.Vector((x, y, z))
            continue

        # D) Legs & Feet (z < 0.765) — straightened standing plumb alignment (knee Y ~ +0.004m)
        if z >= 0.09:
            t_leg = max(0.0, min(1.0, (0.765 - z) / (0.765 - 0.09)))
            cx_old = _lerp(0.118, 0.160, t_leg)
            cx_new = _lerp(0.094, 0.084, t_leg)
            # Subtract Eliber's raw +0.026m knee bend so standing legs are vertically plumb!
            cy_old = 0.010 + 0.026 * math.exp(-((z - 0.50) / 0.14) ** 2)
            cy_new = _catmull_rom_y(
                z,
                [
                    (0.090, -0.004),
                    (0.300, -0.003),
                    (0.460, +0.003),
                    (0.765, -0.001),
                ],
            )

            lx = ax - cx_old
            ly = y - cy_old

            if z > 0.48:
                t_th = (z - 0.48) / (0.765 - 0.48)
                rx_s = _lerp(0.84, 1.04, t_th)
                ry_s = _lerp(0.88, 0.95, t_th)
            elif z > 0.41:
                rx_s = 0.84
                ry_s = 0.86
                if ly > 0.02:
                    ly += 0.004
                elif ly < -0.02:
                    ly += 0.003
            elif z > 0.16:
                calf_bell = math.exp(-((z - 0.31) / 0.095) ** 2)
                rx_s = 0.80 + 0.20 * calf_bell
                ry_s = 0.84 + 0.16 * calf_bell
                if ly < -0.01:
                    ly -= 0.014 * calf_bell
            else:
                t_ank = (z - 0.09) / 0.07
                rx_s = _lerp(0.66, 0.78, t_ank)
                ry_s = _lerp(0.74, 0.82, t_ank)

            x = sx * (cx_new + lx * rx_s)
            y = cy_new + ly * ry_s
            v.co = mathutils.Vector((x, y, z))
        else:
            lx = ax - 0.160
            x = sx * (0.084 + lx * 0.72)
            y = -0.010 + (y + 0.010) * 0.77
            if z < 0.028 and y < 0.20:
                z = 0.000
            else:
                z = max(0.0, (z - 0.010) * 0.85)
            v.co = mathutils.Vector((x, y, z))

    # Snap the 8 collar verts exactly to _neck_collar_point_8
    for k, cv in enumerate(collar_ccw):
        cv.co = _neck_collar_point_8(k)

    # 4. Sculpt soft, broadened low-poly bust contour (upper chest Y <= ~0.094m, no pyramidal point)
    for sign_tag, center_v, inner_ring_verts, outer_ring_verts in pec_data:
        cx_b = sign_tag * 0.068
        cz_b = 1.250
        for ov in outer_ring_verts:
            if abs(ov.co.x) < 1e-4:
                if 1.22 < ov.co.z < 1.32:
                    ov.co.y = min(max(ov.co.y, 0.074), 0.078)
                else:
                    ov.co.y = min(ov.co.y, 0.072)
                if ov.co.z < 1.18:
                    ov.co.z = 1.185
            elif ov.co.z < 1.18:
                ov.co.z = 1.185
            elif 1.18 <= ov.co.z <= 1.32:
                ov.co.y = min(_lerp(ov.co.y, 0.076, 0.45), 0.082)

        center_v.co = mathutils.Vector((cx_b, 0.094, cz_b))

        for iv in inner_ring_verts:
            dx = (iv.co.x - cx_b) * sign_tag
            dz = iv.co.z - cz_b
            ang = math.atan2(dz, dx)
            ca = math.cos(ang)
            sa = math.sin(ang)
            rx_dome = 0.048
            rz_dome = 0.046 if sa >= 0.0 else 0.042
            # Broad, softly curved low-poly dome (only 4-6mm behind apex -> zero sharp pyramid)
            y_dome = 0.085 if sa > 0.35 else (0.090 if sa > -0.4 else 0.088)
            iv.co = mathutils.Vector((cx_b + sign_tag * rx_dome * ca, y_dome, cz_b + rz_dome * sa))

    # 5. Lower arms smoothly from T-pose (0 deg) to natural A-pose (40 deg)
    pivot_l = mathutils.Vector((0.148, -0.004, 1.352))
    pivot_r = mathutils.Vector((-0.148, -0.004, 1.352))
    a_pose_rad = math.radians(40.0)
    elbow_bend_rad = math.radians(7.0)

    for v in bm.verts:
        sem = v[sem_layer]
        x, y, z = float(v.co.x), float(v.co.y), float(v.co.z)
        ax = abs(x)
        sx = 1.0 if x >= 0.0 else -1.0

        is_arm = sem in (SEM_SHOULDER, SEM_UPPER_ARM, SEM_LOWER_ARM, SEM_PALM, SEM_THUMB, SEM_INDEX, SEM_MIDDLE, SEM_RING, SEM_PINKY) or (ax > 0.145 and z > 1.26)
        if not is_arm:
            continue

        if ax <= 0.140:
            continue
        t_sh = _smoothstep(0.140, 0.225, ax)
        piv = pivot_l if sx > 0 else pivot_r
        rel = v.co - piv

        ang_y = sx * a_pose_rad * t_sh
        rot_y = mathutils.Matrix.Rotation(ang_y, 3, "Y")
        rel_rot = rot_y @ rel

        if ax > 0.43:
            t_el = _smoothstep(0.43, 0.49, ax)
            el_piv_local = mathutils.Vector((sx * 0.289, 0.0, 0.0))
            el_piv = rot_y @ el_piv_local
            rel_from_el = rel_rot - el_piv
            rot_z = mathutils.Matrix.Rotation(sx * elbow_bend_rad * t_el, 3, "Z")
            rel_rot = el_piv + (rot_z @ rel_from_el)

        new_co = piv + rel_rot

        if 0.140 < ax < 0.230:
            if rel.z > 0.012:
                new_co.z -= 0.011 * math.sin(t_sh * math.pi)
            elif rel.z < -0.015:
                new_co.z += 0.006 * math.sin(t_sh * math.pi)

        v.co = new_co

    # 6. Enforce exact X-mirror symmetry and ground min_z == 0.000
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        if v.co.z < 0.0015 and abs(v.co.y) < 0.22:
            v.co.z = 0.0
    min_z_check = min(v.co.z for v in bm.verts)
    assert abs(min_z_check) < 1e-5, f"Expected soles at Z=0.000, got min_z={min_z_check:.6f}"

    for mv in midline_verts:
        mv.co.x = 0.0
    for pv, nv in mirror_pairs:
        avg_x = 0.5 * (pv.co.x - nv.co.x)
        avg_y = 0.5 * (pv.co.y + nv.co.y)
        avg_z = 0.5 * (pv.co.z + nv.co.z)
        pv.co = mathutils.Vector((avg_x, avg_y, avg_z))
        nv.co = mathutils.Vector((-avg_x, avg_y, avg_z))

    # 7. Cap BodyMesh top collar opening with recessed 2x2 all-quad dish (strictly INSIDE BodyMesh Z <= 1.454)
    collar_body_ccw = [
        min(collar_verts, key=lambda v: (v.co.xy - _neck_collar_point_8(k).xy).length)
        for k in range(8)
    ]
    _cap_8_grid_quads(
        bm, collar_body_ccw, z_center=1.452, y_center=0.006, reverse=False,
        sem_layer=sem_layer, sem_tag=SEM_NECK, collar_layer=collar_layer,
    )

    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    _assert_clean_manifold_and_symmetry(bm, "BodyMesh")


def _build_armature_from_body(body_obj: bpy.types.Object) -> tuple[bpy.types.Object, dict[str, mathutils.Vector]]:
    """Create canonical 31-bone BodyFPS Armature aligned to the adapted BodyMesh joint centers."""
    verts = body_obj.data.vertices

    def _avg_pos(pred) -> mathutils.Vector:
        pts = [v.co for v in verts if pred(v.co)]
        assert pts, "No vertices matched joint centroid predicate"
        return sum(pts, mathutils.Vector()) / len(pts)

    # Compute exact anatomical joint centers from the adapted mesh
    neck_top = mathutils.Vector((0.0, 0.006, 1.464))
    head_top = mathutils.Vector((0.0, -0.004, 1.700))

    # Left (+X) limb joint centers computed from adapted BodyMesh
    sh_head_l = mathutils.Vector((0.036, 0.000, 1.356))
    ua_head_l = mathutils.Vector((0.152, -0.004, 1.350))
    elbow_l = _avg_pos(lambda p: 0.34 < p.x < 0.39 and 1.12 < p.z < 1.22)
    wrist_l = _avg_pos(lambda p: 0.51 < p.x < 0.57 and 0.96 < p.z < 1.07)

    # Hand & finger joint positions from wrist + hand span
    hand_verts_l = [v.co for v in verts if v.co.x > wrist_l.x + 0.015 and v.co.z > 0.80]
    hand_tip_l = max(hand_verts_l, key=lambda p: (p - wrist_l).length)
    hand_dir_l = (hand_tip_l - wrist_l).normalized()
    _, h_fwd_l, h_dorsal_l = _orthonormal_frame(hand_dir_l)

    hip_l = mathutils.Vector((0.092, -0.002, 0.865))
    knee_l = _avg_pos(lambda p: p.x > 0.02 and 0.44 < p.z < 0.48)
    ankle_l = _avg_pos(lambda p: p.x > 0.02 and 0.07 < p.z < 0.10)
    ball_l = mathutils.Vector((ankle_l.x, 0.115, 0.016))
    toe_l = mathutils.Vector((ankle_l.x, 0.172, 0.010))

    arm_data = bpy.data.armatures.new(name="Armature")
    arm_obj = bpy.data.objects.new(name="Armature", object_data=arm_data)
    bpy.context.collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_data.edit_bones

    joints: dict[str, mathutils.Vector] = {}

    def _add_bone(
        name: str,
        head: mathutils.Vector,
        tail: mathutils.Vector,
        parent_name: str | None,
        connect: bool,
        roll_target: tuple[float, float, float],
    ) -> None:
        eb = ebones.new(name)
        eb.head = head.copy()
        eb.tail = tail.copy()
        eb.use_deform = True
        if parent_name is not None:
            eb.parent = ebones[parent_name]
            eb.use_connect = connect
        eb.align_roll(mathutils.Vector(roll_target))
        joints[f"{name}_head"] = head.copy()
        joints[f"{name}_tail"] = tail.copy()

    # Axial spine chain (5 bones)
    _add_bone("Hips", mathutils.Vector((0.0, -0.006, 0.875)), mathutils.Vector((0.0, -0.002, 0.995)), None, False, (0.0, -1.0, 0.0))
    _add_bone("Spine", mathutils.Vector((0.0, -0.002, 0.995)), mathutils.Vector((0.0, -0.006, 1.155)), "Hips", True, (0.0, -1.0, 0.0))
    _add_bone("Chest", mathutils.Vector((0.0, -0.006, 1.155)), mathutils.Vector((0.0, -0.004, 1.384)), "Spine", True, (0.0, -1.0, 0.0))
    _add_bone("Neck", mathutils.Vector((0.0, -0.004, 1.384)), neck_top, "Chest", True, (0.0, -1.0, 0.0))
    _add_bone("Head", neck_top, head_top, "Neck", True, (0.0, -1.0, 0.0))

    # Symmetric Limbs (13 .L + 13 .R = 26 bones)
    for s, sgn in (("L", 1.0), ("R", -1.0)):
        def _mir(v: mathutils.Vector) -> mathutils.Vector:
            return mathutils.Vector((sgn * v.x, v.y, v.z))

        sh_h = _mir(sh_head_l)
        ua_h = _mir(ua_head_l)
        el_p = _mir(elbow_l)
        wr_p = _mir(wrist_l)
        h_dir = mathutils.Vector((sgn * hand_dir_l.x, hand_dir_l.y, hand_dir_l.z)).normalized()
        _, h_fwd, h_dorsal = _orthonormal_frame(h_dir)
        hand_tail = wr_p + h_dir * 0.068

        _add_bone(f"Shoulder.{s}", sh_h, ua_h, "Chest", False, (0.0, -1.0, 0.0))
        _add_bone(f"UpperArm.{s}", ua_h, el_p, f"Shoulder.{s}", True, (0.0, -1.0, 0.0))
        _add_bone(f"LowerArm.{s}", el_p, wr_p, f"UpperArm.{s}", True, (0.0, -1.0, 0.0))
        _add_bone(f"Hand.{s}", wr_p, hand_tail, f"LowerArm.{s}", True, (0.0, -1.0, 0.0))

        t_head = wr_p + h_dir * 0.036 + h_fwd * 0.030
        t_tail = t_head + (h_dir * 0.60 + h_fwd * 0.80).normalized() * 0.048
        t_roll = (h_dorsal * 0.54 + mathutils.Vector((0.0, -0.84, 0.0))).normalized()
        _add_bone(f"Thumb.{s}", t_head, t_tail, f"Hand.{s}", False, tuple(t_roll))

        knuckle_c = wr_p + h_dir * 0.072
        for fname, lat_off, flen in (
            ("Index", 0.024, 0.062),
            ("Middle", 0.008, 0.070),
            ("Ring", -0.008, 0.064),
            ("Pinky", -0.024, 0.050),
        ):
            fh = knuckle_c + h_fwd * lat_off
            ft = fh + h_dir * flen
            _add_bone(f"{fname}.{s}", fh, ft, f"Hand.{s}", False, (0.0, -1.0, 0.0))

        hp = _mir(hip_l)
        kn = _mir(knee_l)
        ak = _mir(ankle_l)
        bl = _mir(ball_l)
        tp = _mir(toe_l)
        _add_bone(f"UpperLeg.{s}", hp, kn, "Hips", False, (0.0, -1.0, 0.0))
        _add_bone(f"LowerLeg.{s}", kn, ak, f"UpperLeg.{s}", True, (0.0, -1.0, 0.0))
        _add_bone(f"Foot.{s}", ak, bl, f"LowerLeg.{s}", True, (0.0, 0.0, 1.0))
        _add_bone(f"Toe.{s}", bl, tp, f"Foot.{s}", True, (0.0, 0.0, 1.0))

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_data.pose_position = "POSE"
    return arm_obj, joints


def _project_t(pt: mathutils.Vector, p0: mathutils.Vector, p1: mathutils.Vector) -> float:
    seg = p1 - p0
    len_sq = seg.length_squared
    if len_sq < 1e-8:
        return 0.0
    return float((pt - p0).dot(seg) / len_sq)


def _assign_body_weights(
    body_obj: bpy.types.Object,
    sem_tags: list[int],
    collar_flags: list[int],
    joints: dict[str, mathutils.Vector],
) -> None:
    """Assign deterministic normalized weights across all 31 deform bones."""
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

    for v in body_obj.data.vertices:
        p = v.co
        x, y, z = float(p.x), float(p.y), float(p.z)
        ax = abs(x)
        sem = sem_tags[v.index]
        is_col = collar_flags[v.index] == 1
        weights: dict[str, float] = {}

        if is_col:
            # Exact match with HeadMesh H0 rim & cap
            weights["Head"] = 0.70
            weights["Neck"] = 0.30
        elif sem == SEM_NECK or (z >= 1.405 and ax < 0.115):
            if z < 1.425:
                t = _smoothstep(1.385, 1.425, z)
                weights["Chest"] = 1.0 - t
                weights["Neck"] = t
            else:
                h_w = _smoothstep(1.415, 1.464, z) * 0.30
                weights["Neck"] = 1.0 - h_w
                if h_w > 1e-4:
                    weights["Head"] = h_w
        elif sem in (SEM_THUMB, SEM_INDEX, SEM_MIDDLE, SEM_RING, SEM_PINKY):
            s = "L" if x >= 0.0 else "R"
            fname = {
                SEM_THUMB: f"Thumb.{s}",
                SEM_INDEX: f"Index.{s}",
                SEM_MIDDLE: f"Middle.{s}",
                SEM_RING: f"Ring.{s}",
                SEM_PINKY: f"Pinky.{s}",
            }[sem]
            fh = joints[f"{fname}_head"]
            ft = joints[f"{fname}_tail"]
            t_f = _project_t(p, fh, ft)
            w_f = 0.35 + 0.65 * _smoothstep(-0.15, 0.28, t_f)
            weights[fname] = w_f
            if 1.0 - w_f > 1e-4:
                weights[f"Hand.{s}"] = 1.0 - w_f
        elif sem == SEM_PALM:
            s = "L" if x >= 0.0 else "R"
            wr = joints[f"Hand.{s}_head"]
            ht = joints[f"Hand.{s}_tail"]
            t_h = _project_t(p, wr, ht)
            if t_h < 0.25:
                w = _smoothstep(-0.10, 0.25, t_h)
                weights[f"LowerArm.{s}"] = 1.0 - w
                weights[f"Hand.{s}"] = w
            else:
                weights[f"Hand.{s}"] = 1.0
        elif sem in (SEM_SHOULDER, SEM_UPPER_ARM, SEM_LOWER_ARM):
            s = "L" if x >= 0.0 else "R"
            p_sh = joints[f"Shoulder.{s}_head"]
            p_ua = joints[f"UpperArm.{s}_head"]
            p_el = joints[f"LowerArm.{s}_head"]
            p_wr = joints[f"Hand.{s}_head"]
            t_sh = _project_t(p, p_sh, p_ua)
            t_ua = _project_t(p, p_ua, p_el)
            t_la = _project_t(p, p_el, p_wr)
            if t_sh < 0.85 and t_ua < 0.05:
                w = _smoothstep(0.25, 0.85, t_sh)
                weights["Chest"] = 1.0 - w
                weights[f"Shoulder.{s}"] = w
            elif t_ua < 0.24:
                w = _smoothstep(-0.12, 0.24, t_ua)
                weights[f"Shoulder.{s}"] = 1.0 - w
                weights[f"UpperArm.{s}"] = w
            elif t_ua < 0.82:
                weights[f"UpperArm.{s}"] = 1.0
            elif t_la < 0.18:
                w = _smoothstep(0.82, 1.16, t_ua)
                weights[f"UpperArm.{s}"] = 1.0 - w
                weights[f"LowerArm.{s}"] = w
            elif t_la < 0.88:
                weights[f"LowerArm.{s}"] = 1.0
            else:
                w = _smoothstep(0.88, 1.04, t_la)
                weights[f"LowerArm.{s}"] = 1.0 - w
                weights[f"Hand.{s}"] = w
        elif sem == SEM_FOOT or z < 0.095:
            s = "L" if x >= 0.0 else "R"
            if z > 0.042 and y < 0.05:
                t = _smoothstep(0.032, 0.065, z)
                weights[f"LowerLeg.{s}"] = t * 0.45
                weights[f"Foot.{s}"] = 1.0 - weights[f"LowerLeg.{s}"]
            elif y < 0.105:
                weights[f"Foot.{s}"] = 1.0
            elif y < 0.140:
                t = _smoothstep(0.105, 0.140, y)
                weights[f"Foot.{s}"] = 1.0 - t
                weights[f"Toe.{s}"] = t
            else:
                weights[f"Toe.{s}"] = 1.0
        elif sem in (SEM_UPPER_LEG, SEM_LOWER_LEG) or z < 0.775:
            s = "L" if x >= 0.0 else "R"
            if z > 0.650:
                z_leg = 1.0 - _smoothstep(0.645, 0.865, z)
                lat_gate = _smoothstep(0.015, 0.080, ax)
                z_lat_blend = _smoothstep(0.672, 0.745, z)
                leg_w = z_leg * (lat_gate * z_lat_blend + (1.0 - z_lat_blend))
                hips_w = 1.0 - leg_w
                if hips_w > 1e-4:
                    weights["Hips"] = hips_w
                weights[f"UpperLeg.{s}"] = leg_w
            elif z > 0.525:
                weights[f"UpperLeg.{s}"] = 1.0
            elif z > 0.395:
                t = _smoothstep(0.395, 0.525, z)
                weights[f"UpperLeg.{s}"] = t
                weights[f"LowerLeg.{s}"] = 1.0 - t
            elif z > 0.105:
                weights[f"LowerLeg.{s}"] = 1.0
            else:
                t = _smoothstep(0.055, 0.105, z)
                weights[f"LowerLeg.{s}"] = t
                weights[f"Foot.{s}"] = 1.0 - t
        else:
            # SEM_TORSO
            if z <= 0.865:
                s = "L" if x >= 0.0 else "R"
                z_leg = 1.0 - _smoothstep(0.645, 0.865, z)
                lat_gate = _smoothstep(0.015, 0.080, ax)
                z_lat_blend = _smoothstep(0.672, 0.745, z)
                leg_w = z_leg * (lat_gate * z_lat_blend + (1.0 - z_lat_blend))
                if leg_w > 1e-4:
                    weights["Hips"] = 1.0 - leg_w
                    weights[f"UpperLeg.{s}"] = leg_w
                else:
                    weights["Hips"] = 1.0
            elif z < 0.965:
                t = _smoothstep(0.865, 0.965, z)
                weights["Hips"] = 1.0 - t
                weights["Spine"] = t
            elif z < 1.125:
                weights["Spine"] = 1.0
            elif z < 1.225:
                t = _smoothstep(1.125, 1.225, z)
                weights["Spine"] = 1.0 - t
                weights["Chest"] = t
            elif z < 1.365:
                if ax > 0.115 and z >= 1.290:
                    s_t = _smoothstep(0.115, 0.155, ax) * 0.45
                    weights["Chest"] = 1.0 - s_t
                    weights["Shoulder.L" if x >= 0.0 else "Shoulder.R"] = s_t
                else:
                    weights["Chest"] = 1.0
            else:
                if ax > 0.105:
                    s_t = _smoothstep(0.105, 0.155, ax) * 0.45
                    weights["Chest"] = 1.0 - s_t
                    weights["Shoulder.L" if x >= 0.0 else "Shoulder.R"] = s_t
                else:
                    t = _smoothstep(1.375, 1.425, z)
                    weights["Chest"] = 1.0 - t
                    weights["Neck"] = t

        cleaned = {k: val for k, val in weights.items() if val > 1e-4}
        total = sum(cleaned.values())
        assert total > 1e-6, f"Unweighted vertex {v.index} at {v.co} sem={sem}"
        for k, val in cleaned.items():
            vgroups[k].add([v.index], val / total, "REPLACE")


def _mark_body_uv_seams(bm: bmesh.types.BMesh, collar_layer: bmesh.types.BMLayerItem) -> None:
    """Mark clean symmetric UV seams across spine, neck, limbs, hands, and soles."""
    bm.edges.ensure_lookup_table()
    for e in bm.edges:
        v0, v1 = e.verts[0], e.verts[1]
        c0, c1 = v0.co, v1.co
        # Collar rim
        if v0[collar_layer] == 1 and v1[collar_layer] == 1:
            e.seam = True
            continue
        # Back spine seam (|x| < 1e-3, y < 0)
        if abs(c0.x) < 1e-3 and abs(c1.x) < 1e-3 and c0.y < 0.0 and c1.y < 0.0 and c0.z > 0.78:
            e.seam = True
            continue
        # Sole perimeter seam (z < 0.002 and outer edge of sole)
        if abs(c0.z) < 0.002 and abs(c1.z) < 0.002:
            # Check if one adjacent face is non-sole (angled side wall)
            if any(abs(f.normal.z) < 0.7 for f in e.link_faces):
                e.seam = True
                continue
        # Inner leg seam (vertical edge near inner thigh/calf: x ~ ±0.05..0.07, |y| < 0.03)
        if 0.08 < min(c0.z, c1.z) and max(c0.z, c1.z) < 0.77 and abs(c0.y) < 0.025 and abs(c1.y) < 0.025:
            if 0.02 < abs(c0.x) < 0.075 and 0.02 < abs(c1.x) < 0.075:
                e.seam = True
                continue
        # Under-arm / wrist seam (lower side of arm tube)
        if 0.85 < min(c0.z, c1.z) and max(c0.z, c1.z) < 1.36 and abs(c0.x) > 0.16 and abs(c1.x) > 0.16:
            if c0.y < -0.015 and c1.y < -0.015:
                e.seam = True
                continue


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
    """Create Idle (0..48) and Walk (0..24) slotted actions on muted NLA tracks."""
    arm_obj.animation_data_create()
    rest_hand_l_y = arm_obj.data.bones["Hand.L"].tail_local.y

    # ---- Action 1: Idle (0..48) ----
    act_idle = bpy.data.actions.new(name="Idle")
    act_idle.use_fake_user = True
    arm_obj.animation_data.action = act_idle

    for frame, breath in ((0, 0.0), (24, 1.0), (48, 0.0)):
        _reset_pose(arm_obj)
        _set_loc(arm_obj, "Hips", 0.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Spine", 1.2 - 0.7 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", -2.0 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", 1.0 * breath, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", 0.0, 0.0, 0.0, frame)

        # Rest pose is already ~40 deg A-pose, so -22 deg Z brings arms cleanly beside hips
        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -2.0 - 0.5 * breath, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 2.0 + 0.5 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", -3.0, 10.0, -22.0 - 0.8 * breath, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", -3.0, -10.0, 22.0 + 0.8 * breath, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", -26.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", -26.0, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", 0.0, -8.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", 0.0, 8.0, 0.0, frame)

        for s in ("L", "R"):
            _set_rot_deg(arm_obj, f"UpperLeg.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"LowerLeg.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Foot.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Toe.{s}", 0.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Thumb.{s}", -10.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Index.{s}", -14.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Middle.{s}", -18.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Ring.{s}", -22.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Pinky.{s}", -26.0, 0.0, 0.0, frame)

        if frame == 0:
            bpy.context.view_layer.update()
            hand_l_pose = arm_obj.pose.bones["Hand.L"].tail
            assert hand_l_pose.y > rest_hand_l_y + 0.04, (
                f"Expected Idle Hand.L tail forward of rest ({rest_hand_l_y:.3f}), got {hand_l_pose.y:.3f}"
            )

    # ---- Action 2: Walk (0..24) ----
    act_walk = bpy.data.actions.new(name="Walk")
    act_walk.use_fake_user = True
    arm_obj.animation_data.action = act_walk

    hips_inv = arm_obj.data.bones["Hips"].matrix_local.to_3x3().inverted()
    walk_keys = [
        (0,  -0.010,  4.5, -5.5, -20.0,  8.0,  -2.0,  0.0,  16.0, 16.0,  16.0, 14.0,  22.0, -10.0, -16.0, -30.0),
        (6,   0.005,  0.0,  0.0,   0.0,  4.0,   4.0,  0.0, -16.0, 40.0,  28.0,  0.0,   2.0, -18.0,   2.0, -18.0),
        (12, -0.010, -4.5,  5.5,  16.0, 16.0,  16.0, 14.0, -20.0,  8.0,  -2.0,  0.0, -16.0, -30.0,  22.0, -10.0),
        (18,  0.005,  0.0,  0.0, -16.0, 40.0,  28.0,  0.0,   0.0,  4.0,   4.0,  0.0,   2.0, -18.0,   2.0, -18.0),
        (24, -0.010,  4.5, -5.5, -20.0,  8.0,  -2.0,  0.0,  16.0, 16.0,  16.0, 14.0,  22.0, -10.0, -16.0, -30.0),
    ]

    for (frame, hz, hy, cy, ul_l, ll_l, ft_l, to_l, ul_r, ll_r, ft_r, to_r, ua_lx, la_lx, ua_rx, la_rx) in walk_keys:
        _reset_pose(arm_obj)
        h_loc = hips_inv @ mathutils.Vector((0.0, 0.0, hz))
        _set_loc(arm_obj, "Hips", float(h_loc.x), float(h_loc.y), float(h_loc.z), frame)
        _set_rot_deg(arm_obj, "Hips", 0.0, hy, 0.0, frame)
        _set_rot_deg(arm_obj, "Spine", 2.0, cy * 0.4, 0.0, frame)
        _set_rot_deg(arm_obj, "Chest", 1.5, cy * 0.6, 0.0, frame)
        _set_rot_deg(arm_obj, "Neck", -1.5, -cy * 0.5, 0.0, frame)
        _set_rot_deg(arm_obj, "Head", -1.5, -cy * 0.5, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.L", ul_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerLeg.L", ll_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.L", ft_l, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.L", to_l, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "UpperLeg.R", ul_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "LowerLeg.R", ll_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Foot.R", ft_r, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Toe.R", to_r, 0.0, 0.0, frame)

        _set_rot_deg(arm_obj, "Shoulder.L", 0.0, 0.0, -2.0, frame)
        _set_rot_deg(arm_obj, "Shoulder.R", 0.0, 0.0, 2.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.L", ua_lx, 8.0, -21.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.L", la_lx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "UpperArm.R", ua_rx, -8.0, 21.0, frame)
        _set_rot_deg(arm_obj, "LowerArm.R", la_rx, 0.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.L", 0.0, -8.0, 0.0, frame)
        _set_rot_deg(arm_obj, "Hand.R", 0.0, 8.0, 0.0, frame)

        for s in ("L", "R"):
            _set_rot_deg(arm_obj, f"Thumb.{s}", -10.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Index.{s}", -12.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Middle.{s}", -15.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Ring.{s}", -18.0, 0.0, 0.0, frame)
            _set_rot_deg(arm_obj, f"Pinky.{s}", -22.0, 0.0, 0.0, frame)

    # Verify Walk floor grounding & arm swing across frames 0..24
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

    assert walk_min_z >= -0.005, f"Walk ground penetration detected: min_z={walk_min_z:.5f} m < -0.005 m"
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


def adapt_eliber_to_female_base() -> None:
    assert ELIBER_SRC.is_file(), f"Missing read-only source .blend: {ELIBER_SRC}"
    bpy.ops.wm.open_mainfile(filepath=str(ELIBER_SRC))

    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = 24

    # 1. Remove stray widgets, legacy camera/lamp, and legacy rig
    for obj_name in ("Circle", "Icosphere", "Sphere", "Camera", "Lamp", "Armature"):
        obj = bpy.data.objects.get(obj_name)
        if obj is not None:
            bpy.data.objects.remove(obj, do_unlink=True)

    src_obj = bpy.data.objects["Base mesh"]
    src_obj.modifiers.clear()
    vg_names = {vg.index: vg.name for vg in src_obj.vertex_groups}

    # Build BMesh, remove loose verts, normalize scale/grounding/facing, store semantic tags
    bm = bmesh.new()
    bm.from_mesh(src_obj.data)
    bm.verts.ensure_lookup_table()

    sem_layer = bm.verts.layers.int.new("sem_tag")
    collar_layer = bm.verts.layers.int.new("is_collar")

    loose_verts = [v for v in bm.verts if len(v.link_edges) == 0]
    loose_indices = {v.index for v in loose_verts}
    connected_pts = [src_obj.matrix_world @ v.co for v in bm.verts if v.index not in loose_indices]
    min_z_raw = min(p.z for p in connected_pts)
    max_z_raw = max(p.z for p in connected_pts)
    scale = TARGET_HEIGHT_M / (max_z_raw - min_z_raw)

    for v in bm.verts:
        if v.index in loose_indices:
            continue
        pw = src_obj.matrix_world @ v.co
        p_norm = mathutils.Vector((-pw.x * scale, -pw.y * scale, (pw.z - min_z_raw) * scale))
        v[sem_layer] = _classify_eliber_vertex(v.index, src_obj, vg_names, p_norm)
        v[collar_layer] = 0
        v.co = p_norm

    bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # Locate 8-vert neck collar ring (1.460 < z < 1.480) and partition head vs body faces
    collar_verts = [v for v in bm.verts if 1.460 < v.co.z < 1.480 and abs(v.co.x) < 0.08]
    collar_set = set(collar_verts)
    collar_edges = {e for e in bm.edges if e.verts[0] in collar_set and e.verts[1] in collar_set}
    assert len(collar_verts) == 8 and len(collar_edges) == 8, (
        f"Expected 8 collar verts & 8 collar edges, got {len(collar_verts)} verts, {len(collar_edges)} edges"
    )
    for cv in collar_verts:
        cv[collar_layer] = 1

    crown_v = max(bm.verts, key=lambda v: v.co.z)
    head_faces: set[bmesh.types.BMFace] = set()
    q = list(crown_v.link_faces)
    while q:
        f = q.pop()
        if f in head_faces:
            continue
        head_faces.add(f)
        for e in f.edges:
            if e in collar_edges:
                continue
            for nf in e.link_faces:
                if nf not in head_faces:
                    q.append(nf)

    # Delete head faces & strictly-head vertices from bm_body (preserving collar_verts)
    bmesh.ops.delete(bm, geom=list(head_faces), context="FACES_ONLY")
    orphan_head_verts = [v for v in bm.verts if len(v.link_faces) == 0]
    bmesh.ops.delete(bm, geom=orphan_head_verts, context="VERTS")

    # Remove old Base mesh & all unused materials/images/actions
    bpy.data.objects.remove(src_obj, do_unlink=True)
    for block_coll in (bpy.data.meshes, bpy.data.materials, bpy.data.armatures, bpy.data.actions, bpy.data.images):
        for item in list(block_coll):
            if item.users == 0:
                block_coll.remove(item)

    mat = _create_clay_material()

    # Reshape BodyMesh in BMesh
    _reshape_eliber_body(bm, sem_layer, collar_layer)
    _mark_body_uv_seams(bm, collar_layer)

    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    sem_tags = [int(v[sem_layer]) for v in bm.verts]
    collar_flags = [int(v[collar_layer]) for v in bm.verts]

    # Strip Eliber's legacy deform/UV/color layers before writing clean BodyMesh
    for dl in list(bm.verts.layers.deform):
        bm.verts.layers.deform.remove(dl)
    for uvl in list(bm.loops.layers.uv):
        bm.loops.layers.uv.remove(uvl)

    body_mesh = bpy.data.meshes.new("BodyMesh")
    bm.to_mesh(body_mesh)
    bm.free()
    invalid_fixed = body_mesh.validate(verbose=True)
    assert not invalid_fixed, "BodyMesh failed Blender mesh.validate()"
    for poly in body_mesh.polygons:
        poly.use_smooth = False

    body_obj = bpy.data.objects.new("BodyMesh", body_mesh)
    bpy.context.collection.objects.link(body_obj)
    body_obj.data.materials.append(mat)
    _unwrap_object_uvs(body_obj)

    # Build 31-bone Armature aligned to adapted BodyMesh
    arm_obj, joints = _build_armature_from_body(body_obj)
    body_obj.parent = arm_obj
    arm_mod = body_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True
    _assign_body_weights(body_obj, sem_tags, collar_flags, joints)

    # Build HeadMesh sharing exact 8-vert collar & (Head=0.70, Neck=0.30) weights
    _head_obj = _build_head_mesh_from_collar(mat, arm_obj)

    # Author Idle & Walk animations
    _build_animations(arm_obj, body_obj)

    # Assert zero external images or TEX_* nodes
    assert len([i for i in bpy.data.images if i.type not in ("RENDER_RESULT", "COMPOSITING")]) == 0

    _frame_3d_viewports_on_character()

    BLEND_OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_OUT), compress=False)
    print(f"SAVED_BLEND={BLEND_OUT} (blender={bpy.app.version_string}, compress=False)")

    _export_glb(GLB_OUT)


if __name__ == "__main__":
    try:
        adapt_eliber_to_female_base()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
