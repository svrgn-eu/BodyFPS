"""Tier 4: Realistic End-to-End Showcase Scenarios (5 scenarios)."""

from __future__ import annotations

from pathlib import Path

from .. import config
from ..checks.check_r1_concept import inspect_concept_docs
from ..checks.check_r2_blender import (
    get_blender_deform,
    get_blender_inspect,
    get_blender_renders,
    get_male_blender_inspect,
    inspect_glb_binary,
    inspect_male_glb_binary,
)
from ..checks.check_r3_godot import (
    audit_runtime_structure,
    run_dotnet_build,
    run_dotnet_test,
    run_godot_import,
    run_godot_probe,
)
from ..checks.check_toolchain import verify_img_baseline
from ..models import CheckResult, PngMetrics, ProbeContext, compute_png_rms_diff, inspect_png


def _png_ok(path: Path, min_w: int, min_h: int) -> tuple[PngMetrics, bool]:
    """Inspect a PNG and enforce validity, minimum dimensions, and minimum luminance stddev."""
    metrics = inspect_png(path)
    ok = (
        metrics.valid
        and metrics.width >= min_w
        and metrics.height >= min_h
        and metrics.stddev_luma >= config.MIN_PNG_STDDEV
    )
    return metrics, ok


def _dry_status(ctx: ProbeContext, check_id: str, feature: str, desc: str, missing: str | None) -> CheckResult:
    if missing:
        return CheckResult(
            id=check_id,
            tier=4,
            feature=feature,
            description=desc,
            status="SKIP_PRE_ARTIFACT" if ctx.dry_run else "FAIL",
            details=f"Missing target artifact(s): {missing}",
        )
    return CheckResult(
        id=check_id,
        tier=4,
        feature=feature,
        description=desc,
        status="SKIP_PRE_ARTIFACT",
        details="Dry-run mode: end-to-end scenario skipped.",
    )


