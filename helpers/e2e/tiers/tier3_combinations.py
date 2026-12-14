"""Tier 3: Pairwise Cross-Feature Combination Checks (8 checks)."""

from __future__ import annotations

from .. import config
from ..checks.check_r1_concept import inspect_concept_docs
from ..checks.check_r2_blender import get_blender_inspect, get_blender_renders, inspect_glb_binary
from ..checks.check_r3_godot import audit_runtime_structure, run_godot_probe
from ..models import CheckResult, ProbeContext, compute_png_rms_diff, inspect_png


def _dry_status(ctx: ProbeContext, check_id: str, feature: str, desc: str, missing_msg: str | None) -> CheckResult:
    if missing_msg:
        return CheckResult(
            id=check_id,
            tier=3,
            feature=feature,
            description=desc,
            status="SKIP_PRE_ARTIFACT" if ctx.dry_run else "FAIL",
            details=f"Missing target artifact(s): {missing_msg}",
        )
    return CheckResult(
        id=check_id,
        tier=3,
        feature=feature,
        description=desc,
        status="SKIP_PRE_ARTIFACT",
        details="Dry-run mode: pairwise execution skipped.",
    )


def run_tier3(ctx: ProbeContext) -> list[CheckResult]:
    """Execute all 8 Tier-3 pairwise cross-feature checks."""
    results: list[CheckResult] = []
    r1 = inspect_concept_docs(ctx)
    blend_path = ctx.resolve_blend_path()
    audit = audit_runtime_structure(ctx)

    if ctx.dry_run:
        miss_r1_r2 = None if (r1["concept_exists"] and blend_path) else f"{r1['concept_path']} / {config.DEFAULT_BLEND_PATH}"
        miss_r2_r3 = None if (blend_path and config.GLB_PATH.is_file() and audit["proj_godot_exists"]) else f"{config.GLB_PATH} / {config.PROJECT_GODOT_PATH}"
        miss_r3 = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        results.append(_dry_status(ctx, "T3-01", "F1xF2", "Concept doc mesh/rig/camera specs match FemaleBaseMesh.blend height, bones, and Head separation", miss_r1_r2))
        results.append(_dry_status(ctx, "T3-02", "F2xF3", "FemaleBaseMesh.blend -> MdlFemaleBase.glb -> Godot Skeleton3D preserves bone count & zero textures", miss_r2_r3))
        results.append(_dry_status(ctx, "T3-03", "F4xF5", "Simultaneous forward walk + downward pitch (-60 deg) plays Walk & captures walking_look_down.png", miss_r3))
        results.append(_dry_status(ctx, "T3-04", "F4xF4", "Simultaneous strafe + mouse yaw produces curved trajectory (path_len > chord)", miss_r3))
        results.append(_dry_status(ctx, "T3-05", "F4xF5", "Walk + slight downward pitch into interior block stops cleanly at block (facing_block.png)", miss_r3))
        results.append(_dry_status(ctx, "T3-06", "F4xF5", "Walk + yaw into perimeter wall slides along wall plane without escaping room (facing_wall.png)", miss_r3))
        results.append(_dry_status(ctx, "T3-07", "F3xF4", "Pause/unpause via ui_pause_menu_toggle resumes WASD locomotion and mouse yaw cleanly", miss_r3))
        results.append(_dry_status(ctx, "T3-08", "F2xF5", "Blender posed_deformation.png and Godot look_down_body.png both show untextured flat-shaded silhouette", miss_r2_r3))
        return results

    bi = get_blender_inspect(ctx)
    br = get_blender_renders(ctx)
    glb = inspect_glb_binary(ctx)
    gp = run_godot_probe(ctx)
    probe = gp.get("probe", {})
    nodes = probe.get("nodes", {})
    env = probe.get("environment", {})
    sim = probe.get("simulation", {})
    ra = probe.get("rendering_audit", {})
    glb_imp = probe.get("glb_import", {})

    # T3-01: F1 x F2 (+ concept-to-runtime numeric parity)
    bounds = bi.get("bounds", {})
    eye_h = float(nodes.get("camera_eye_height", -1.0))
    cam_near = float(nodes.get("camera_near", -1.0))
    b_actions = bi.get("action_names", [])
    ok_3_01 = (
        r1["concept_exists"]
        and r1["has_camera_body"]
        and r1["has_room_mechanics"]
        and r1["has_mesh_rig"]
        and len(r1.get("contradictions", ["x"])) == 0
        and len(r1.get("broken_refs", ["x"])) == 0
        and bool(bi.get("ok"))
        and config.HEIGHT_MIN_M <= float(bounds.get("height", 0.0)) <= config.HEIGHT_MAX_M
        and abs(float(bounds.get("min_z", 99.0))) <= config.SOLE_Z_TOLERANCE_M
        and bool(bi.get("rest_facing_plus_y"))
        and len(bi.get("missing_required_bones", ["x"])) == 0
        and len(bi.get("hierarchy_mismatches", ["x"])) == 0
        and bool(bi.get("has_separate_head_mesh"))
        and len(bi.get("body_mesh_names", [])) > 0
        and int(bi.get("unweighted_verts", -1)) == 0
        and int(bi.get("non_normalized_verts", -1)) == 0
        and len(bi.get("unrigged_meshes", ["x"])) == 0
        and int(bi.get("head_small_islands", -1)) == 0
        and len(bi.get("external_images", ["x"])) == 0
        and len(bi.get("tex_any_nodes", ["x"])) == 0
        and all(req_clip in b_actions for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        and bool(gp.get("ok"))
        and 1.45 <= eye_h <= 1.75
        and eye_h < float(bounds.get("height", 0.0))
        and 0.01 <= cam_near <= 0.06
        and bool(env.get("perimeter_4_sides_ok"))
    )
    results.append(
        CheckResult(
            id="T3-01",
            tier=3,
            feature="F1xF2",
            description="Concept doc mesh/rig/camera specs match FemaleBaseMesh.blend height, bones, and Head separation",
            status="PASS" if ok_3_01 else "FAIL",
            details=(
                f"height={bounds.get('height')}, min_z={bounds.get('min_z')}, "
                f"head_meshes={bi.get('head_mesh_names')}, body_meshes={bi.get('body_mesh_names')}, "
                f"missing_bones={bi.get('missing_required_bones')}, eye_h={eye_h:.2f}, near={cam_near:.3f}"
            ),
        )
    )

    # T3-02: F2 x F3 (exact bone/hierarchy, animation, mesh/Head, scale & zero-texture parity)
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
    height_parity = g_aabb_h > 0.0 and abs(g_aabb_h - float(bounds.get("height", 0.0))) <= 0.15
    ok_3_02 = (
        bool(bi.get("ok"))
        and bool(glb.get("valid_glb"))
        and bool(gp.get("ok"))
        and bool(glb_imp.get("loaded"))
        and int(glb_imp.get("mesh_count", 0)) >= 2
        and int(glb.get("mesh_count", 0)) >= 2
        and b_deform_cnt > 0
        and glb_joints == b_deform_cnt
        and g_skel_cnt == b_deform_cnt
        and bone_names_match
        and bone_parents_match
        and anims_parity
        and bool(ra.get("head_hidden_ok"))
        and bool(ra.get("body_visible_ok"))
        and int(glb.get("image_count", 1)) == 0
        and int(glb.get("texture_count", 1)) == 0
        and len(bi.get("external_images", [1])) == 0
        and len(bi.get("tex_any_nodes", [1])) == 0
        and len(ra.get("texture_violations", [1])) == 0
        and len(audit.get("texture_files", ["x"])) == 0
        and len(audit.get("texture_refs", ["x"])) == 0
        and int(bi.get("material_count", 0)) >= 1
        and int(glb.get("material_count", 0)) >= 1
        and scale_ok
        and height_parity
    )
    results.append(
        CheckResult(
            id="T3-02",
            tier=3,
            feature="F2xF3",
            description="FemaleBaseMesh.blend -> MdlFemaleBase.glb -> Godot Skeleton3D preserves bone hierarchy, anims, scale & zero textures",
            status="PASS" if ok_3_02 else "FAIL",
            details=(
                f"bones(B/G/L)={b_deform_cnt}/{glb_joints}/{g_skel_cnt}, names_match={bone_names_match}, "
                f"parents_match={bone_parents_match}, anims_ok={anims_parity}, scale_ok={scale_ok}, "
                f"height_godot={g_aabb_h:.3f}m, glb_tex={glb.get('texture_count')}, mats={glb.get('material_count')}"
            ),
        )
    )

    # T3-03: F4 x F5 (walk + look down)
    es_png = inspect_png(ctx.godot_render_dir / "eye_level_straight.png")
    ld_png = inspect_png(ctx.godot_render_dir / "look_down_body.png")
    wld_png = inspect_png(ctx.godot_render_dir / "walking_look_down.png")
    walk_anim = str(sim.get("walk_anim_during_move", ""))
    post_idle_anim = str(sim.get("post_walk_idle_anim", ""))
    walk_disp = float(sim.get("walk_look_down_disp", 0.0))
    walk_horiz = float(sim.get("walk_look_down_horiz_disp", 0.0))
    walk_fwd_dot = float(sim.get("walk_look_down_forward_dot", 0.0))
    walk_dy = float(sim.get("walk_look_down_dy", 99.0))
    wld_pitch = float(sim.get("walk_look_down_pitch_deg", 0.0))
    has_walk_pos = "walk_anim_pos_mid" in sim and "walk_anim_pos_during" in sim
    walk_pos_mid = float(sim.get("walk_anim_pos_mid", 0.0))
    walk_pos_during = float(sim.get("walk_anim_pos_during", 0.0))
    wld_lower_rms = compute_png_rms_diff(wld_png, es_png, lower_half_only=True) or 0.0
    wld_ld_rms = compute_png_rms_diff(wld_png, ld_png) or 0.0
    ok_3_03 = (
        bool(gp.get("ok"))
        and -70.0 <= wld_pitch <= -50.0
        and walk_disp >= 1.5
        and walk_horiz >= 1.5
        and walk_fwd_dot >= 0.9
        and abs(walk_dy) <= 0.05
        and "walk" in walk_anim.lower()
        and bool(sim.get("walk_anim_is_playing", False))
        and has_walk_pos
        and walk_pos_mid > 0.0
        and walk_pos_during > walk_pos_mid + 0.05
        and "idle" in post_idle_anim.lower()
        and bool(ra.get("head_hidden_ok"))
        and bool(ra.get("body_visible_ok"))
        and wld_png.valid
        and wld_png.width >= config.MIN_GODOT_PNG_WIDTH
        and wld_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and wld_png.stddev_luma >= config.MIN_PNG_STDDEV
        and wld_lower_rms >= 5.0
        and wld_ld_rms >= 2.0
    )
    results.append(
        CheckResult(
            id="T3-03",
            tier=3,
            feature="F4xF5",
            description="Simultaneous forward walk + downward pitch (-60 deg) plays Walk & captures walking_look_down.png",
            status="PASS" if ok_3_03 else "FAIL",
            details=(
                f"pitch={wld_pitch:.2f}deg, walk_anim='{walk_anim}'({walk_pos_mid:.3f}->{walk_pos_during:.3f}), "
                f"post_idle='{post_idle_anim}', horiz={walk_horiz:.3f}m, dot={walk_fwd_dot:.3f}, dy={walk_dy:.4f}, "
                f"lower_rms={wld_lower_rms:.2f}, ld_rms={wld_ld_rms:.2f}, png={wld_png.width}x{wld_png.height}(valid={wld_png.valid})"
            ),
            artifacts=[str(ctx.godot_render_dir / "walking_look_down.png")],
        )
    )

    # T3-04: F4 x F4 (strafe + yaw)
    sy_yaw = float(sim.get("strafe_yaw_total_yaw_deg", 0.0))
    sy_signed_yaw = float(sim.get("strafe_yaw_signed_deg", 0.0))
    sy_path = float(sim.get("strafe_yaw_path_len", 0.0))
    sy_chord = float(sim.get("strafe_yaw_chord", 0.0))
    sy_cols = int(sim.get("strafe_yaw_collision_count", 1))
    body_cam_diff = float(sim.get("player_body_cam_yaw_diff_deg", 99.0))
    end_vel_dot_r = float(sim.get("end_vel_dot_end_right", 0.0))
    vel_turn_deg = float(sim.get("strafe_yaw_vel_turn_deg", 0.0))
    ok_3_04 = (
        bool(gp.get("ok"))
        and sy_yaw >= 15.0
        and sy_signed_yaw <= -15.0
        and sy_path >= 0.5
        and (sy_path - sy_chord) >= 0.03
        and sy_cols == 0
        and abs(body_cam_diff) <= 2.0
        and end_vel_dot_r <= -0.80
        and vel_turn_deg <= -15.0
    )
    results.append(
        CheckResult(
            id="T3-04",
            tier=3,
            feature="F4xF4",
            description="Simultaneous strafe + mouse yaw produces collision-free curved trajectory aligned to rotated basis",
            status="PASS" if ok_3_04 else "FAIL",
            details=(
                f"signed_yaw={sy_signed_yaw:.2f}deg, path={sy_path:.4f}m, chord={sy_chord:.4f}m, "
                f"cols={sy_cols}, body_cam_diff={body_cam_diff:.2f}deg, end_dot_r={end_vel_dot_r:.3f}, vel_turn={vel_turn_deg:.2f}deg"
            ),
        )
    )

    # T3-05: F4 x F5 (walk into interior block -> facing_block.png)
    fb_png = inspect_png(ctx.godot_render_dir / "facing_block.png")
    blk_pitch = float(sim.get("block_approach_pitch_deg", 0.0))
    blk_app_disp = float(sim.get("block_approach_disp", 0.0))
    ok_3_05 = (
        bool(gp.get("ok"))
        and bool(sim.get("block_hit"))
        and bool(sim.get("block_stopped_cleanly"))
        and blk_app_disp >= 0.2
        and -30.0 <= blk_pitch <= -10.0
        and 0.0 <= float(sim.get("block_penetration", 99.0)) <= 0.02
        and 0.0 <= float(sim.get("block_corner_penetration", 99.0)) <= 0.02
        and bool(sim.get("stayed_inside_room"))
        and len(ra.get("texture_violations", ["x"])) == 0
        and fb_png.valid
        and fb_png.width >= config.MIN_GODOT_PNG_WIDTH
        and fb_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and fb_png.stddev_luma >= config.MIN_PNG_STDDEV
    )
    results.append(
        CheckResult(
            id="T3-05",
            tier=3,
            feature="F4xF5",
            description="Walk + slight downward pitch into interior block stops cleanly at block (facing_block.png)",
            status="PASS" if ok_3_05 else "FAIL",
            details=(
                f"block_hit={sim.get('block_hit')}, clean_stop={sim.get('block_stopped_cleanly')}, "
                f"disp={blk_app_disp:.3f}m, pitch={blk_pitch:.2f}deg, pen={sim.get('block_penetration')}, "
                f"corner_pen={sim.get('block_corner_penetration')}, png={fb_png.width}x{fb_png.height}(valid={fb_png.valid})"
            ),
            artifacts=[str(ctx.godot_render_dir / "facing_block.png")],
        )
    )

    # T3-06: F4 x F5 (walk + yaw along perimeter wall -> facing_wall.png)
    fw_png = inspect_png(ctx.godot_render_dir / "facing_wall.png")
    fw_pitch = float(sim.get("facing_wall_pitch_deg", 0.0))
    w_pen = float(sim.get("wall_penetration", 99.0))
    w_set = float(sim.get("wall_settled_penetration", 99.0))
    w_tan = float(sim.get("wall_slide_tangent_disp", 0.0))
    w_cticks = int(sim.get("wall_slide_contact_ticks", 0))
    w_syaw = float(sim.get("wall_slide_yaw_deg", 0.0))
    ok_3_06 = (
        bool(gp.get("ok"))
        and bool(sim.get("wall_hit"))
        and bool(sim.get("stayed_inside_room"))
        and 0.0 <= w_pen <= 0.04
        and 0.0 <= w_set <= 0.02
        and 0.0 <= float(sim.get("block_penetration", 99.0)) <= 0.02
        and float(sim.get("wall_slide_disp", 0.0)) >= 0.2
        and w_tan >= 0.2
        and w_cticks >= 5
        and abs(w_syaw) >= 5.0
        and -58.0 <= fw_pitch <= -38.0
        and fw_png.valid
        and fw_png.width >= config.MIN_GODOT_PNG_WIDTH
        and fw_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and fw_png.stddev_luma >= config.MIN_PNG_STDDEV
    )
    results.append(
        CheckResult(
            id="T3-06",
            tier=3,
            feature="F4xF5",
            description="Walk + yaw into perimeter wall slides along wall plane without escaping room (facing_wall.png)",
            status="PASS" if ok_3_06 else "FAIL",
            details=(
                f"wall_hit={sim.get('wall_hit')}, pen={w_pen:.4f}m(settled={w_set:.4f}m), "
                f"tangent_disp={w_tan:.3f}m, contact_ticks={w_cticks}, slide_yaw={w_syaw:.2f}deg, "
                f"pitch={fw_pitch:.2f}deg, inside={sim.get('stayed_inside_room')}, png={fw_png.width}x{fw_png.height}"
            ),
            artifacts=[str(ctx.godot_render_dir / "facing_wall.png")],
        )
    )

    # T3-07: F3 x F4 (pause toggle recovery)
    mm_before = int(sim.get("mouse_mode_before", -1))
    mm_paused = int(sim.get("mouse_mode_paused", -1))
    mm_resumed = int(sim.get("mouse_mode_resumed", -1))
    p_disp = float(sim.get("paused_disp", 99.0))
    p_yaw = float(sim.get("paused_yaw_deg", 99.0))
    p_pitch = float(sim.get("paused_pitch_deg", 99.0))
    p_anim = str(sim.get("paused_anim", ""))
    pp_disp = float(sim.get("post_pause_disp", 0.0))
    pp_yaw_signed = float(sim.get("post_pause_yaw_signed_deg", 0.0))
    pp_pitch = float(sim.get("post_pause_pitch_deg", 0.0))
    pp_anim = str(sim.get("post_pause_anim", ""))
    ok_3_07 = (
        bool(gp.get("ok"))
        and mm_before == 2
        and mm_paused == 0
        and mm_resumed == 2
        and 0.0 <= p_disp <= 0.001
        and 0.0 <= p_yaw <= 0.01
        and 0.0 <= p_pitch <= 0.01
        and "idle" in p_anim.lower()
        and pp_disp >= 0.25
        and pp_yaw_signed <= -5.0
        and pp_pitch >= 5.0
        and "walk" in pp_anim.lower()
    )
    results.append(
        CheckResult(
            id="T3-07",
            tier=3,
            feature="F3xF4",
            description="Pause/unpause via ui_pause_menu_toggle suppresses paused input (2->0->2) and resumes WASD, yaw, pitch & Walk",
            status="PASS" if ok_3_07 else "FAIL",
            details=(
                f"modes={mm_before}->{mm_paused}->{mm_resumed}, paused=(disp={p_disp:.4f}m,yaw={p_yaw:.3f},pitch={p_pitch:.3f},anim='{p_anim}'), "
                f"resumed=(disp={pp_disp:.3f}m,yaw={pp_yaw_signed:.2f},pitch={pp_pitch:.2f},anim='{pp_anim}')"
            ),
        )
    )

    # T3-08: F2 x F5 (Blender posed render + Godot look_down render parity & zero textures)
    bp_png = inspect_png(ctx.blender_render_dir / "posed_deformation.png")
    gl_png = inspect_png(ctx.godot_render_dir / "look_down_body.png")
    ld_pitch = float(sim.get("look_down_pitch_deg", 0.0))
    ld_lower_rms = compute_png_rms_diff(gl_png, es_png, lower_half_only=True) or 0.0
    zero_tex_all = (
        len(bi.get("external_images", [1])) == 0
        and len(bi.get("tex_any_nodes", [1])) == 0
        and int(glb.get("image_count", 1)) == 0
        and int(glb.get("texture_count", 1)) == 0
        and len(ra.get("texture_violations", [1])) == 0
        and len(audit.get("texture_files", ["x"])) == 0
        and len(audit.get("texture_refs", ["x"])) == 0
    )
    ok_3_08 = (
        bool(br.get("ok"))
        and bool(gp.get("ok"))
        and len(br.get("posed_bones", [])) >= 10
        and bp_png.valid
        and bp_png.width >= config.MIN_BLENDER_PNG_SIZE
        and bp_png.height >= config.MIN_BLENDER_PNG_SIZE
        and bp_png.stddev_luma >= config.MIN_PNG_STDDEV
        and gl_png.valid
        and gl_png.width >= config.MIN_GODOT_PNG_WIDTH
        and gl_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and gl_png.stddev_luma >= config.MIN_PNG_STDDEV
        and bool(ra.get("head_hidden_ok"))
        and bool(ra.get("body_visible_ok"))
        and -75.0 <= ld_pitch <= -55.0
        and ld_lower_rms >= 5.0
        and zero_tex_all
        and int(bi.get("material_count", 0)) >= 1
    )
    results.append(
        CheckResult(
            id="T3-08",
            tier=3,
            feature="F2xF5",
            description="Blender posed_deformation.png and Godot look_down_body.png both show untextured flat-shaded silhouette",
            status="PASS" if ok_3_08 else "FAIL",
            details=(
                f"br_ok={br.get('ok')}, posed_bones={len(br.get('posed_bones', []))}, "
                f"bp={bp_png.width}x{bp_png.height}(valid={bp_png.valid}), "
                f"gl={gl_png.width}x{gl_png.height}(valid={gl_png.valid}), "
                f"ld_pitch={ld_pitch:.1f}deg, ld_lower_rms={ld_lower_rms:.2f}, zero_textures={zero_tex_all}"
            ),
            artifacts=[
                str(ctx.blender_render_dir / "posed_deformation.png"),
                str(ctx.godot_render_dir / "look_down_body.png"),
            ],
        )
    )

    # T3-09: F4 x F5 (downward -75 deg crouched and mid-jump screenshots)
    jc = probe.get("jumping_and_crouching", {})
    cld_png = inspect_png(ctx.godot_render_dir / "crouch_look_down.png")
    jld_png = inspect_png(ctx.godot_render_dir / "jump_look_down.png")
    cld_pitch = float(jc.get("crouch_look_down_pitch_deg", 0.0))
    jld_pitch = float(jc.get("jump_look_down_pitch_deg", 0.0))
    cld_lower_rms = compute_png_rms_diff(cld_png, es_png, lower_half_only=True) or 0.0
    jld_lower_rms = compute_png_rms_diff(jld_png, es_png, lower_half_only=True) or 0.0
    ok_3_09 = (
        bool(gp.get("ok"))
        and bool(ra.get("head_hidden_ok"))
        and bool(ra.get("body_visible_ok"))
        and -82.0 <= cld_pitch <= -68.0
        and -82.0 <= jld_pitch <= -68.0
        and cld_png.valid
        and cld_png.width >= config.MIN_GODOT_PNG_WIDTH
        and cld_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and cld_png.stddev_luma >= config.MIN_PNG_STDDEV
        and jld_png.valid
        and jld_png.width >= config.MIN_GODOT_PNG_WIDTH
        and jld_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and jld_png.stddev_luma >= config.MIN_PNG_STDDEV
        and cld_lower_rms >= 5.0
        and jld_lower_rms >= 4.0
    )
    results.append(
        CheckResult(
            id="T3-09",
            tier=3,
            feature="F4xF5",
            description="Downward -75 deg crouched and mid-jump views render visible flexed limbs/feet without head/chest clipping",
            status="PASS" if ok_3_09 else "FAIL",
            details=(
                f"crouch_pitch={cld_pitch:.1f}deg(rms={cld_lower_rms:.2f},std={cld_png.stddev_luma:.2f}), "
                f"jump_pitch={jld_pitch:.1f}deg(rms={jld_lower_rms:.2f},std={jld_png.stddev_luma:.2f}), "
                f"head_hidden={ra.get('head_hidden_ok')}, body_visible={ra.get('body_visible_ok')}"
            ),
            artifacts=[
                str(ctx.godot_render_dir / "crouch_look_down.png"),
                str(ctx.godot_render_dir / "jump_look_down.png"),
            ],
        )
    )

    # T3-10: F4 x F5 (sprint-jump momentum conservation + mid-sprint Female/Male swap + dual-rig -75 deg sprint renders)
    spr = probe.get("sprinting", {})
    sf_png = inspect_png(ctx.godot_render_dir / "sprint_look_down_female.png")
    sm_png = inspect_png(ctx.godot_render_dir / "sprint_look_down_male.png")
    sf_pitch = float(spr.get("sprint_female_pitch_deg", 0.0))
    sm_pitch = float(spr.get("male_sprint_pitch_deg", 0.0))
    sf_lower_rms = compute_png_rms_diff(sf_png, es_png, lower_half_only=True) or 0.0
    sm_lower_rms = compute_png_rms_diff(sm_png, es_png, lower_half_only=True) or 0.0
    wj_dist = float(spr.get("walk_jump_horiz_dist", 0.0))
    sj_dist = float(spr.get("sprint_jump_horiz_dist", 0.0))
    sj_air_anim = str(spr.get("sprint_jump_airborne_anim", ""))
    sj_land_anim = str(spr.get("sprint_jump_post_land_anim", ""))
    m_paused_anim = str(spr.get("male_paused_sprint_anim", ""))
    m_spr_anim = str(spr.get("male_sprint_anim", ""))
    m_phase_diff = float(spr.get("male_sprint_phase_diff", 99.0))
    m_spr_eye = float(spr.get("male_sprint_eye_height", 0.0))
    f_spr_eye = float(spr.get("sprint_eye_height_female", 0.0))
    f_spr_audit = spr.get("sprint_female_rig_audit", {})
    m_spr_audit = spr.get("male_sprint_rig_audit", {})
    ok_3_10 = (
        bool(gp.get("ok"))
        and wj_dist >= 2.5
        and sj_dist >= (wj_dist + 1.1)
        and sj_air_anim == "Jump"
        and sj_land_anim == "Run"
        and m_paused_anim == "Run"
        and m_spr_anim == "Run"
        and m_phase_diff <= 0.10
        and 1.50 <= f_spr_eye <= 1.60
        and 1.65 <= m_spr_eye <= 1.75
        and bool(f_spr_audit.get("head_shadows_only_ok", False))
        and bool(f_spr_audit.get("body_visible_ok", False))
        and bool(m_spr_audit.get("head_shadows_only_ok", False))
        and bool(m_spr_audit.get("body_visible_ok", False))
        and -82.0 <= sf_pitch <= -68.0
        and -82.0 <= sm_pitch <= -68.0
        and sf_png.valid
        and sf_png.width >= config.MIN_GODOT_PNG_WIDTH
        and sf_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and sf_png.stddev_luma >= config.MIN_PNG_STDDEV
        and sm_png.valid
        and sm_png.width >= config.MIN_GODOT_PNG_WIDTH
        and sm_png.height >= config.MIN_GODOT_PNG_HEIGHT
        and sm_png.stddev_luma >= config.MIN_PNG_STDDEV
        and sf_lower_rms >= 5.0
        and sm_lower_rms >= 5.0
    )
    results.append(
        CheckResult(
            id="T3-10",
            tier=3,
            feature="F4xF5",
            description="Sprint-jump momentum (> walk-jump + 1.1m), mid-sprint Female->Male Run phase transfer, and dual-rig -75 deg sprint renders",
            status="PASS" if ok_3_10 else "FAIL",
            details=(
                f"jump_dist(walk={wj_dist:.2f}m,sprint={sj_dist:.2f}m,air='{sj_air_anim}',land='{sj_land_anim}'), "
                f"male_swap=('{m_paused_anim}'->'{m_spr_anim}',phase_diff={m_phase_diff:.3f},eye={m_spr_eye:.3f}m), "
                f"fem_png=(pitch={sf_pitch:.1f}deg,rms={sf_lower_rms:.2f}), male_png=(pitch={sm_pitch:.1f}deg,rms={sm_lower_rms:.2f})"
            ),
            artifacts=[
                str(ctx.godot_render_dir / "sprint_look_down_female.png"),
                str(ctx.godot_render_dir / "sprint_look_down_male.png"),
            ],
        )
    )

    return results
