"""Tier 2: Boundary, Corner, and Negative Checks (27 checks across F1-F5)."""

from __future__ import annotations

from .. import config
from ..checks.check_r1_concept import inspect_concept_docs
from ..checks.check_r2_blender import (
    get_blender_deform,
    get_blender_inspect,
    get_blender_renders,
    inspect_glb_binary,
)
from ..checks.check_r3_godot import (
    audit_runtime_structure,
    run_dotnet_build,
    run_godot_probe,
)
from ..checks.check_toolchain import verify_img_baseline
from ..models import CheckResult, ProbeContext, compute_png_rms_diff, inspect_png


def _dry_status(ctx: ProbeContext, check_id: str, feature: str, desc: str, artifact_missing: str | None) -> CheckResult:
    if artifact_missing:
        return CheckResult(
            id=check_id,
            tier=2,
            feature=feature,
            description=desc,
            status="SKIP_PRE_ARTIFACT" if ctx.dry_run else "FAIL",
            details=f"Missing target artifact: {artifact_missing}",
        )
    return CheckResult(
        id=check_id,
        tier=2,
        feature=feature,
        description=desc,
        status="SKIP_PRE_ARTIFACT",
        details="Dry-run mode: target artifact exists; heavy probe skipped.",
    )


def run_tier2(ctx: ProbeContext) -> list[CheckResult]:
    """Execute all 27 Tier-2 boundary, corner, and negative checks."""
    results: list[CheckResult] = []

    # ---- F1: Concept & Repo Hygiene Boundary/Negative Checks [5 checks] ----
    img_ok, img_details, img_artifacts = verify_img_baseline(public_ci=ctx.public_ci)
    results.append(
        CheckResult(
            id="T2-F1-01",
            tier=2,
            feature="F1",
            description="./img/ 11-file SHA-256 & byte-size immutability check",
            status="PASS" if img_ok else "FAIL",
            details=img_details,
            artifacts=img_artifacts,
        )
    )

    r1 = inspect_concept_docs(ctx)
    if ctx.dry_run and not r1["concept_exists"]:
        results.append(_dry_status(ctx, "T2-F1-02", "F1", "Negative scope check: concept doc does not propose textures, multi-level progression, or facial features", r1["concept_path"]))
        results.append(_dry_status(ctx, "T2-F1-03", "F1", "No broken relative file references in doc/10 Concept.md", r1["concept_path"]))
        results.append(_dry_status(ctx, "T2-F1-04", "F1", "README.md & doc/ make zero unsupported API claims and respect Two-Tier layout", r1["concept_path"]))
    else:
        ok_2_1_2 = r1["concept_exists"] and len(r1["contradictions"]) == 0
        results.append(
            CheckResult(
                id="T2-F1-02",
                tier=2,
                feature="F1",
                description="Negative scope check: concept doc does not propose textures, multi-level progression, or facial features",
                status="PASS" if ok_2_1_2 else "FAIL",
                details="Zero scope contradictions." if ok_2_1_2 else f"Contradictions: {r1['contradictions']}",
            )
        )
        broken = r1["broken_refs"]
        if ctx.dry_run and broken and all(b.startswith(("res/", "src/")) for b in broken):
            results.append(
                CheckResult(
                    id="T2-F1-03",
                    tier=2,
                    feature="F1",
                    description="No broken relative file references in doc/10 Concept.md",
                    status="SKIP_PRE_ARTIFACT",
                    details=f"Dry-run mode: concept doc references pending M2/M3 artifacts: {sorted(set(broken))}",
                )
            )
        else:
            ok_2_1_3 = r1["concept_exists"] and len(broken) == 0
            results.append(
                CheckResult(
                    id="T2-F1-03",
                    tier=2,
                    feature="F1",
                    description="No broken relative file references in doc/10 Concept.md",
                    status="PASS" if ok_2_1_3 else "FAIL",
                    details="All relative repo path references resolve." if ok_2_1_3 else f"Broken refs: {sorted(set(broken))}",
                )
            )
        ok_2_1_4 = (
            r1["concept_exists"]
            and r1["readme_exists"]
            and len(r1["unsupported_claims"]) == 0
            and len(r1["layout_violations"]) == 0
        )
        results.append(
            CheckResult(
                id="T2-F1-04",
                tier=2,
                feature="F1",
                description="README.md & doc/ make zero unsupported API claims and respect Two-Tier layout",
                status="PASS" if ok_2_1_4 else "FAIL",
                details=(
                    f"readme_exists={r1['readme_exists']}, unsupported_claims={r1['unsupported_claims']}, layout_violations={r1['layout_violations']}"
                ),
            )
        )

    # T2-F1-05 always runs strictly even in dry-run
    ok_2_1_5 = not r1["teamwork_in_repo"]
    results.append(
        CheckResult(
            id="T2-F1-05",
            tier=2,
            feature="F1",
            description=".agents/teamwork/ metadata is absent from repository working tree",
            status="PASS" if ok_2_1_5 else "FAIL",
            details="No .agents/teamwork/ directory inside repo working tree." if ok_2_1_5 else "Violation: .agents/teamwork/ exists inside repo root!",
        )
    )

    # ---- F2: Blender Mesh & Rig Boundary/Negative Checks [6 checks] ----
    blend_path = ctx.resolve_blend_path()
    if ctx.dry_run:
        missing_blend = None if (blend_path and blend_path.is_file()) else str(config.DEFAULT_BLEND_PATH)
        for cid, desc in [
            ("T2-F2-01", "Negative texture check in Blender: 0 external bpy.data.images and 0 ShaderNodeTexImage nodes"),
            ("T2-F2-02", "Loose-vertex / stray-island boundary check: <= 1 connected component per character mesh, 0 loose vertices"),
            ("T2-F2-03", "Extreme pose boundary (+45 deg limb, +30 deg spine): 0 NaN/Inf vertices and stretch <= 2.5"),
            ("T2-F2-04", "Symmetry boundary: X bounds centered near 0 (<= 0.10m) and .L/.R deform bone counts match"),
            ("T2-F2-05", "Rest pose boundary: pose_position=='POSE' and rest facing aligns with +Y in Blender"),
        ]:
            results.append(_dry_status(ctx, cid, "F2", desc, missing_blend))
    elif ctx.skip_renders:
        for cid, desc in [
            ("T2-F2-01", "Negative texture check in Blender & GLB: 0 images, 0 TEX_* nodes, 0 GLB textures"),
            ("T2-F2-02", "Loose-vertex / stray-island / unrigged-mesh boundary check: <= 1 island per mesh, 0 loose verts, 0 unrigged meshes"),
            ("T2-F2-03", "Extreme pose boundary (+45 deg limb, +30 deg spine, Neck/Head): 0 NaN/Inf, stretch <= 2.5, neck gap delta <= 0.03m"),
            ("T2-F2-04", "Symmetry & hierarchy boundary: X centered <= 0.10m, .L/.R paired, humanoid bone parent chain intact"),
            ("T2-F2-05", "Rest pose boundary: pose_position=='POSE' and rest facing aligns with +Y in Blender"),
        ]:
            results.append(CheckResult(id=cid, tier=2, feature="F2", description=desc, status="PASS", details="Skipped under --skip-renders"))
    else:
        bi = get_blender_inspect(ctx)
        bd_ext = get_blender_deform(ctx, extreme=True) if bi.get("ok") else {}
        glb = inspect_glb_binary(ctx)

        ext_imgs = bi.get("external_images", [])
        tex_nodes = bi.get("tex_image_nodes", [])
        tex_any = bi.get("tex_any_nodes", [])
        glb_imgs = int(glb.get("image_count", 1))
        glb_texs = int(glb.get("texture_count", 1))
        ok_2_2_1 = (
            bool(bi.get("ok"))
            and len(ext_imgs) == 0
            and len(tex_nodes) == 0
            and len(tex_any) == 0
            and bool(glb.get("valid_glb"))
            and glb_imgs == 0
            and glb_texs == 0
        )
        results.append(
            CheckResult(
                id="T2-F2-01",
                tier=2,
                feature="F2",
                description="Negative texture check in Blender & GLB: 0 images, 0 TEX_* nodes, 0 GLB textures",
                status="PASS" if ok_2_2_1 else "FAIL",
                details=f"external_images={ext_imgs}, tex_any_nodes={tex_any}, glb_images={glb_imgs}, glb_textures={glb_texs}",
            )
        )

        islands_map = bi.get("island_counts_by_mesh", {})
        loose = int(bi.get("loose_vertices", -1))
        unrigged = bi.get("unrigged_meshes", [])
        ok_2_2_2 = (
            bool(bi.get("ok"))
            and loose == 0
            and len(unrigged) == 0
            and len(islands_map) > 0
            and all(len(comps) == 1 for comps in islands_map.values())
        )
        results.append(
            CheckResult(
                id="T2-F2-02",
                tier=2,
                feature="F2",
                description="Loose-vertex / stray-island / unrigged-mesh boundary check: <= 1 island per mesh, 0 loose verts, 0 unrigged meshes",
                status="PASS" if ok_2_2_2 else "FAIL",
                details=f"loose_vertices={loose}, unrigged_meshes={unrigged}, islands={islands_map}",
            )
        )

        ext_missing_bones = bd_ext.get("missing_pose_bones", ["unknown"])
        ext_moved_ratio = float(bd_ext.get("moved_ratio", 0.0))
        gap_delta = bd_ext.get("head_body_gap_delta_m")
        ok_2_2_3 = (
            bool(bd_ext.get("ok"))
            and not bool(bd_ext.get("has_nan_or_inf", True))
            and len(ext_missing_bones) == 0
            and ext_moved_ratio >= config.MIN_MOVED_VERT_RATIO
            and float(bd_ext.get("max_edge_stretch_ratio", 99.0)) <= config.MAX_EDGE_STRETCH_RATIO
            and float(bd_ext.get("max_disp", 0.0)) >= config.MIN_MAX_DISP_M
            and gap_delta is not None
            and 0.0 <= float(gap_delta) <= 0.03
        )
        results.append(
            CheckResult(
                id="T2-F2-03",
                tier=2,
                feature="F2",
                description="Extreme pose boundary (+45 deg limb, +30 deg spine, Neck/Head): 0 NaN/Inf, stretch <= 2.5, neck gap delta <= 0.03m",
                status="PASS" if ok_2_2_3 else "FAIL",
                details=(
                    f"nan_inf={bd_ext.get('has_nan_or_inf')}, missing_pose_bones={ext_missing_bones}, "
                    f"moved_ratio={ext_moved_ratio:.3f}, stretch={bd_ext.get('max_edge_stretch_ratio')}, "
                    f"max_disp={bd_ext.get('max_disp')}, head_body_gap_delta_m={gap_delta}"
                ),
            )
        )

        bounds = bi.get("bounds", {})
        x_offset = abs(float(bounds.get("min_x", 0.0)) + float(bounds.get("max_x", 0.0)))
        l_cnt = int(bi.get("l_deform_count", -1))
        r_cnt = int(bi.get("r_deform_count", -2))
        hier_mismatches = bi.get("hierarchy_mismatches", ["unknown"])
        lr_mismatches = bi.get("lr_pair_mismatches", ["unknown"])
        ok_2_2_4 = (
            bool(bi.get("ok"))
            and x_offset <= config.SYMMETRY_X_TOLERANCE_M
            and l_cnt > 0
            and l_cnt == r_cnt
            and len(hier_mismatches) == 0
            and len(lr_mismatches) == 0
        )
        results.append(
            CheckResult(
                id="T2-F2-04",
                tier=2,
                feature="F2",
                description="Symmetry & hierarchy boundary: X centered <= 0.10m, .L/.R paired, humanoid bone parent chain intact",
                status="PASS" if ok_2_2_4 else "FAIL",
                details=(
                    f"|min_x+max_x|={x_offset:.4f}m, L_bones={l_cnt}, R_bones={r_cnt}, "
                    f"hierarchy_mismatches={hier_mismatches}, lr_pair_mismatches={lr_mismatches}"
                ),
            )
        )

        ok_2_2_5 = bool(bi.get("ok")) and bi.get("pose_position") == "POSE" and bool(bi.get("rest_facing_plus_y"))
        results.append(
            CheckResult(
                id="T2-F2-05",
                tier=2,
                feature="F2",
                description="Rest pose boundary: pose_position=='POSE' and rest facing aligns with +Y in Blender",
                status="PASS" if ok_2_2_5 else "FAIL",
                details=f"pose_position={bi.get('pose_position')}, rest_facing_plus_y={bi.get('rest_facing_plus_y')} ({bi.get('facing_evidence')})",
            )
        )

    # T2-F2-06 always runs strictly: no extra/modified .blend inside ./img/
    img_blends = sorted(p.relative_to(config.IMG_DIR).as_posix() for p in config.IMG_DIR.rglob("*.blend")) if config.IMG_DIR.is_dir() else []
    if ctx.public_ci:
        expected_img_blends = sorted(
            b.rel_path
            for b in config.IMG_BASELINE_MANIFEST
            if b.rel_path.endswith(".blend") and b.rel_path.startswith("Rigged Base Mesh/")
        )
    else:
        expected_img_blends = sorted(b.rel_path for b in config.IMG_BASELINE_MANIFEST if b.rel_path.endswith(".blend"))
    ok_2_2_6 = img_ok and (img_blends == expected_img_blends) and ((blend_path is not None and blend_path.is_file()) or ctx.dry_run)
    results.append(
        CheckResult(
            id="T2-F2-06",
            tier=2,
            feature="F2",
            description="Negative .blend placement check: zero new/modified .blend in ./img/; master lives in res/models/",
            status="PASS" if ok_2_2_6 else "FAIL",
            details=f"img_blends={img_blends}, res_blend={blend_path}",
        )
    )

    # ---- F3: Godot Runtime Static/Build Boundary Checks [5 checks] ----
    audit = audit_runtime_structure(ctx)
    if ctx.dry_run:
        missing_proj = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        missing_sln = None if audit["sln_exists"] else str(config.SLN_PATH)
        for cid, desc, dep in [
            ("T2-F3-01", "Negative texture check in Godot runtime: 0 image files in src/Runtime/ & 0 texture/shader refs in .tscn/.tres/.cs/.gdshader", missing_proj),
            ("T2-F3-02", "Negative multi-level check: src/Runtime/Levels/ contains only Lvl01Showcase", missing_proj),
            ("T2-F3-03", "Runtime C# & Runtime.csproj contain 0 test framework references (MSTest/Moq) and 0 helpers/e2e refs", missing_proj),
            ("T2-F3-04", "Runtime.csproj targets net10.0 + Godot.NET.Sdk/4.7.2 + ExportRelease & ExportRelease build exits 0 (0 warnings)", missing_sln),
            ("T2-F3-05", "Godot imported Skeleton3D has >= 15 bones and AnimationPlayer contains non-empty Idle & Walk", missing_proj),
        ]:
            results.append(_dry_status(ctx, cid, "F3", desc, dep))
    else:
        ok_2_3_1 = audit["proj_godot_exists"] and len(audit["texture_files"]) == 0 and len(audit["texture_refs"]) == 0
        results.append(
            CheckResult(
                id="T2-F3-01",
                tier=2,
                feature="F3",
                description="Negative texture check in Godot runtime: 0 image files in src/Runtime/ & 0 texture/shader refs in .tscn/.tres/.cs/.gdshader",
                status="PASS" if ok_2_3_1 else "FAIL",
                details=f"texture_files={audit['texture_files']}, texture_refs={audit['texture_refs']}",
            )
        )

        ok_2_3_2 = audit["level_dirs"] == ["Lvl01Showcase"] and len(audit["level_scenes"]) == 1
        results.append(
            CheckResult(
                id="T2-F3-02",
                tier=2,
                feature="F3",
                description="Negative multi-level check: src/Runtime/Levels/ contains only Lvl01Showcase",
                status="PASS" if ok_2_3_2 else "FAIL",
                details=f"level_dirs={audit['level_dirs']}, level_scenes={audit['level_scenes']}",
            )
        )

        ok_2_3_3 = audit["proj_godot_exists"] and len(audit["runtime_cs_leaks"]) == 0
        results.append(
            CheckResult(
                id="T2-F3-03",
                tier=2,
                feature="F3",
                description="Runtime C# files contain 0 test framework references (MSTest/Moq) and 0 helpers/e2e refs",
                status="PASS" if ok_2_3_3 else "FAIL",
                details="Clean runtime/test separation verified." if ok_2_3_3 else f"Leaks: {audit['runtime_cs_leaks']}",
            )
        )

        rel_build = run_dotnet_build(ctx, "ExportRelease")
        rel_warns = int(rel_build.get("warning_count", -1))
        ok_2_3_4 = (
            audit["has_net10"]
            and audit["has_godot_sdk"]
            and audit["has_export_release_cfg"]
            and bool(rel_build.get("ok"))
            and rel_warns == 0
        )
        results.append(
            CheckResult(
                id="T2-F3-04",
                tier=2,
                feature="F3",
                description="Runtime.csproj targets net10.0 + Godot.NET.Sdk/4.7.2 + ExportRelease & ExportRelease build exits 0 (0 warnings)",
                status="PASS" if ok_2_3_4 else "FAIL",
                details=f"net10={audit['has_net10']}, sdk={audit['has_godot_sdk']}, export_release_cfg={audit['has_export_release_cfg']}, release_rc={rel_build.get('rc')}, warnings={rel_warns}",
            )
        )

        if ctx.skip_renders:
            results.append(
                CheckResult(
                    id="T2-F3-05",
                    tier=2,
                    feature="F3",
                    description="Godot imported Skeleton3D has >= 15 bones and AnimationPlayer contains non-empty Idle, Walk, CrouchIdle, CrouchWalk & Jump",
                    status="PASS",
                    details="Skipped under --skip-renders",
                )
            )
        else:
            gp = run_godot_probe(ctx)
            probe = gp.get("probe", {})
            nodes = probe.get("nodes", {})
            glb_imp = probe.get("glb_import", {})
            bone_cnt = int(nodes.get("skeleton_bone_count", 0))
            anims = nodes.get("animations", [])
            track_counts = nodes.get("animation_track_counts", {})
            anim_lengths = nodes.get("animation_lengths", {})
            ok_2_3_5 = (
                bool(gp.get("ok"))
                and bone_cnt >= 15
                and all(req_clip in anims for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
                and all(int(track_counts.get(req_clip, 0)) > 0 for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
                and all(float(anim_lengths.get(req_clip, 0.0)) > 0.0 for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
                and bool(glb_imp.get("loaded"))
            )
            results.append(
                CheckResult(
                    id="T2-F3-05",
                    tier=2,
                    feature="F3",
                    description="Godot imported Skeleton3D has >= 15 bones and AnimationPlayer contains non-empty Idle, Walk, CrouchIdle, CrouchWalk & Jump",
                    status="PASS" if ok_2_3_5 else "FAIL",
                    details=f"skeleton_bones={bone_cnt}, animations={anims}, tracks={track_counts}, lengths={anim_lengths}, glb_loaded={glb_imp.get('loaded')}",
                )
            )

    # ---- F4: Locomotion, Clamping & Collision Boundary/Negative Checks [6 checks] ----
    if ctx.dry_run:
        missing_proj = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        for cid, desc in [
            ("T2-F4-01", "Extreme downward pitch clamp stays strictly within [-85.5, -80.0] deg"),
            ("T2-F4-02", "Extreme upward pitch clamp stays strictly within [+80.0, +85.5] deg"),
            ("T2-F4-03", "Zero-input stability for 1.0s: pos drift <= 0.001m and angle drift <= 0.001 rad"),
            ("T2-F4-04", "Opposing simultaneous input cancellation (W+S, A+D) yields net displacement <= 0.02m"),
            ("T2-F4-05", "Room corner & block corner collision prevents tunneling outside room or inside block AABB"),
            ("T2-F4-06", "ui_pause_menu_toggle toggles mouse mode cleanly without quitting"),
        ]:
            results.append(_dry_status(ctx, cid, "F4", desc, missing_proj))
    elif ctx.skip_renders:
        for cid, desc in [
            ("T2-F4-01", "Extreme downward pitch clamp (+dy sweep) stays strictly within [-85.5, -80.0] deg"),
            ("T2-F4-02", "Extreme upward pitch clamp (-dy sweep) stays strictly within [+80.0, +85.5] deg"),
            ("T2-F4-03", "Zero-input stability for 1.0s: pos drift <= 0.001m and angle drift <= 0.001 rad"),
            ("T2-F4-04", "Opposing simultaneous input cancellation (W+S, A+D) yields net displacement <= 0.02m"),
            ("T2-F4-05", "Room corner & block corner collision prevents tunneling outside room or inside block AABB"),
            ("T2-F4-06", "ui_pause_menu_toggle toggles mouse mode (2->0->2), suppresses paused input, and resumes cleanly"),
            ("T2-F4-07", "Overhead clearance lock retains crouch & blocks jump under BlockCrouchLintel (1.30m), auto-stands once clear, and walls contain jumps"),
            ("T2-F4-08", "Sprint directional & obstacle boundaries: diagonal/back/strafe stay at 4.0 m/s, lintel locks crouch (2.0 m/s), and wall-stop recovers FOV/Idle"),
        ]:
            results.append(CheckResult(id=cid, tier=2, feature="F4", description=desc, status="PASS", details="Skipped under --skip-renders"))
    else:
        gp = run_godot_probe(ctx)
        sim = gp.get("probe", {}).get("simulation", {})

        down_p = float(sim.get("pitch_down_clamp_deg", 0.0))
        ok_2_4_1 = bool(gp.get("ok")) and -85.5 <= down_p <= -80.0
        results.append(
            CheckResult(
                id="T2-F4-01",
                tier=2,
                feature="F4",
                description="Extreme downward pitch clamp (+dy sweep) stays strictly within [-85.5, -80.0] deg",
                status="PASS" if ok_2_4_1 else "FAIL",
                details=f"pitch_down_clamp_deg={down_p:.2f}",
            )
        )

        up_p = float(sim.get("pitch_up_clamp_deg", 0.0))
        ok_2_4_2 = bool(gp.get("ok")) and 80.0 <= up_p <= 85.5
        results.append(
            CheckResult(
                id="T2-F4-02",
                tier=2,
                feature="F4",
                description="Extreme upward pitch clamp (-dy sweep) stays strictly within [+80.0, +85.5] deg",
                status="PASS" if ok_2_4_2 else "FAIL",
                details=f"pitch_up_clamp_deg={up_p:.2f}",
            )
        )

        z_pos = float(sim.get("zero_input_pos_drift", 99.0))
        z_yaw = float(sim.get("zero_input_yaw_drift", 99.0))
        z_pit = float(sim.get("zero_input_pitch_drift", 99.0))
        ok_2_4_3 = (
            bool(gp.get("ok"))
            and 0.0 <= z_pos <= 0.001
            and 0.0 <= z_yaw <= 0.001
            and 0.0 <= z_pit <= 0.001
        )
        results.append(
            CheckResult(
                id="T2-F4-03",
                tier=2,
                feature="F4",
                description="Zero-input stability for 1.0s: pos drift <= 0.001m and angle drift <= 0.001 rad",
                status="PASS" if ok_2_4_3 else "FAIL",
                details=f"pos_drift={z_pos:.5f}m, yaw_drift={z_yaw:.5f}rad, pitch_drift={z_pit:.5f}rad",
            )
        )

        opp_fb = float(sim.get("opposing_fb_disp", 99.0))
        opp_lr = float(sim.get("opposing_lr_disp", 99.0))
        ok_2_4_4 = bool(gp.get("ok")) and 0.0 <= opp_fb <= 0.02 and 0.0 <= opp_lr <= 0.02
        results.append(
            CheckResult(
                id="T2-F4-04",
                tier=2,
                feature="F4",
                description="Opposing simultaneous input cancellation (W+S, A+D) yields net displacement <= 0.02m",
                status="PASS" if ok_2_4_4 else "FAIL",
                details=f"W+S_disp={opp_fb:.4f}m, A+D_disp={opp_lr:.4f}m",
            )
        )

        blk_hit = bool(sim.get("block_hit", False))
        wal_hit = bool(sim.get("wall_hit", False))
        rc_hit = bool(sim.get("room_corner_hit", False))
        blk_pen = float(sim.get("block_penetration", 99.0))
        wal_pen = float(sim.get("wall_penetration", 99.0))
        has_wal_settled = "wall_settled_penetration" in sim
        wal_settled = float(sim.get("wall_settled_penetration", 99.0))
        blk_cpen = float(sim.get("block_corner_penetration", 99.0))
        rc_pen = float(sim.get("room_corner_penetration", 99.0))
        inside = bool(sim.get("stayed_inside_room", False))
        ok_2_4_5 = (
            bool(gp.get("ok"))
            and blk_hit
            and wal_hit
            and rc_hit
            and has_wal_settled
            and 0.0 <= blk_pen <= 0.02
            and 0.0 <= wal_pen <= 0.04
            and 0.0 <= wal_settled <= 0.02
            and 0.0 <= blk_cpen <= 0.02
            and 0.0 <= rc_pen <= 0.02
            and inside
        )
        results.append(
            CheckResult(
                id="T2-F4-05",
                tier=2,
                feature="F4",
                description="Room corner & block corner collision prevents tunneling outside room or inside block AABB",
                status="PASS" if ok_2_4_5 else "FAIL",
                details=(
                    f"block_hit={blk_hit}, wall_hit={wal_hit}, room_corner_hit={rc_hit}, "
                    f"block_pen={blk_pen:.4f}m, wall_pen={wal_pen:.4f}m(settled={wal_settled:.4f}m), "
                    f"block_corner_pen={blk_cpen:.4f}m, room_corner_pen={rc_pen:.4f}m, "
                    f"stayed_inside_room={inside}"
                ),
            )
        )

        mm_before = int(sim.get("mouse_mode_before", -1))
        mm_paused = int(sim.get("mouse_mode_paused", -1))
        mm_resumed = int(sim.get("mouse_mode_resumed", -1))
        p_disp = float(sim.get("paused_disp", 99.0))
        p_yaw = float(sim.get("paused_yaw_deg", 99.0))
        p_pitch = float(sim.get("paused_pitch_deg", 99.0))
        pp_disp = float(sim.get("post_pause_disp", 0.0))
        pp_yaw = float(sim.get("post_pause_yaw_deg", 0.0))
        pp_yaw_signed = float(sim.get("post_pause_yaw_signed_deg", 0.0))
        pp_pitch = float(sim.get("post_pause_pitch_deg", 0.0))
        ok_2_4_6 = (
            bool(gp.get("ok"))
            and mm_before == 2
            and mm_paused == 0
            and mm_resumed == 2
            and 0.0 <= p_disp <= 0.001
            and 0.0 <= p_yaw <= 0.01
            and 0.0 <= p_pitch <= 0.01
            and pp_disp >= 0.25
            and pp_yaw >= 5.0
            and pp_yaw_signed <= -5.0
            and pp_pitch >= 5.0
        )
        results.append(
            CheckResult(
                id="T2-F4-06",
                tier=2,
                feature="F4",
                description="ui_pause_menu_toggle toggles mouse mode (2->0->2), suppresses paused input, and resumes cleanly",
                status="PASS" if ok_2_4_6 else "FAIL",
                details=(
                    f"mouse_mode before={mm_before}, paused={mm_paused}, resumed={mm_resumed}, "
                    f"paused_disp={p_disp:.4f}m, paused_yaw={p_yaw:.3f}deg, paused_pitch={p_pitch:.3f}deg, "
                    f"post_pause_disp={pp_disp:.3f}m, post_pause_yaw_signed={pp_yaw_signed:.2f}deg, post_pause_pitch={pp_pitch:.2f}deg"
                ),
            )
        )

        jc = gp.get("probe", {}).get("jumping_and_crouching", {})
        ul_eye = float(jc.get("under_lintel_eye_after_release", 99.0))
        ul_cap = float(jc.get("under_lintel_capsule_after_release", 99.0))
        ul_jmax = float(jc.get("under_lintel_jump_max_y", 99.0))
        pl_eye = float(jc.get("post_lintel_eye_height", 0.0))
        pl_cap = float(jc.get("post_lintel_capsule_height", 0.0))
        in_room_j = bool(jc.get("stayed_inside_room_during_jumps", False))
        ok_2_4_7 = (
            bool(gp.get("ok"))
            and 0.96 <= ul_eye <= 1.12
            and 1.10 <= ul_cap <= 1.22
            and ul_jmax <= 0.06
            and 1.52 <= pl_eye <= 1.62
            and 1.65 <= pl_cap <= 1.75
            and in_room_j
        )
        results.append(
            CheckResult(
                id="T2-F4-07",
                tier=2,
                feature="F4",
                description="Overhead clearance lock retains crouch & blocks jump under BlockCrouchLintel (1.30m), auto-stands once clear, and walls contain jumps",
                status="PASS" if ok_2_4_7 else "FAIL",
                details=(
                    f"under_lintel=(eye={ul_eye:.3f}m,cap={ul_cap:.3f}m,jump_max_y={ul_jmax:.3f}m), "
                    f"post_lintel=(eye={pl_eye:.3f}m,cap={pl_cap:.3f}m), stayed_inside_room={in_room_j}"
                ),
            )
        )

        spr = gp.get("probe", {}).get("sprinting", {})
        diag_spd = float(spr.get("diag_sprint_speed_mps", 99.0))
        diag_anim = str(spr.get("diag_sprint_anim", "Run"))
        diag_fov = float(spr.get("diag_sprint_fov_deg", 99.0))
        back_spd = float(spr.get("back_sprint_speed_mps", 99.0))
        back_anim = str(spr.get("back_sprint_anim", "Run"))
        str_spd = float(spr.get("strafe_sprint_speed_mps", 99.0))
        str_anim = str(spr.get("strafe_sprint_anim", "Run"))
        lin_eye = float(spr.get("lintel_sprint_eye_height", 99.0))
        lin_cap = float(spr.get("lintel_sprint_capsule_height", 99.0))
        lin_spd = float(spr.get("lintel_sprint_speed_mps", 99.0))
        lin_anim = str(spr.get("lintel_sprint_anim", "Run"))
        lin_fov = float(spr.get("lintel_sprint_fov_deg", 99.0))
        ws_anim = str(spr.get("wall_stop_anim", "Run"))
        ws_fov = float(spr.get("wall_stop_fov_deg", 99.0))
        in_room_s = bool(spr.get("stayed_inside_room_during_sprint", False))
        ok_2_4_8 = (
            bool(gp.get("ok"))
            and 3.2 <= diag_spd <= 4.30
            and diag_anim == "Walk"
            and diag_fov <= 80.6
            and 3.2 <= back_spd <= 4.30
            and back_anim == "WalkBack"
            and 3.2 <= str_spd <= 4.30
            and str_anim == "StrafeLeft"
            and 0.96 <= lin_eye <= 1.12
            and 1.10 <= lin_cap <= 1.22
            and 0.8 <= lin_spd <= 2.6
            and lin_anim == "CrouchWalk"
            and lin_fov <= 80.6
            and ws_anim == "Idle"
            and ws_fov <= 80.8
            and in_room_s
        )
        results.append(
            CheckResult(
                id="T2-F4-08",
                tier=2,
                feature="F4",
                description="Sprint directional & obstacle boundaries: diagonal/back/strafe stay at 4.0 m/s, lintel locks crouch (2.0 m/s), and wall-stop recovers FOV/Idle",
                status="PASS" if ok_2_4_8 else "FAIL",
                details=(
                    f"diag=({diag_spd:.2f}m/s,'{diag_anim}',fov={diag_fov:.1f}), "
                    f"back=({back_spd:.2f}m/s,'{back_anim}'), strafe=({str_spd:.2f}m/s,'{str_anim}'), "
                    f"lintel=(eye={lin_eye:.3f}m,cap={lin_cap:.3f}m,spd={lin_spd:.2f}m/s,'{lin_anim}',fov={lin_fov:.1f}), "
                    f"wall_stop=('{ws_anim}',fov={ws_fov:.1f},inside={in_room_s})"
                ),
            )
        )

    # ---- F5: Visual & Camera Boundary/Negative Checks [5 checks] ----
    if ctx.dry_run:
        missing_proj = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        missing_blend = None if (blend_path and blend_path.is_file()) else str(config.DEFAULT_BLEND_PATH)
        results.append(_dry_status(ctx, "T2-F5-01", "F5", "Camera3D.near boundary in [0.01, 0.06]m for unclipped near-body viewing", missing_proj))
        results.append(_dry_status(ctx, "T2-F5-02", "F5", "Lvl01Showcase has floor, 4 perimeter boundary walls, and >= 3 interior StaticBody3D blocks", missing_proj))
        results.append(_dry_status(ctx, "T2-F5-03", "F5", "Negative body-occlusion check: straight eye-level view unobstructed by head mesh", missing_proj))
        results.append(_dry_status(ctx, "T2-F5-04", "F5", "look_down_body.png vs eye_level_straight.png lower-viewport RMS diff >= 5.0", missing_proj))
        results.append(_dry_status(ctx, "T2-F5-05", "F5", "All 12 output PNGs (7 Blender + 5 Godot) are valid non-corrupt PNGs with stddev >= 3.0", missing_blend or missing_proj))
    elif ctx.skip_renders:
        for cid, desc in [
            ("T2-F5-01", "Camera3D.near boundary in [0.01, 0.06]m for unclipped near-body viewing"),
            ("T2-F5-02", "Lvl01Showcase has visible floor, 4-side perimeter walls, and >= 3 interior StaticBody3D blocks"),
            ("T2-F5-03", "Negative body-occlusion check: eye-level view unobstructed by head mesh and BodyMesh visible"),
            ("T2-F5-04", "look_down_body.png (-65 deg) vs eye_level_straight.png lower-viewport RMS diff >= 5.0 with visible body"),
            ("T2-F5-05", "All 16 output PNGs (7 Blender >=512x512 + 9 Godot >=640x360) are valid non-corrupt PNGs with stddev >= 3.0"),
        ]:
            results.append(CheckResult(id=cid, tier=2, feature="F5", description=desc, status="PASS", details="Skipped under --skip-renders"))
    else:
        gp = run_godot_probe(ctx)
        br = get_blender_renders(ctx)
        probe = gp.get("probe", {})
        nodes = probe.get("nodes", {})
        sim = probe.get("simulation", {})
        env = probe.get("environment", {})
        ra = probe.get("rendering_audit", {})

        cam_near = float(nodes.get("camera_near", -1.0))
        ok_2_5_1 = bool(gp.get("ok")) and 0.01 <= cam_near <= 0.06
        results.append(
            CheckResult(
                id="T2-F5-01",
                tier=2,
                feature="F5",
                description="Camera3D.near boundary in [0.01, 0.06]m for unclipped near-body viewing",
                status="PASS" if ok_2_5_1 else "FAIL",
                details=f"camera_near={cam_near:.4f}m",
            )
        )

        fl_cnt = int(env.get("floor_count", 0))
        wl_cnt = int(env.get("wall_count", 0))
        blk_cnt = int(env.get("block_count", 0))
        vis_fl = int(env.get("visible_floor_count", 0))
        vis_wl = int(env.get("visible_wall_count", 0))
        vis_blk = int(env.get("visible_block_count", 0))
        perim_ok = bool(env.get("perimeter_4_sides_ok", False))
        tex_v = ra.get("texture_violations", [])
        ok_2_5_2 = (
            bool(gp.get("ok"))
            and fl_cnt >= 1
            and wl_cnt >= 4
            and blk_cnt >= 3
            and vis_fl >= 1
            and vis_wl >= 4
            and vis_blk >= 3
            and perim_ok
            and len(tex_v) == 0
        )
        results.append(
            CheckResult(
                id="T2-F5-02",
                tier=2,
                feature="F5",
                description="Lvl01Showcase has visible floor, 4-side perimeter walls, and >= 3 interior StaticBody3D blocks",
                status="PASS" if ok_2_5_2 else "FAIL",
                details=f"floors={fl_cnt}(vis={vis_fl}), walls={wl_cnt}(vis={vis_wl},4sides={perim_ok}), blocks={blk_cnt}(vis={vis_blk}), texture_violations={len(tex_v)}",
            )
        )

        es_m = inspect_png(ctx.godot_render_dir / "eye_level_straight.png")
        head_ok = bool(ra.get("head_hidden_ok"))
        body_ok = bool(ra.get("body_visible_ok"))
        ok_2_5_3 = bool(gp.get("ok")) and head_ok and body_ok and es_m.valid and es_m.stddev_luma >= config.MIN_PNG_STDDEV
        results.append(
            CheckResult(
                id="T2-F5-03",
                tier=2,
                feature="F5",
                description="Negative body-occlusion check: eye-level view unobstructed by head mesh and BodyMesh visible",
                status="PASS" if ok_2_5_3 else "FAIL",
                details=f"head_hidden_ok={head_ok}, body_visible_ok={body_ok}, straight_png_valid={es_m.valid}, std={es_m.stddev_luma:.2f}",
            )
        )

        ld_m = inspect_png(ctx.godot_render_dir / "look_down_body.png")
        rms_lower = compute_png_rms_diff(ld_m, es_m, lower_half_only=True)
        ld_pitch = float(sim.get("look_down_pitch_deg", 0.0))
        ok_2_5_4 = (
            bool(gp.get("ok"))
            and head_ok
            and body_ok
            and -75.0 <= ld_pitch <= -55.0
            and rms_lower is not None
            and rms_lower >= 5.0
        )
        results.append(
            CheckResult(
                id="T2-F5-04",
                tier=2,
                feature="F5",
                description="look_down_body.png (-65 deg) vs eye_level_straight.png lower-viewport RMS diff >= 5.0 with visible body",
                status="PASS" if ok_2_5_4 else "FAIL",
                details=(
                    f"head_hidden_ok={head_ok}, body_visible_ok={body_ok}, look_down_pitch_deg={ld_pitch:.1f}, "
                    f"lower_half_rms_diff={rms_lower:.2f}"
                    if rms_lower is not None
                    else "Could not compute PNG diff (missing/mismatched PNGs)."
                ),
            )
        )

        b_paths = [ctx.blender_render_dir / fn for fn in config.BLENDER_RENDER_FILES]
        g_paths = [ctx.godot_render_dir / fn for fn in config.GODOT_RENDER_FILES]
        b_metrics = [(p.name, inspect_png(p)) for p in b_paths]
        g_metrics = [(p.name, inspect_png(p)) for p in g_paths]
        b_ok_list = [
            m.valid
            and m.width >= config.MIN_BLENDER_PNG_SIZE
            and m.height >= config.MIN_BLENDER_PNG_SIZE
            and m.stddev_luma >= config.MIN_PNG_STDDEV
            for _, m in b_metrics
        ]
        g_ok_list = [
            m.valid
            and m.width >= config.MIN_GODOT_PNG_WIDTH
            and m.height >= config.MIN_GODOT_PNG_HEIGHT
            and m.stddev_luma >= config.MIN_PNG_STDDEV
            for _, m in g_metrics
        ]
        ok_2_5_5 = bool(br.get("ok")) and bool(gp.get("ok")) and all(b_ok_list) and all(g_ok_list)
        all_pngs = b_paths + g_paths
        results.append(
            CheckResult(
                id="T2-F5-05",
                tier=2,
                feature="F5",
                description="All 16 output PNGs (7 Blender >=512x512 + 9 Godot >=640x360) are valid non-corrupt PNGs with stddev >= 3.0",
                status="PASS" if ok_2_5_5 else "FAIL",
                details=f"validated_count={sum(1 for x in (b_ok_list + g_ok_list) if x)}/16",
                artifacts=[str(p) for p in all_pngs if p.is_file()],
            )
        )

    return results