def run_tier4(ctx: ProbeContext) -> list[CheckResult]:
    """Execute all 5 Tier-4 realistic end-to-end showcase scenarios."""
    results: list[CheckResult] = []
    r1 = inspect_concept_docs(ctx)
    blend_path = ctx.resolve_blend_path()
    audit = audit_runtime_structure(ctx)

    if ctx.dry_run:
        miss_1 = None if (r1["concept_exists"] and blend_path) else f"{r1['concept_path']} / {config.DEFAULT_BLEND_PATH}"
        miss_2 = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        miss_4 = None if (blend_path and config.GLB_PATH.is_file() and audit["proj_godot_exists"]) else f"{config.GLB_PATH} / {config.PROJECT_GODOT_PATH}"
        miss_5 = miss_1 or miss_4 or (None if audit["sln_exists"] else str(config.SLN_PATH))
        results.append(_dry_status(ctx, "T4-01", "F1,F2,F5", "End-to-End Concept-to-Asset Consistency Audit", miss_1))
        results.append(_dry_status(ctx, "T4-02", "F3,F4,F5", "Full Showcase Boot, Idle First-Person Downward Body Check & Clean Exit", miss_2))
        results.append(_dry_status(ctx, "T4-03", "F3,F4,F5", "Continuous Room Navigation & Interior Block Obstacle Course", miss_2))
        results.append(_dry_status(ctx, "T4-04", "F2,F3,F5", "Multi-Angle Blender Inspection + Godot GLB Import & Render Parity", miss_4))
        results.append(_dry_status(ctx, "T4-05", "F1,F2,F3,F4,F5", "Full Clean-State Showcase Walkthrough (Build, Test, Simulate, Render, Immutability)", miss_5))
        return results

    img_ok, _, _ = verify_img_baseline(public_ci=ctx.public_ci)
    bi = get_blender_inspect(ctx)
    m_bi = get_male_blender_inspect(ctx)
    bd = get_blender_deform(ctx, extreme=False) if bi.get("ok") else {}
    br = get_blender_renders(ctx)
    glb = inspect_glb_binary(ctx)
    m_glb = inspect_male_glb_binary(ctx)
    db = run_dotnet_build(ctx, "Debug")
    rel_db = run_dotnet_build(ctx, "ExportRelease")
    dt = run_dotnet_test(ctx)
    gi = run_godot_import(ctx)
    gp = run_godot_probe(ctx)
    img_post_ok, _, _ = verify_img_baseline(public_ci=ctx.public_ci)

    probe = gp.get("probe", {})
    nodes = probe.get("nodes", {})
    env = probe.get("environment", {})
    sim = probe.get("simulation", {})
    ra = probe.get("rendering_audit", {})
    glb_imp = probe.get("glb_import", {})

    b_paths = [ctx.blender_render_dir / fn for fn in config.BLENDER_RENDER_FILES]
    g_paths = [ctx.godot_render_dir / fn for fn in config.GODOT_RENDER_FILES]

    # T4-01: Concept-to-Asset Consistency Audit
    b_png_checks = [_png_ok(p, config.MIN_BLENDER_PNG_SIZE, config.MIN_BLENDER_PNG_SIZE) for p in b_paths]
    b_pngs_ok = all(ok for _, ok in b_png_checks)
    bounds = bi.get("bounds", {})
    b_height = float(bounds.get("height", 0.0))
    b_width_x = float(bounds.get("width_x", 99.0))
    b_min_z = float(bounds.get("min_z", 99.0))
    b_actions = bi.get("action_names", [])
    b_l_cnt = int(bi.get("l_deform_count", -1))
    b_r_cnt = int(bi.get("r_deform_count", -2))
    bd_gap_delta = bd.get("head_body_gap_delta_m")
    ok_4_01 = (
        img_ok
        and r1["concept_exists"]
        and r1["concept_bytes"] >= 1500
        and r1["heading_count"] >= 3
        and r1["has_camera_body"]
        and r1["has_room_mechanics"]
        and r1["has_mesh_rig"]
        and len(r1["contradictions"]) == 0
        and len(r1["broken_refs"]) == 0
        and bool(r1["specs_align_godot_cs"])
        and len(r1["unsupported_claims"]) == 0
        and len(r1["layout_violations"]) == 0
        and not bool(r1["teamwork_in_repo"])
        and bool(bi.get("ok"))
        and (blend_path is not None)
        and (config.IMG_DIR not in blend_path.parents)
        and config.HEIGHT_MIN_M <= b_height <= config.HEIGHT_MAX_M
        and b_width_x < b_height
        and abs(b_min_z) <= config.SOLE_Z_TOLERANCE_M
        and config.TRIS_MIN <= int(bi.get("total_tris", 0)) <= config.TRIS_MAX
        and bool(bi.get("rest_facing_plus_y"))
        and bi.get("pose_position") == "POSE"
        and len(bi.get("missing_required_bones", ["x"])) == 0
        and len(bi.get("hierarchy_mismatches", ["x"])) == 0
        and b_l_cnt > 0
        and b_l_cnt == b_r_cnt
        and len(bi.get("lr_pair_mismatches", ["x"])) == 0
        and int(bi.get("total_verts", 0)) > 0
        and int(bi.get("unweighted_verts", -1)) == 0
        and int(bi.get("non_normalized_verts", -1)) == 0
        and int(bi.get("loose_vertices", -1)) == 0
        and len(bi.get("unrigged_meshes", ["x"])) == 0
        and bool(bi.get("has_separate_head_mesh"))
        and len(bi.get("body_mesh_names", [])) > 0
        and int(bi.get("head_small_islands", -1)) == 0
        and 0.0 < float(bi.get("head_vert_ratio", 1.0)) <= config.MAX_HEAD_VERT_RATIO
        and len(bi.get("external_images", [1])) == 0
        and len(bi.get("tex_any_nodes", [1])) == 0
        and int(bi.get("material_count", 0)) >= 1
        and all(req_clip in b_actions for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        and float(bi.get("run_min_z", -99.0)) >= -0.005
        and float(bi.get("run_min_cam_dist", 0.0)) >= 0.065
        and bool(m_bi.get("ok"))
        and float(m_bi.get("run_min_z", -99.0)) >= -0.005
        and float(m_bi.get("run_min_cam_dist", 0.0)) >= 0.065
        and bool(bd.get("ok"))
        and float(bd.get("max_disp", 0.0)) >= config.MIN_MAX_DISP_M
        and float(bd.get("moved_ratio", 0.0)) >= config.MIN_MOVED_VERT_RATIO
        and float(bd.get("max_edge_stretch_ratio", 99.0)) <= config.MAX_EDGE_STRETCH_RATIO
        and not bool(bd.get("has_nan_or_inf", True))
        and len(bd.get("missing_pose_bones", ["x"])) == 0
        and bd_gap_delta is not None
        and 0.0 <= float(bd_gap_delta) <= 0.03
        and bool(br.get("ok"))
        and len(br.get("posed_bones", [])) >= 10
        and b_pngs_ok
    )
    t4_01_artifacts: list[str] = []
    if r1["concept_exists"]:
        t4_01_artifacts.append(r1["concept_path"])
    if blend_path and blend_path.is_file():
        t4_01_artifacts.append(str(blend_path))
    t4_01_artifacts.extend(str(p) for p in b_paths if p.is_file())
    results.append(
        CheckResult(
            id="T4-01",
            tier=4,
            feature="F1,F2,F5",
            description="End-to-End Concept-to-Asset Consistency Audit",
            status="PASS" if ok_4_01 else "FAIL",
            details=(
                f"img_ok={img_ok}, concept_ok={r1['concept_exists']}, broken_refs={len(r1['broken_refs'])}, "
                f"blend_ok={bi.get('ok')}(h={b_height:.3f}m,tris={bi.get('total_tris')},mats={bi.get('material_count')}), "
                f"deform_ok={bd.get('ok')}(moved={bd.get('moved_ratio', 0.0):.3f},gap_delta={bd_gap_delta}), "
                f"posed_bones={len(br.get('posed_bones', []))}, renders_ok={b_pngs_ok}"
            ),
            artifacts=t4_01_artifacts,
        )
    )

    # T4-02: Full Showcase Boot, Idle First-Person Downward Body Check & Clean Exit
    es_path = ctx.godot_render_dir / "eye_level_straight.png"
    ld_path = ctx.godot_render_dir / "look_down_body.png"
    es_m, es_ok = _png_ok(es_path, config.MIN_GODOT_PNG_WIDTH, config.MIN_GODOT_PNG_HEIGHT)
    ld_m, ld_ok = _png_ok(ld_path, config.MIN_GODOT_PNG_WIDTH, config.MIN_GODOT_PNG_HEIGHT)
    ld_lower_rms = compute_png_rms_diff(ld_m, es_m, lower_half_only=True) or 0.0
    ld_pitch = float(sim.get("look_down_pitch_deg", 0.0))
    z_pos = float(sim.get("zero_input_pos_drift", 99.0))
    z_yaw = float(sim.get("zero_input_yaw_drift", 99.0))
    z_pit = float(sim.get("zero_input_pitch_drift", 99.0))
    ok_4_02 = (
        bool(gp.get("ok"))
        and bool(nodes.get("has_player"))
        and bool(nodes.get("has_camera"))
        and 1.45 <= float(nodes.get("camera_eye_height", -1.0)) <= 1.75
        and 0.01 <= float(nodes.get("camera_near", -1.0)) <= 0.06
        and int(nodes.get("initial_mouse_mode", -1)) == 2
        and "idle" in str(sim.get("idle_anim_at_start", "")).lower()
        and 0.0 <= z_pos <= 0.001
        and 0.0 <= z_yaw <= 0.001
        and 0.0 <= z_pit <= 0.001
        and -75.0 <= ld_pitch <= -55.0
        and bool(ra.get("head_hidden_ok"))
        and bool(ra.get("body_visible_ok"))
        and es_ok
        and ld_ok
        and ld_lower_rms >= 5.0
    )
    results.append(
        CheckResult(
            id="T4-02",
            tier=4,
            feature="F3,F4,F5",
            description="Full Showcase Boot, Idle First-Person Downward Body Check & Clean Exit",
            status="PASS" if ok_4_02 else "FAIL",
            details=(
                f"probe_ok={gp.get('ok')}, eye_h={nodes.get('camera_eye_height')}, near={nodes.get('camera_near')}, "
                f"mm={nodes.get('initial_mouse_mode')}, idle='{sim.get('idle_anim_at_start')}', "
                f"drift=({z_pos:.5f},{z_yaw:.5f},{z_pit:.5f}), ld_pitch={ld_pitch:.1f}deg, "
                f"head_hidden={ra.get('head_hidden_ok')}, body_visible={ra.get('body_visible_ok')}, "
                f"straight_ok={es_ok}, down_ok={ld_ok}, lower_rms={ld_lower_rms:.2f}"
            ),
            artifacts=[str(p) for p in (es_path, ld_path) if p.is_file()],
        )
    )

    # T4-03: Continuous Room Navigation & Interior Block Obstacle Course
    fb_path = ctx.godot_render_dir / "facing_block.png"
    fw_path = ctx.godot_render_dir / "facing_wall.png"
    wld_path = ctx.godot_render_dir / "walking_look_down.png"
    fb_m, fb_ok = _png_ok(fb_path, config.MIN_GODOT_PNG_WIDTH, config.MIN_GODOT_PNG_HEIGHT)
    fw_m, fw_ok = _png_ok(fw_path, config.MIN_GODOT_PNG_WIDTH, config.MIN_GODOT_PNG_HEIGHT)
    wld_m, wld_ok = _png_ok(wld_path, config.MIN_GODOT_PNG_WIDTH, config.MIN_GODOT_PNG_HEIGHT)
    fb_lower_rms = compute_png_rms_diff(fb_m, es_m, lower_half_only=True) or 0.0
    fw_lower_rms = compute_png_rms_diff(fw_m, es_m, lower_half_only=True) or 0.0
    wld_lower_rms = compute_png_rms_diff(wld_m, es_m, lower_half_only=True) or 0.0
    wld_ld_rms = compute_png_rms_diff(wld_m, ld_m) or 0.0

    blk_pen = float(sim.get("block_penetration", 99.0))
    blk_cpen = float(sim.get("block_corner_penetration", 99.0))
    wal_pen = float(sim.get("wall_penetration", 99.0))
    wal_set = float(sim.get("wall_settled_penetration", 99.0))
    rc_pen = float(sim.get("room_corner_penetration", 99.0))
    opp_fb = float(sim.get("opposing_fb_disp", 99.0))
    opp_lr = float(sim.get("opposing_lr_disp", 99.0))
    p_disp = float(sim.get("paused_disp", 99.0))
    p_yaw = float(sim.get("paused_yaw_deg", 99.0))
    p_pitch = float(sim.get("paused_pitch_deg", 99.0))
    has_walk_pos = "walk_anim_pos_mid" in sim and "walk_anim_pos_during" in sim
    walk_pos_mid = float(sim.get("walk_anim_pos_mid", 0.0))
    walk_pos_during = float(sim.get("walk_anim_pos_during", 0.0))

    jc = probe.get("jumping_and_crouching", {})
    jc_ok = (
        float(jc.get("jump_apex_y", 0.0)) > 0.65
        and bool(jc.get("jump_landed_on_floor", False))
        and bool(jc.get("low_step_on_floor", False))
        and 0.44 <= float(jc.get("low_step_landed_y", 0.0)) <= 0.58
        and bool(jc.get("step_off_on_floor", False))
        and abs(float(jc.get("step_off_y", 99.0))) <= 0.04
        and bool(jc.get("lintel_standing_blocked", False))
        and 0.96 <= float(jc.get("crouch_eye_height", 99.0)) <= 1.08
        and 1.10 <= float(jc.get("crouch_capsule_height", 99.0)) <= 1.20
        and str(jc.get("crouch_idle_anim", "")) == "CrouchIdle"
        and str(jc.get("crouch_walk_anim", "")) == "CrouchWalk"
        and 1.10 <= float(jc.get("under_lintel_capsule_after_release", 99.0)) <= 1.22
        and float(jc.get("under_lintel_jump_max_y", 99.0)) <= 0.06
        and 1.65 <= float(jc.get("post_lintel_capsule_height", 0.0)) <= 1.75
        and bool(jc.get("stayed_inside_room_during_jumps", False))
    )

    spr = probe.get("sprinting", {})
    spr_ok = (
        float(spr.get("sprint_05s_disp", 0.0)) >= 2.85
        and float(spr.get("sprint_05s_disp", 0.0)) >= (float(spr.get("walk_05s_disp", 99.0)) * 1.40)
        and str(spr.get("sprint_anim", "")) == "Run"
        and 83.2 <= float(spr.get("sprint_fov_deg", 0.0)) <= 84.5
        and 79.5 <= float(spr.get("post_sprint_fov_deg", 99.0)) <= 80.5
        and float(spr.get("diag_sprint_speed_mps", 99.0)) <= 4.30
        and str(spr.get("diag_sprint_anim", "")) == "Walk"
        and str(spr.get("lintel_sprint_anim", "")) == "CrouchWalk"
        and float(spr.get("lintel_sprint_speed_mps", 99.0)) <= 2.6
        and float(spr.get("sprint_jump_horiz_dist", 0.0)) >= (float(spr.get("walk_jump_horiz_dist", 99.0)) + 1.1)
        and str(spr.get("sprint_jump_airborne_anim", "")) == "Jump"
        and str(spr.get("sprint_jump_post_land_anim", "")) == "Run"
        and str(spr.get("wall_stop_anim", "")) == "Idle"
        and str(spr.get("male_sprint_anim", "")) == "Run"
        and bool(spr.get("stayed_inside_room_during_sprint", False))
    )

    ok_4_03 = (
        bool(gp.get("ok"))
        and jc_ok
        and spr_ok
        and bool(env.get("perimeter_4_sides_ok"))
        and int(env.get("floor_count", 0)) >= 1
        and int(env.get("wall_count", 0)) >= 4
        and int(env.get("block_count", 0)) >= 3
        and int(env.get("visible_floor_count", 0)) >= 1
        and int(env.get("visible_wall_count", 0)) >= 4
        and int(env.get("visible_block_count", 0)) >= 3
        and float(sim.get("forward_disp", 0.0)) >= 0.5
        and float(sim.get("backward_disp", 0.0)) >= 0.5
        and float(sim.get("left_disp", 0.0)) >= 0.5
        and float(sim.get("right_disp", 0.0)) >= 0.5
        and float(sim.get("forward_dot", 0.0)) >= 0.8
        and float(sim.get("backward_dot", 0.0)) <= -0.8
        and float(sim.get("left_lateral_dot", 0.0)) <= -0.8
        and float(sim.get("right_lateral_dot", 0.0)) >= 0.8
        and float(sim.get("yaw_delta_300px_deg", 0.0)) <= -15.0
        and float(sim.get("pitch_delta_200px_deg", 0.0)) <= -15.0
        and -85.5 <= float(sim.get("pitch_down_clamp_deg", 0.0)) <= -80.0
        and 80.0 <= float(sim.get("pitch_up_clamp_deg", 0.0)) <= 85.5
        and 0.0 <= opp_fb <= 0.02
        and 0.0 <= opp_lr <= 0.02
        and float(sim.get("strafe_yaw_signed_deg", 0.0)) <= -15.0
        and (float(sim.get("strafe_yaw_path_len", 0.0)) - float(sim.get("strafe_yaw_chord", 0.0))) >= 0.03
        and int(sim.get("strafe_yaw_collision_count", 1)) == 0
        and abs(float(sim.get("player_body_cam_yaw_diff_deg", 99.0))) <= 2.0
        and int(sim.get("mouse_mode_before", -1)) == 2
        and int(sim.get("mouse_mode_paused", -1)) == 0
        and int(sim.get("mouse_mode_resumed", -1)) == 2
        and 0.0 <= p_disp <= 0.001
        and 0.0 <= p_yaw <= 0.01
        and 0.0 <= p_pitch <= 0.01
        and "idle" in str(sim.get("paused_anim", "")).lower()
        and float(sim.get("post_pause_disp", 0.0)) >= 0.25
        and float(sim.get("post_pause_yaw_signed_deg", 0.0)) <= -5.0
        and float(sim.get("post_pause_pitch_deg", 0.0)) >= 5.0
        and bool(sim.get("block_hit"))
        and bool(sim.get("block_stopped_cleanly"))
        and float(sim.get("block_approach_disp", 0.0)) >= 0.2
        and 0.0 <= blk_pen <= 0.02
        and 0.0 <= blk_cpen <= 0.02
        and bool(sim.get("wall_hit"))
        and 0.0 <= wal_pen <= 0.04
        and 0.0 <= wal_set <= 0.02
        and bool(sim.get("room_corner_hit"))
        and 0.0 <= rc_pen <= 0.02
        and bool(sim.get("stayed_inside_room"))
        and float(sim.get("wall_slide_disp", 0.0)) >= 0.2
        and float(sim.get("wall_slide_tangent_disp", 0.0)) >= 0.2
        and int(sim.get("wall_slide_contact_ticks", 0)) >= 5
        and abs(float(sim.get("wall_slide_yaw_deg", 0.0))) >= 5.0
        and -70.0 <= float(sim.get("walk_look_down_pitch_deg", 0.0)) <= -50.0
        and float(sim.get("walk_look_down_horiz_disp", 0.0)) >= 1.5
        and float(sim.get("walk_look_down_forward_dot", 0.0)) >= 0.9
        and abs(float(sim.get("walk_look_down_dy", 99.0))) <= 0.05
        and "walk" in str(sim.get("walk_anim_during_move", "")).lower()
        and bool(sim.get("walk_anim_is_playing", False))
        and has_walk_pos
        and walk_pos_mid > 0.0
        and walk_pos_during > walk_pos_mid + 0.05
        and "idle" in str(sim.get("post_walk_idle_anim", "")).lower()
        and fb_ok
        and fw_ok
        and wld_ok
        and fb_lower_rms >= 5.0
        and fw_lower_rms >= 5.0
        and wld_lower_rms >= 5.0
        and wld_ld_rms >= 2.0
    )
    results.append(
        CheckResult(
            id="T4-03",
            tier=4,
            feature="F3,F4,F5",
            description="Continuous Room Navigation & Interior Block Obstacle Course",
            status="PASS" if ok_4_03 else "FAIL",
            details=(
                f"fwd/bwd/l/r=({sim.get('forward_disp', 0.0):.2f},{sim.get('backward_disp', 0.0):.2f},"
                f"{sim.get('left_disp', 0.0):.2f},{sim.get('right_disp', 0.0):.2f})m, "
                f"blk_pen=({blk_pen:.4f},{blk_cpen:.4f}), wal_pen=({wal_pen:.4f},{wal_set:.4f}), "
                f"rc_pen={rc_pen:.4f}, slide_tan={sim.get('wall_slide_tangent_disp', 0.0):.2f}m, "
                f"walk_pos=({walk_pos_mid:.3f}->{walk_pos_during:.3f}), "
                f"rms(fb/fw/wld_l)=({fb_lower_rms:.1f},{fw_lower_rms:.1f},{wld_lower_rms:.1f}), wld_ld_rms={wld_ld_rms:.1f}"
            ),
            artifacts=[str(p) for p in (fb_path, fw_path, wld_path) if p.is_file()],
        )
    )

    # T4-04: Multi-Angle Blender Inspection + Godot GLB Import & Render Parity
    b_deform_names = list(bi.get("deform_bone_names", []))
    b_deform_cnt = int(bi.get("deform_bone_count", 0))
    glb_joints = int(glb.get("joint_count", -1))
    glb_joint_names = list(glb.get("joint_names", []))
    g_skel_cnt = int(nodes.get("skeleton_bone_count", 0))
    g_bone_names = list(nodes.get("bone_names", []))
    b_parents = bi.get("bone_parents", {})
    glb_parents = glb.get("joint_parents", {})
    g_parents = nodes.get("bone_parents", {})
    bone_names_match = (
        bool(b_deform_names)
        and set(b_deform_names) == set(glb_joint_names)
        and set(b_deform_names) == set(g_bone_names)
    )
    bone_parents_match = bone_names_match and all(
        b_parents.get(bn) == glb_parents.get(bn) == g_parents.get(bn)
        for bn in b_deform_names
    )
    glb_anims = glb.get("non_empty_animations", [])
    g_anims = nodes.get("animations", [])
    g_tracks = nodes.get("animation_track_counts", {})
    g_lengths = nodes.get("animation_lengths", {})
    anims_parity = (
        all(req_clip in b_actions for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        and all(req_clip in glb_anims for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        and all(req_clip in g_anims for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        and all(int(g_tracks.get(req_clip, 0)) > 0 for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        and all(float(g_lengths.get(req_clip, 0.0)) > 0.0 for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
    )
    m_scale = nodes.get("model_scale", [0.0, 0.0, 0.0])
    scale_ok = len(m_scale) == 3 and all(0.95 <= float(s) <= 1.05 for s in m_scale)
    g_aabb_h = float(nodes.get("body_aabb_height", -1.0))
    g_aabb_min_y = float(nodes.get("body_aabb_min_y", 99.0))
    height_parity = (
        g_aabb_h > 0.0
        and abs(g_aabb_h - b_height) <= 0.15
        and abs(g_aabb_min_y) <= config.SOLE_Z_TOLERANCE_M
    )
    zero_tex_parity = (
        len(bi.get("external_images", [1])) == 0
        and len(bi.get("tex_any_nodes", [1])) == 0
        and int(glb.get("image_count", 1)) == 0
        and int(glb.get("texture_count", 1)) == 0
        and len(ra.get("texture_violations", [1])) == 0
        and len(audit.get("texture_files", ["x"])) == 0
        and len(audit.get("texture_refs", ["x"])) == 0
    )
    g_png_checks = [_png_ok(p, config.MIN_GODOT_PNG_WIDTH, config.MIN_GODOT_PNG_HEIGHT) for p in g_paths]
    g_pngs_ok = all(ok for _, ok in g_png_checks)

    ok_4_04 = (
        bool(bi.get("ok"))
        and bool(m_bi.get("ok"))
        and bool(glb.get("valid_glb"))
        and bool(m_glb.get("valid_glb"))
        and int(m_glb.get("joint_count", -1)) == glb_joints
        and int(m_glb.get("texture_count", 1)) == 0
        and bool(gi.get("ok"))
        and bool(gp.get("ok"))
        and bool(glb_imp.get("loaded"))
        and int(glb.get("mesh_count", 0)) >= 2
        and int(glb_imp.get("mesh_count", 0)) >= 2
        and int(glb.get("skin_count", 0)) >= 1
        and b_deform_cnt >= 15
        and glb_joints == b_deform_cnt
        and g_skel_cnt == b_deform_cnt
        and bone_names_match
        and bone_parents_match
        and anims_parity
        and scale_ok
        and height_parity
        and zero_tex_parity
        and int(bi.get("material_count", 0)) >= 1
        and int(glb.get("material_count", 0)) >= 1
        and bool(br.get("ok"))
        and len(br.get("posed_bones", [])) >= 10
        and bool(ra.get("head_hidden_ok"))
        and bool(ra.get("body_visible_ok"))
        and b_pngs_ok
        and g_pngs_ok
    )
    t4_04_artifacts: list[str] = []
    if blend_path and blend_path.is_file():
        t4_04_artifacts.append(str(blend_path))
    if config.GLB_PATH.is_file():
        t4_04_artifacts.append(str(config.GLB_PATH))
    t4_04_artifacts.extend(str(p) for p in (b_paths + g_paths) if p.is_file())
    results.append(
        CheckResult(
            id="T4-04",
            tier=4,
            feature="F2,F3,F5",
            description="Multi-Angle Blender Inspection + Godot GLB Import & Render Parity",
            status="PASS" if ok_4_04 else "FAIL",
            details=(
                f"bones(B/G/L)={b_deform_cnt}/{glb_joints}/{g_skel_cnt}, names={bone_names_match}, "
                f"parents={bone_parents_match}, anims={anims_parity}, scale={scale_ok}, "
                f"height_parity={height_parity}({g_aabb_h:.3f}m,min_y={g_aabb_min_y:.4f}), "
                f"zero_tex={zero_tex_parity}, head_hidden={ra.get('head_hidden_ok')}, "
                f"body_vis={ra.get('body_visible_ok')}, b_pngs={b_pngs_ok}, g_pngs={g_pngs_ok}"
            ),
            artifacts=t4_04_artifacts,
        )
    )

    # T4-05: Full Clean-State Showcase Walkthrough
    ok_4_05 = (
        ok_4_01
        and ok_4_02
        and ok_4_03
        and ok_4_04
        and img_post_ok
        and bool(db.get("ok"))
        and int(db.get("warning_count", -1)) == 0
        and bool(rel_db.get("ok"))
        and int(rel_db.get("warning_count", -1)) == 0
        and bool(dt.get("ok"))
        and audit["fgvm_val"] == config.EXPECTED_GODOT_VERSION
        and bool(audit["has_godot_sdk"])
        and bool(audit["has_net10"])
        and bool(audit["has_export_release_cfg"])
        and len(audit["missing_godot_inputs"]) == 0
        and len(audit["texture_files"]) == 0
        and len(audit["texture_refs"]) == 0
        and audit["level_dirs"] == ["Lvl01Showcase"]
        and len(audit["level_scenes"]) == 1
        and len(audit["runtime_cs_leaks"]) == 0
        and not bool(r1["teamwork_in_repo"])
        and len(r1["layout_violations"]) == 0
        and len(r1["unsupported_claims"]) == 0
        and g_pngs_ok
    )
    t4_05_artifacts: list[str] = []
    if r1["concept_exists"]:
        t4_05_artifacts.append(r1["concept_path"])
    if blend_path and blend_path.is_file():
        t4_05_artifacts.append(str(blend_path))
    if config.GLB_PATH.is_file():
        t4_05_artifacts.append(str(config.GLB_PATH))
    t4_05_artifacts.extend(str(p) for p in (b_paths + g_paths) if p.is_file())
    results.append(
        CheckResult(
            id="T4-05",
            tier=4,
            feature="F1,F2,F3,F4,F5",
            description="Full Clean-State Showcase Walkthrough (Build, Test, Simulate, Render, Immutability)",
            status="PASS" if ok_4_05 else "FAIL",
            details=(
                f"debug_ok={db.get('ok')}(w={db.get('warning_count')}), "
                f"release_ok={rel_db.get('ok')}(w={rel_db.get('warning_count')}), "
                f"dotnet_test={dt.get('ok')}, blender_7={b_pngs_ok}, godot_5={g_pngs_ok}, "
                f"immutability=({img_ok}->{img_post_ok}), fgvm={audit['fgvm_val']}"
            ),
            artifacts=t4_05_artifacts,
        )
    )

    return results
