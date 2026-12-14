"""Tier 1: Isolated Feature Checks (27 checks across F1-F5)."""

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
from ..models import CheckResult, ProbeContext, compute_png_rms_diff, inspect_png


def _dry_status(ctx: ProbeContext, check_id: str, feature: str, desc: str, artifact_missing: str | None) -> CheckResult:
    if artifact_missing:
        return CheckResult(
            id=check_id,
            tier=1,
            feature=feature,
            description=desc,
            status="SKIP_PRE_ARTIFACT" if ctx.dry_run else "FAIL",
            details=f"Missing target artifact: {artifact_missing}",
        )
    return CheckResult(
        id=check_id,
        tier=1,
        feature=feature,
        description=desc,
        status="SKIP_PRE_ARTIFACT",
        details="Dry-run mode: target artifact exists; heavy probe skipped.",
    )


def run_tier1(ctx: ProbeContext) -> list[CheckResult]:
    """Execute all 27 Tier-1 isolated feature checks."""
    results: list[CheckResult] = []

    # ---- F1: Concept Document (R1) [5 checks] ----
    r1 = inspect_concept_docs(ctx)
    c_path = r1["concept_path"]

    if ctx.dry_run and not r1["concept_exists"]:
        for cid, desc in [
            ("T1-F1-01", "doc/10 Concept.md exists, >= 1500 bytes, valid Markdown headings"),
            ("T1-F1-02", "Concept doc specifies camera-to-body relationship & head clipping mitigation"),
            ("T1-F1-03", "Concept doc specifies flat untextured room, blocks, WASD, mouse-look & collision"),
            ("T1-F1-04", "Concept doc specifies rigged low-poly female base mesh & flat featureless face"),
        ]:
            results.append(_dry_status(ctx, cid, "F1", desc, c_path))
    else:
        ok1 = r1["concept_exists"] and r1["concept_bytes"] >= 1500 and r1["heading_count"] >= 3
        results.append(
            CheckResult(
                id="T1-F1-01",
                tier=1,
                feature="F1",
                description="doc/10 Concept.md exists, >= 1500 bytes, valid Markdown headings",
                status="PASS" if ok1 else "FAIL",
                details=f"exists={r1['concept_exists']}, bytes={r1['concept_bytes']}, headings={r1['heading_count']}",
                artifacts=[c_path] if r1["concept_exists"] else [],
            )
        )
        ok2 = r1["concept_exists"] and r1["has_camera_body"]
        results.append(
            CheckResult(
                id="T1-F1-02",
                tier=1,
                feature="F1",
                description="Concept doc specifies camera-to-body relationship & head clipping mitigation",
                status="PASS" if ok2 else "FAIL",
                details="Camera/body/head clipping rules verified in concept doc." if ok2 else "Missing camera-to-body / head clipping design coverage.",
            )
        )
        ok3 = r1["concept_exists"] and r1["has_room_mechanics"]
        results.append(
            CheckResult(
                id="T1-F1-03",
                tier=1,
                feature="F1",
                description="Concept doc specifies flat untextured room, blocks, WASD, mouse-look & collision",
                status="PASS" if ok3 else "FAIL",
                details="Flat untextured room, blocks, locomotion, mouse-look & collision documented." if ok3 else "Missing room/blocks/movement/collision coverage.",
            )
        )
        ok4 = r1["concept_exists"] and r1["has_mesh_rig"]
        results.append(
            CheckResult(
                id="T1-F1-04",
                tier=1,
                feature="F1",
                description="Concept doc specifies rigged low-poly female base mesh & flat featureless face",
                status="PASS" if ok4 else "FAIL",
                details="Female base mesh, Blender/GLB rig, ./img/ inspiration & flat face documented." if ok4 else "Missing rigged female mesh / flat face integration details.",
            )
        )

    if ctx.dry_run and (not r1["adr_exists"] or r1["feature_spec_count"] == 0):
        results.append(
            _dry_status(
                ctx,
                "T1-F1-05",
                "F1",
                "Feature spec in doc/features/ and ADR-0001 exist and align with Godot 4.7 + C#",
                f"{config.ADR_0001_PATH} or {config.FEATURES_DIR}/*.md",
            )
        )
    else:
        ok5 = r1["specs_align_godot_cs"]
        results.append(
            CheckResult(
                id="T1-F1-05",
                tier=1,
                feature="F1",
                description="Feature spec in doc/features/ and ADR-0001 exist and align with Godot 4.7 + C#",
                status="PASS" if ok5 else "FAIL",
                details=f"adr_exists={r1['adr_exists']}, feature_specs={r1['feature_spec_count']}, aligned={ok5}",
                artifacts=r1["feature_specs"] + ([r1["adr_path"]] if r1["adr_exists"] else []),
            )
        )

    # ---- F2: Rigged Female Base Mesh & Blender Deformation (R2) [6 checks] ----
    blend_path = ctx.resolve_blend_path()
    if ctx.dry_run:
        missing_blend = None if (blend_path and blend_path.is_file()) else str(config.DEFAULT_BLEND_PATH)
        for cid, desc in [
            ("T1-F2-01", "res/models/FemaleBaseMesh.blend exists outside ./img/ and loads in Blender 5.3"),
            ("T1-F2-02", "Character mesh bounds (1.50-1.85m, soles near Z=0) and low-poly budget (500-15000 tris)"),
            ("T1-F2-03", "Complete humanoid Armature with required deform bones"),
            ("T1-F2-04", "Every character mesh vertex has > 0 normalized deform weight (|sum-1| <= 0.02)"),
            ("T1-F2-05", "Pose-mode torso/limb rotations deform mesh cleanly (moved>=50%, max_disp>=0.05m, stretch<=2.5)"),
        ]:
            results.append(_dry_status(ctx, cid, "F2", desc, missing_blend))
        missing_glb = None if config.GLB_PATH.is_file() else str(config.GLB_PATH)
        results.append(_dry_status(ctx, "T1-F2-06", "F2", "MdlFemaleBase.glb exists (>10KB), valid glTF2 binary with Idle & Walk animations + skin", missing_glb))
    else:
        bi = get_blender_inspect(ctx)
        bd = get_blender_deform(ctx, extreme=False) if bi.get("ok") else {}

        ok_f2_01 = bool(bi.get("ok")) and (blend_path is not None) and (config.IMG_DIR not in blend_path.parents)
        results.append(
            CheckResult(
                id="T1-F2-01",
                tier=1,
                feature="F2",
                description="res/models/FemaleBaseMesh.blend exists outside ./img/ and loads in Blender 5.3",
                status="PASS" if ok_f2_01 else "FAIL",
                details=f"Loaded {bi.get('blend_path')} in Blender {bi.get('blender_version')}" if ok_f2_01 else bi.get("error", "Failed to load .blend"),
                artifacts=[str(blend_path)] if blend_path else [],
            )
        )

        bounds = bi.get("bounds", {})
        h = float(bounds.get("height", 0.0))
        w = float(bounds.get("width_x", 0.0))
        min_z = float(bounds.get("min_z", 99.0))
        tris = int(bi.get("total_tris", 0))
        ok_f2_02 = (
            bool(bi.get("ok"))
            and config.HEIGHT_MIN_M <= h <= config.HEIGHT_MAX_M
            and w < h
            and abs(min_z) <= config.SOLE_Z_TOLERANCE_M
            and config.TRIS_MIN <= tris <= config.TRIS_MAX
        )
        results.append(
            CheckResult(
                id="T1-F2-02",
                tier=1,
                feature="F2",
                description="Character mesh bounds (1.50-1.85m, soles near Z=0) and low-poly budget (500-15000 tris)",
                status="PASS" if ok_f2_02 else "FAIL",
                details=f"height={h:.4f}m, width={w:.4f}m, min_z={min_z:.4f}m, tris={tris}",
            )
        )

        missing_bones = bi.get("missing_required_bones", list(config.REQUIRED_DEFORM_BONES))
        ok_f2_03 = bool(bi.get("ok")) and bi.get("primary_armature") is not None and len(missing_bones) == 0
        results.append(
            CheckResult(
                id="T1-F2-03",
                tier=1,
                feature="F2",
                description="Complete humanoid Armature with required deform bones",
                status="PASS" if ok_f2_03 else "FAIL",
                details=f"armature={bi.get('primary_armature')}, deform_bones={bi.get('deform_bone_count')}, missing={missing_bones}",
            )
        )

        unweighted = int(bi.get("unweighted_verts", -1))
        non_norm = int(bi.get("non_normalized_verts", -1))
        ok_f2_04 = bool(bi.get("ok")) and int(bi.get("total_verts", 0)) > 0 and unweighted == 0 and non_norm == 0
        results.append(
            CheckResult(
                id="T1-F2-04",
                tier=1,
                feature="F2",
                description="Every character mesh vertex has > 0 normalized deform weight (|sum-1| <= 0.02)",
                status="PASS" if ok_f2_04 else "FAIL",
                details=f"verts={bi.get('total_verts')}, unweighted={unweighted}, non_normalized={non_norm}",
            )
        )

        moved_ratio = float(bd.get("moved_ratio", 0.0))
        max_disp = float(bd.get("max_disp", 0.0))
        stretch = float(bd.get("max_edge_stretch_ratio", 99.0))
        missing_pose = bd.get("missing_pose_bones", ["unknown"])
        ok_f2_05 = (
            bool(bd.get("ok"))
            and len(missing_pose) == 0
            and moved_ratio >= config.MIN_MOVED_VERT_RATIO
            and max_disp >= config.MIN_MAX_DISP_M
            and stretch <= config.MAX_EDGE_STRETCH_RATIO
            and not bool(bd.get("has_nan_or_inf", True))
        )
        results.append(
            CheckResult(
                id="T1-F2-05",
                tier=1,
                feature="F2",
                description="Pose-mode torso/limb rotations deform mesh cleanly (moved>=50%, max_disp>=0.05m, stretch<=2.5)",
                status="PASS" if ok_f2_05 else "FAIL",
                details=f"moved_ratio={moved_ratio:.3f}, max_disp={max_disp:.4f}m, stretch={stretch:.4f}, missing_pose={missing_pose}",
            )
        )

        glb = inspect_glb_binary(ctx)
        m_bi = get_male_blender_inspect(ctx)
        m_glb = inspect_male_glb_binary(ctx)
        anims = glb.get("animations", [])
        m_anims = m_glb.get("animations", [])
        fem_run_min_z = float(bi.get("run_min_z", -99.0))
        fem_run_cam_d = float(bi.get("run_min_cam_dist", 0.0))
        male_run_min_z = float(m_bi.get("run_min_z", -99.0))
        male_run_cam_d = float(m_bi.get("run_min_cam_dist", 0.0))
        ok_f2_06 = (
            bool(glb.get("valid_glb"))
            and bool(m_glb.get("valid_glb"))
            and bool(m_bi.get("ok"))
            and int(glb.get("size", 0)) > 10240
            and int(m_glb.get("size", 0)) > 10240
            and int(glb.get("skin_count", 0)) >= 1
            and int(glb.get("joint_count", 0)) >= 15
            and int(glb.get("joint_count", 0)) == int(m_glb.get("joint_count", -1))
            and set(glb.get("joint_names", [])) == set(m_glb.get("joint_names", []))
            and int(m_bi.get("unweighted_verts", -1)) == 0
            and int(m_glb.get("texture_count", 1)) == 0
            and fem_run_min_z >= -0.005
            and fem_run_cam_d >= 0.065
            and male_run_min_z >= -0.005
            and male_run_cam_d >= 0.065
            and all(req_clip in anims for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
            and all(req_clip in m_anims for req_clip in config.REQUIRED_LOCOMOTION_CLIPS)
        )
        results.append(
            CheckResult(
                id="T1-F2-06",
                tier=1,
                feature="F2",
                description="MdlFemaleBase.glb & MdlMaleBase.glb valid glTF2 binaries with Run clearance (cam_dist>=0.065m), 51-bone parity & all required clips",
                status="PASS" if ok_f2_06 else "FAIL",
                details=(
                    f"fem_valid={glb.get('valid_glb')}(joints={glb.get('joint_count', 0)},run_z={fem_run_min_z:.4f}m,run_cam={fem_run_cam_d:.4f}m), "
                    f"male_valid={m_glb.get('valid_glb')}(joints={m_glb.get('joint_count', 0)},run_z={male_run_min_z:.4f}m,run_cam={male_run_cam_d:.4f}m), "
                    f"anims={anims}"
                ),
                artifacts=[str(p) for p in (config.GLB_PATH, config.MALE_GLB_PATH) if p.is_file()],
            )
        )

    # ---- F3: Godot 4.7 + C# Build, Import & Project Integrity (R3) [5 checks] ----
    audit = audit_runtime_structure(ctx)
    if ctx.dry_run:
        missing_sln = None if audit["sln_exists"] else str(config.SLN_PATH)
        missing_proj = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        results.append(_dry_status(ctx, "T1-F3-01", "F3", "src/.fgvm-version, Runtime.sln, Runtime.csproj, project.godot exist & valid", missing_proj or missing_sln))
        results.append(_dry_status(ctx, "T1-F3-02", "F3", "dotnet build src/Runtime.sln -c Debug exits 0", missing_sln))
        results.append(_dry_status(ctx, "T1-F3-03", "F3", "dotnet test src/Runtime.sln -c Debug exits 0 with >= 1 passing tests", missing_sln))
        results.append(_dry_status(ctx, "T1-F3-04", "F3", "fgvm godot --headless --import exits 0 with zero ERROR/SCRIPT ERROR lines", missing_proj))
        results.append(_dry_status(ctx, "T1-F3-05", "F3", "Lvl01Showcase.tscn & EntPlayer.tscn instantiate cleanly in e2e_probe.gd", missing_proj))
    else:
        ok_f3_01 = (
            audit["fgvm_exists"]
            and audit["fgvm_val"] == config.EXPECTED_GODOT_VERSION
            and audit["sln_exists"]
            and audit["csproj_exists"]
            and audit["has_godot_sdk"]
            and audit["proj_godot_exists"]
            and bool(audit["main_scene_val"])
            and len(audit["missing_godot_inputs"]) == 0
        )
        results.append(
            CheckResult(
                id="T1-F3-01",
                tier=1,
                feature="F3",
                description="src/.fgvm-version, Runtime.sln, Runtime.csproj, project.godot exist & valid",
                status="PASS" if ok_f3_01 else "FAIL",
                details=f"fgvm='{audit['fgvm_val']}', sln={audit['sln_exists']}, csproj={audit['csproj_exists']}, sdk={audit['has_godot_sdk']}, main_scene='{audit['main_scene_val']}', missing_inputs={audit['missing_godot_inputs']}",
            )
        )

        db = run_dotnet_build(ctx, "Debug")
        results.append(
            CheckResult(
                id="T1-F3-02",
                tier=1,
                feature="F3",
                description="dotnet build src/Runtime.sln -c Debug exits 0",
                status="PASS" if db.get("ok") else "FAIL",
                details="dotnet build -c Debug succeeded (0 errors)." if db.get("ok") else f"dotnet build failed rc={db.get('rc')}: {db.get('error') or db.get('stdout_tail')}",
            )
        )

        dt = run_dotnet_test(ctx)
        results.append(
            CheckResult(
                id="T1-F3-03",
                tier=1,
                feature="F3",
                description="dotnet test src/Runtime.sln -c Debug exits 0 with >= 1 passing tests",
                status="PASS" if dt.get("ok") else "FAIL",
                details=f"passed={dt.get('passed', 0)}, failed={dt.get('failed', 0)}, not_executed={dt.get('not_executed', 0)}, total={dt.get('total', 0)}, rc={dt.get('rc')}",
            )
        )

        gi = run_godot_import(ctx)
        results.append(
            CheckResult(
                id="T1-F3-04",
                tier=1,
                feature="F3",
                description="fgvm godot --headless --import exits 0 with zero ERROR/SCRIPT ERROR lines",
                status="PASS" if gi.get("ok") else "FAIL",
                details="Godot headless import clean (0 errors)." if gi.get("ok") else f"rc={gi.get('rc')}, errors={gi.get('godot_errors') or gi.get('error')}",
            )
        )

        gp = run_godot_probe(ctx)
        probe = gp.get("probe", {})
        nodes = probe.get("nodes", {})
        ok_f3_05 = bool(gp.get("ok")) and bool(nodes.get("has_player")) and bool(nodes.get("has_camera"))
        results.append(
            CheckResult(
                id="T1-F3-05",
                tier=1,
                feature="F3",
                description="Lvl01Showcase.tscn & EntPlayer.tscn instantiate cleanly in e2e_probe.gd",
                status="PASS" if ok_f3_05 else "FAIL",
                details=f"rc={gp.get('rc')}, player={nodes.get('player_name')}, camera={nodes.get('camera_name')}, errors={gp.get('godot_errors') or gp.get('error', '')}",
            )
        )

    # ---- F4: Player Locomotion, Mouse-Look & Collision Detection (R3) [6 checks] ----
    if ctx.dry_run:
        missing_proj = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        for cid, desc in [
            ("T1-F4-01", "All 11 canonical InputMap actions registered in Runtime"),
            ("T1-F4-02", "Forward/backward movement translates player >= 0.5m along facing vector"),
            ("T1-F4-03", "Left/right strafe translates player >= 0.5m laterally"),
            ("T1-F4-04", "Mouse-look horizontal motion rotates player yaw right (delta_yaw <= -15 deg)"),
            ("T1-F4-05", "Mouse-look vertical motion rotates camera pitch down (delta_pitch <= -15 deg)"),
            ("T1-F4-06", "Collision detection blocks player at StaticBody3D room wall and interior block (penetration <= 0.04m margin)"),
        ]:
            results.append(_dry_status(ctx, cid, "F4", desc, missing_proj))
    else:
        gp = run_godot_probe(ctx)
        probe = gp.get("probe", {})
        nodes = probe.get("nodes", {})
        sim = probe.get("simulation", {})

        act_map = nodes.get("input_actions", {})
        ok_f4_01 = bool(gp.get("ok")) and all(bool(act_map.get(a)) for a in config.REQUIRED_INPUT_ACTIONS)
        results.append(
            CheckResult(
                id="T1-F4-01",
                tier=1,
                feature="F4",
                description="All 11 canonical InputMap actions registered in Runtime",
                status="PASS" if ok_f4_01 else "FAIL",
                details=f"input_actions={act_map}",
            )
        )

        fwd_d = float(sim.get("forward_disp", 0.0))
        bwd_d = float(sim.get("backward_disp", 0.0))
        fwd_dot = float(sim.get("forward_dot", 0.0))
        bwd_dot = float(sim.get("backward_dot", 0.0))
        ok_f4_02 = bool(gp.get("ok")) and fwd_d >= 0.5 and bwd_d >= 0.5 and fwd_dot >= 0.8 and bwd_dot <= -0.8
        results.append(
            CheckResult(
                id="T1-F4-02",
                tier=1,
                feature="F4",
                description="Forward/backward movement translates player >= 0.5m along facing vector",
                status="PASS" if ok_f4_02 else "FAIL",
                details=f"fwd={fwd_d:.3f}m (dot={fwd_dot:.2f}), bwd={bwd_d:.3f}m (dot={bwd_dot:.2f})",
            )
        )

        left_d = float(sim.get("left_disp", 0.0))
        right_d = float(sim.get("right_disp", 0.0))
        left_dot = float(sim.get("left_lateral_dot", 0.0))
        right_dot = float(sim.get("right_lateral_dot", 0.0))
        ok_f4_03 = bool(gp.get("ok")) and left_d >= 0.5 and right_d >= 0.5 and left_dot <= -0.8 and right_dot >= 0.8
        results.append(
            CheckResult(
                id="T1-F4-03",
                tier=1,
                feature="F4",
                description="Left/right strafe translates player >= 0.5m laterally",
                status="PASS" if ok_f4_03 else "FAIL",
                details=f"left={left_d:.3f}m (lat_dot={left_dot:.2f}), right={right_d:.3f}m (lat_dot={right_dot:.2f})",
            )
        )

        yaw_deg = float(sim.get("yaw_delta_300px_deg", 0.0))
        ok_f4_04 = bool(gp.get("ok")) and yaw_deg <= -15.0
        results.append(
            CheckResult(
                id="T1-F4-04",
                tier=1,
                feature="F4",
                description="Mouse-look horizontal motion rotates player yaw right (delta_yaw <= -15 deg)",
                status="PASS" if ok_f4_04 else "FAIL",
                details=f"delta_yaw={yaw_deg:.2f} deg for +300px horizontal motion",
            )
        )

        pitch_deg = float(sim.get("pitch_delta_200px_deg", 0.0))
        ok_f4_05 = bool(gp.get("ok")) and pitch_deg <= -15.0
        results.append(
            CheckResult(
                id="T1-F4-05",
                tier=1,
                feature="F4",
                description="Mouse-look vertical motion rotates camera pitch down (delta_pitch <= -15 deg)",
                status="PASS" if ok_f4_05 else "FAIL",
                details=f"delta_pitch={pitch_deg:.2f} deg for +200px vertical motion",
            )
        )

        blk_hit = bool(sim.get("block_hit"))
        blk_pen = float(sim.get("block_penetration", 99.0))
        wal_hit = bool(sim.get("wall_hit"))
        wal_pen = float(sim.get("wall_penetration", 99.0))
        has_wal_settled = "wall_settled_penetration" in sim
        wal_settled = float(sim.get("wall_settled_penetration", 99.0))
        ok_f4_06 = (
            bool(gp.get("ok"))
            and blk_hit
            and wal_hit
            and has_wal_settled
            and 0.0 <= blk_pen <= 0.02
            and 0.0 <= wal_pen <= 0.04
            and 0.0 <= wal_settled <= 0.02
        )
        results.append(
            CheckResult(
                id="T1-F4-06",
                tier=1,
                feature="F4",
                description="Collision detection blocks player at StaticBody3D room wall and interior block (penetration <= 0.04m margin)",
                status="PASS" if ok_f4_06 else "FAIL",
                details=f"block=({sim.get('block_target_name')}, hit={blk_hit}, pen={blk_pen:.4f}m), wall=({sim.get('wall_target_name')}, hit={wal_hit}, pen={wal_pen:.4f}m, settled={wal_settled:.4f}m)",
            )
        )

        jc = probe.get("jumping_and_crouching", {})
        j_apex = float(jc.get("jump_apex_y", 0.0))
        j_land_y = float(jc.get("jump_landed_y", 99.0))
        j_land_ok = bool(jc.get("jump_landed_on_floor", False))
        j_anim = str(jc.get("jump_anim_airborne", ""))
        ls_y = float(jc.get("low_step_landed_y", 0.0))
        ls_floor = bool(jc.get("low_step_on_floor", False))
        so_y = float(jc.get("step_off_y", 99.0))
        so_floor = bool(jc.get("step_off_on_floor", False))
        ok_f4_07 = (
            bool(gp.get("ok"))
            and j_apex > 0.65
            and j_land_ok
            and abs(j_land_y) <= 0.04
            and "jump" in j_anim.lower()
            and ls_floor
            and 0.44 <= ls_y <= 0.58
            and so_floor
            and abs(so_y) <= 0.04
        )
        results.append(
            CheckResult(
                id="T1-F4-07",
                tier=1,
                feature="F4",
                description="Grounded vertical jump reaches apex > 0.65m, plays Jump, mounts BlockLowStep (Y ~ 0.50m), and steps off cleanly",
                status="PASS" if ok_f4_07 else "FAIL",
                details=(
                    f"apex={j_apex:.3f}m, anim='{j_anim}', land=({j_land_y:.3f}m,floor={j_land_ok}), "
                    f"low_step=({ls_y:.3f}m,floor={ls_floor}), step_off=({so_y:.3f}m,floor={so_floor})"
                ),
            )
        )

        cr_eye = float(jc.get("crouch_eye_height", 99.0))
        cr_cap = float(jc.get("crouch_capsule_height", 99.0))
        ci_anim = str(jc.get("crouch_idle_anim", ""))
        cw_anim = str(jc.get("crouch_walk_anim", ""))
        cw_spd = float(jc.get("crouch_walk_speed_mps", 99.0))
        lin_blk = bool(jc.get("lintel_standing_blocked", False))
        post_z = float(jc.get("post_lintel_z", 0.0))
        ok_f4_08 = (
            bool(gp.get("ok"))
            and lin_blk
            and 0.96 <= cr_eye <= 1.08
            and 1.10 <= cr_cap <= 1.20
            and ci_anim == "CrouchIdle"
            and cw_anim == "CrouchWalk"
            and 0.8 <= cw_spd <= 2.6
            and post_z >= 6.5
        )
        results.append(
            CheckResult(
                id="T1-F4-08",
                tier=1,
                feature="F4",
                description="Standing blocked at BlockCrouchLintel (Y=1.30m); Hold-to-Crouch lowers capsule (1.15m) & eye (1.02m) and passes under",
                status="PASS" if ok_f4_08 else "FAIL",
                details=(
                    f"standing_blocked={lin_blk}, crouch_eye={cr_eye:.3f}m, crouch_cap={cr_cap:.3f}m, "
                    f"idle_anim='{ci_anim}', walk_anim='{cw_anim}', speed={cw_spd:.2f}m/s, exit_z={post_z:.2f}m"
                ),
            )
        )

        spr = probe.get("sprinting", {})
        w_05 = float(spr.get("walk_05s_disp", 0.0))
        s_05 = float(spr.get("sprint_05s_disp", 0.0))
        s_anim = str(spr.get("sprint_anim", ""))
        f_rest = float(spr.get("fov_at_rest", 0.0))
        s_fov = float(spr.get("sprint_fov_deg", 0.0))
        ps_fov = float(spr.get("post_sprint_fov_deg", 99.0))
        ps_idle = str(spr.get("post_sprint_idle_anim", ""))
        ok_f4_09 = (
            bool(gp.get("ok"))
            and 1.75 <= w_05 <= 2.25
            and s_05 >= 2.85
            and s_05 >= (w_05 * 1.40)
            and s_anim == "Run"
            and 79.5 <= f_rest <= 80.5
            and 83.2 <= s_fov <= 84.5
            and 79.5 <= ps_fov <= 80.5
            and ps_idle == "Idle"
        )
        results.append(
            CheckResult(
                id="T1-F4-09",
                tier=1,
                feature="F4",
                description="Pure-forward sprinting (Shift+W) accelerates to ~6.5 m/s (>1.4x walk), plays Run, and widens FOV (80->84->80 deg)",
                status="PASS" if ok_f4_09 else "FAIL",
                details=(
                    f"walk_05s={w_05:.3f}m, sprint_05s={s_05:.3f}m, anim='{s_anim}'->'{ps_idle}', "
                    f"fov=({f_rest:.2f}->{s_fov:.2f}->{ps_fov:.2f})deg"
                ),
            )
        )

    # ---- F5: Full-Body Visibility, Untextured Room & Visual Artifacts (R2/R3) [5 checks] ----
    if ctx.dry_run:
        missing_blend = None if (blend_path and blend_path.is_file()) else str(config.DEFAULT_BLEND_PATH)
        missing_proj = None if audit["proj_godot_exists"] else str(config.PROJECT_GODOT_PATH)
        results.append(_dry_status(ctx, "T1-F5-01", "F5", "Blender renders all 7 multi-angle PNGs (>= 512x512, non-blank)", missing_blend))
        results.append(_dry_status(ctx, "T1-F5-02", "F5", "Character face geometry is flat/featureless (0 head small islands, head verts <= 35%)", missing_blend))
        results.append(_dry_status(ctx, "T1-F5-03", "F5", "EntPlayer Camera3D eye height in [1.45, 1.75]m, Head uses ShadowsOnly/culling, and BodyMesh is visible", missing_proj))
        results.append(_dry_status(ctx, "T1-F5-04", "F5", "Downward pitch (-65 deg) look_down_body.png captures visible body without clipping", missing_proj))
        results.append(_dry_status(ctx, "T1-F5-05", "F5", "All 5 Godot runtime PNGs generated as valid non-blank PNGs (>= 640x360)", missing_proj))
    else:
        br = get_blender_renders(ctx)
        bi = get_blender_inspect(ctx)
        gp = run_godot_probe(ctx)
        probe = gp.get("probe", {})
        nodes = probe.get("nodes", {})
        sim = probe.get("simulation", {})
        ra = probe.get("rendering_audit", {})

        # T1-F5-01: 7 Blender PNGs
        b_paths = [ctx.blender_render_dir / fn for fn in config.BLENDER_RENDER_FILES]
        b_metrics = {fn: inspect_png(ctx.blender_render_dir / fn) for fn in config.BLENDER_RENDER_FILES}
        ok_f5_01 = bool(br.get("ok")) and all(
            m.valid
            and m.width >= config.MIN_BLENDER_PNG_SIZE
            and m.height >= config.MIN_BLENDER_PNG_SIZE
            and m.stddev_luma >= config.MIN_PNG_STDDEV
            for m in b_metrics.values()
        )
        results.append(
            CheckResult(
                id="T1-F5-01",
                tier=1,
                feature="F5",
                description="Blender renders all 7 multi-angle PNGs (>= 512x512, non-blank)",
                status="PASS" if ok_f5_01 else "FAIL",
                details=(
                    f"All 7 Blender PNGs valid ({config.MIN_BLENDER_PNG_SIZE}+ px, stddev >= {config.MIN_PNG_STDDEV})."
                    if ok_f5_01
                    else f"render_err={br.get('error', '')}, stats=" + ", ".join(f"{k}:valid={v.valid}({v.width}x{v.height},std={v.stddev_luma:.1f})" for k, v in b_metrics.items())
                ),
                artifacts=[str(p) for p in b_paths if p.is_file()],
            )
        )

        # T1-F5-02: Flat featureless face
        head_islands = int(bi.get("head_small_islands", -1))
        head_ratio = float(bi.get("head_vert_ratio", 1.0))
        ok_f5_02 = bool(bi.get("ok")) and head_islands == 0 and 0.0 < head_ratio <= config.MAX_HEAD_VERT_RATIO
        results.append(
            CheckResult(
                id="T1-F5-02",
                tier=1,
                feature="F5",
                description="Character face geometry is flat/featureless (0 head small islands, head verts <= 35%)",
                status="PASS" if ok_f5_02 else "FAIL",
                details=f"head_small_islands={head_islands}, head_vert_ratio={head_ratio:.3f}",
            )
        )

        # T1-F5-03: Eye height, Head ShadowsOnly, and BodyMesh visibility
        eye_h = float(nodes.get("camera_eye_height", -1.0))
        head_hidden = bool(ra.get("head_hidden_ok", False))
        body_visible = bool(ra.get("body_visible_ok", False))
        ok_f5_03 = bool(gp.get("ok")) and 1.45 <= eye_h <= 1.75 and head_hidden and body_visible
        results.append(
            CheckResult(
                id="T1-F5-03",
                tier=1,
                feature="F5",
                description="EntPlayer Camera3D eye height in [1.45, 1.75]m, Head uses ShadowsOnly/culling, and BodyMesh is visible",
                status="PASS" if ok_f5_03 else "FAIL",
                details=f"camera_eye_height={eye_h:.3f}m, head_hidden_ok={head_hidden}, body_visible_ok={body_visible}, head_nodes={ra.get('head_nodes', [])}, body_nodes={ra.get('body_nodes', [])}",
            )
        )

        # T1-F5-04: Downward body screenshot
        ld_path = ctx.godot_render_dir / "look_down_body.png"
        es_path = ctx.godot_render_dir / "eye_level_straight.png"
        ld_m = inspect_png(ld_path)
        es_m = inspect_png(es_path)
        lower_rms = compute_png_rms_diff(ld_m, es_m, lower_half_only=True) or 0.0
        ld_pitch = float(sim.get("look_down_pitch_deg", 0.0))
        ok_f5_04 = (
            bool(gp.get("ok"))
            and head_hidden
            and body_visible
            and -75.0 <= ld_pitch <= -55.0
            and ld_m.valid
            and ld_m.stddev_luma >= config.MIN_PNG_STDDEV
            and lower_rms >= 5.0
        )
        results.append(
            CheckResult(
                id="T1-F5-04",
                tier=1,
                feature="F5",
                description="Downward pitch (-65 deg) look_down_body.png captures visible body without clipping",
                status="PASS" if ok_f5_04 else "FAIL",
                details=f"pitch={ld_pitch:.1f} deg, head_hidden={head_hidden}, body_visible={body_visible}, png_std={ld_m.stddev_luma:.2f}, lower_rms_diff={lower_rms:.2f}",
                artifacts=[str(ld_path)] if ld_path.is_file() else [],
            )
        )

        # T1-F5-05: All 9 Godot PNGs valid
        g_paths = [ctx.godot_render_dir / fn for fn in config.GODOT_RENDER_FILES]
        g_metrics = {fn: inspect_png(ctx.godot_render_dir / fn) for fn in config.GODOT_RENDER_FILES}
        ok_f5_05 = bool(gp.get("ok")) and all(
            m.valid
            and m.width >= config.MIN_GODOT_PNG_WIDTH
            and m.height >= config.MIN_GODOT_PNG_HEIGHT
            and m.stddev_luma >= config.MIN_PNG_STDDEV
            for m in g_metrics.values()
        )
        results.append(
            CheckResult(
                id="T1-F5-05",
                tier=1,
                feature="F5",
                description="All 9 Godot runtime PNGs generated as valid non-blank PNGs (>= 640x360)",
                status="PASS" if ok_f5_05 else "FAIL",
                details=(
                    "All 9 Godot viewport screenshots valid."
                    if ok_f5_05
                    else "Godot PNG stats=" + ", ".join(f"{k}:valid={v.valid}({v.width}x{v.height},std={v.stddev_luma:.1f})" for k, v in g_metrics.items())
                ),
                artifacts=[str(p) for p in g_paths if p.is_file()],
            )
        )

    return results
