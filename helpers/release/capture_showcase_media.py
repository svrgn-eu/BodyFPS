"""Capture deterministic 1280x720 showcase screenshots and animated hero WebP into doc/media/."""

from __future__ import annotations

import argparse
import math
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageStat


GODOT_ERROR_MARKERS: tuple[str, ...] = (
    "ERROR:",
    "SCRIPT ERROR:",
    "Parse Error",
)

CAPTURE_GD_TEMPLATE = r'''extends SceneTree

var _out_dir: String = ""
var _frames_dir: String = ""
var _scene_root: Node = null
var _player: CharacterBody3D = null
var _camera: Camera3D = null
var _step: int = 0
var _busy: bool = false
var _started: bool = false
var _done: bool = false
var _yaw_per_px: float = -0.0025
var _pitch_per_px: float = -0.0025


func _initialize() -> void:
	var user_args: PackedStringArray = OS.get_cmdline_user_args()
	if user_args.size() >= 1:
		_out_dir = user_args[0]
	if user_args.size() >= 2:
		_frames_dir = user_args[1]
	DirAccess.make_dir_recursive_absolute(_out_dir)
	DirAccess.make_dir_recursive_absolute(_frames_dir)

	var main_scene_path: String = str(ProjectSettings.get_setting("application/run/main_scene", ""))
	var packed: PackedScene = ResourceLoader.load(main_scene_path) as PackedScene
	if packed == null:
		printerr("ERROR: Failed to load main scene: " + main_scene_path)
		quit(2)
		return
	_scene_root = packed.instantiate()
	root.add_child(_scene_root)
	_started = true


func _physics_process(_delta: float) -> bool:
	if _done or not _started or _busy:
		return false
	_step += 1
	if _step < 4:
		return false
	if _step == 4:
		var bodies: Array[Node] = _scene_root.find_children("*", "CharacterBody3D", true, false)
		if not bodies.is_empty():
			_player = bodies[0] as CharacterBody3D
		if _player != null:
			var cams: Array[Node] = _player.find_children("*", "Camera3D", true, false)
			if not cams.is_empty():
				_camera = cams[0] as Camera3D
		if _player == null or _camera == null:
			printerr("ERROR: Missing EntPlayer or Camera3D")
			quit(3)
			return true
		_busy = true
		_capture_sequence()
		return false
	return false


func _wrap_angle(a: float) -> float:
	var res: float = fmod(a + PI, TAU)
	if res < 0.0:
		res += TAU
	return res - PI


func _get_cam_yaw() -> float:
	var fwd: Vector3 = -_camera.global_transform.basis.z
	return atan2(-fwd.x, -fwd.z)


func _get_cam_pitch() -> float:
	var fwd: Vector3 = -_camera.global_transform.basis.z
	return asin(clamp(fwd.y, -1.0, 1.0))


func _inject_action(action_name: String, pressed: bool) -> void:
	var ev: InputEventAction = InputEventAction.new()
	ev.action = StringName(action_name)
	ev.pressed = pressed
	ev.strength = 1.0 if pressed else 0.0
	Input.parse_input_event(ev)


func _inject_mouse(dx: float, dy: float) -> void:
	var ev: InputEventMouseMotion = InputEventMouseMotion.new()
	ev.relative = Vector2(dx, dy)
	ev.velocity = Vector2(dx * 60.0, dy * 60.0)
	Input.parse_input_event(ev)
	Input.flush_buffered_events()


func _wait_ticks(count: int) -> void:
	for _i: int in range(count):
		await physics_frame


func _steer_yaw(target_yaw: float) -> void:
	for _i: int in range(8):
		var err: float = _wrap_angle(target_yaw - _get_cam_yaw())
		if abs(err) < 0.02:
			break
		_inject_mouse(clamp(err / _yaw_per_px, -600.0, 600.0), 0.0)
		await _wait_ticks(2)


func _steer_pitch(target_pitch: float) -> void:
	for _i: int in range(10):
		var err: float = target_pitch - _get_cam_pitch()
		if abs(err) < 0.02:
			break
		_inject_mouse(0.0, clamp(err / _pitch_per_px, -600.0, 600.0))
		await _wait_ticks(2)


func _save_shot(abs_path: String) -> void:
	await process_frame
	await RenderingServer.frame_post_draw
	var img: Image = root.get_texture().get_image()
	if img != null:
		img.save_png(abs_path)


func _capture_sequence() -> void:
	var frame_idx: int = 0
	var overlay: Node = _scene_root.find_child("UiShowcaseOverlay", true, false)

	# 1. Horizon framing + F1 controls collapsed cleanly -> hero frame 0..1
	await _steer_yaw(0.0)
	await _steer_pitch(0.0)
	await _wait_ticks(6)
	await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
	frame_idx += 1

	# Collapse F1 help if visible so body view shots stay clean
	if InputMap.has_action(&"ui_showcase_help_toggle"):
		_inject_action("ui_showcase_help_toggle", true)
		await _wait_ticks(2)
		_inject_action("ui_showcase_help_toggle", false)
		await _wait_ticks(4)

	# 2. Downward -75 deg full-body stride (shot_01 + hero frames)
	await _steer_pitch(deg_to_rad(-75.0))
	_inject_action("game_move_forward", true)
	for _s: int in range(3):
		await _wait_ticks(12)
		await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
		frame_idx += 1
	await _save_shot(_out_dir.path_join("shot_01_downward_fullbody.png"))
	_inject_action("game_move_forward", false)
	await _wait_ticks(4)

	# 3. Real-time ShadowsOnly grounding shot (angled view showing shadow on floor)
	await _steer_yaw(deg_to_rad(-48.0))
	await _steer_pitch(deg_to_rad(-62.0))
	await _wait_ticks(8)
	await _save_shot(_out_dir.path_join("shot_02_shadow_grounding.png"))
	await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
	frame_idx += 1

	# 4. Forward sprint at 84 deg FOV + downward/horizon view (hero + shot_03)
	await _steer_yaw(deg_to_rad(15.0))
	await _steer_pitch(deg_to_rad(-42.0))
	_inject_action("game_sprint", true)
	_inject_action("game_move_forward", true)
	await _wait_ticks(22)
	await _save_shot(_out_dir.path_join("shot_03_crouch_and_sprint.png"))
	await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
	frame_idx += 1
	_inject_action("game_move_forward", false)
	_inject_action("game_sprint", false)
	await _wait_ticks(6)

	# 5. Crouch stance frame for hero reel
	_inject_action("game_crouch", true)
	await _steer_pitch(deg_to_rad(-68.0))
	await _wait_ticks(16)
	await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
	frame_idx += 1
	_inject_action("game_crouch", false)
	await _wait_ticks(10)

	# 6. Enable F3 Telemetry capture for shot_04 telemetry panel
	await _steer_yaw(0.0)
	await _steer_pitch(deg_to_rad(-55.0))
	if InputMap.has_action(&"ui_showcase_telemetry_toggle"):
		_inject_action("ui_showcase_telemetry_toggle", true)
		await _wait_ticks(2)
		_inject_action("ui_showcase_telemetry_toggle", false)
		await _wait_ticks(6)
	elif overlay != null and overlay.has_method("ToggleTelemetry"):
		overlay.call("ToggleTelemetry")
		await _wait_ticks(6)
	await _save_shot(_frames_dir.path_join("telemetry_ref.png"))

	# 7. Open ScrPauseMenu -> ScrCharacterSelect -> Male 3D turntable for shot_04 & hero frames
	_inject_action("ui_pause_menu_toggle", true)
	await _wait_ticks(2)
	_inject_action("ui_pause_menu_toggle", false)
	await _wait_ticks(6)

	var pause_menu: Node = _scene_root.find_child("ScrPauseMenu", true, false)
	if pause_menu != null:
		var char_btn: Button = pause_menu.find_child("CharacterButton", true, false) as Button
		if char_btn != null:
			char_btn.emit_signal("pressed")
			await _wait_ticks(10)

	var char_select: Node = _scene_root.find_child("ScrCharacterSelect", true, false)
	if char_select != null:
		await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
		frame_idx += 1
		var next_btn: Button = char_select.find_child("NextButton", true, false) as Button
		if next_btn != null:
			next_btn.emit_signal("pressed")
			await _wait_ticks(12)
		await _save_shot(_frames_dir.path_join("char_select_male.png"))
		await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
		frame_idx += 1
		var rot_btn: Button = char_select.find_child("RotateRightButton", true, false) as Button
		if rot_btn != null:
			rot_btn.emit_signal("pressed")
			await _wait_ticks(8)
			await _save_shot(_frames_dir.path_join("hero_%02d.png" % frame_idx))
			frame_idx += 1

	_done = true
	quit(0)
'''


def _read_fgvm_version(repo_root: Path) -> str:
    fgvm_file = repo_root / "src" / ".fgvm-version"
    return fgvm_file.read_text(encoding="utf-8").strip()


def _resolve_godot_bin(fgvm_version: str) -> Path:
    subprocess.run(["fgvm", "set", fgvm_version], check=True, capture_output=True)
    proc = subprocess.run(["fgvm", "which"], check=True, capture_output=True, text=True)
    return Path(proc.stdout.strip())


def _compute_luma_stddev(image_path: Path) -> float:
    with Image.open(image_path) as img:
        gray = img.convert("L")
        stat = ImageStat.Stat(gray)
        return float(stat.stddev[0])


def _detect_telemetry_card_bbox(tel_img: Image.Image) -> tuple[int, int, int, int]:
    w, h = tel_img.size
    search_x0 = min(700, w)
    search_y1 = min(460, h)
    gray = tel_img.convert("L")
    px = gray.load()
    row_counts: list[tuple[int, int]] = []
    col_counts: dict[int, int] = {}

    for y in range(0, search_y1):
        cnt = 0
        for x in range(search_x0, w):
            if px[x, y] < 75:
                cnt += 1
                col_counts[x] = col_counts.get(x, 0) + 1
        if cnt >= 40:
            row_counts.append((y, cnt))

    cols = sorted(x for x, cnt in col_counts.items() if cnt >= 40)
    if row_counts and cols:
        y0 = row_counts[0][0]
        y1 = row_counts[-1][0] + 1
        x0 = cols[0]
        x1 = cols[-1] + 1
        return (x0, y0, x1, y1)

    return (min(852, w), min(18, h), min(1262, w), min(405, h))


def _compose_shot04(char_select_png: Path, telemetry_png: Path, out_png: Path) -> None:
    if char_select_png.is_file() and telemetry_png.is_file():
        with Image.open(char_select_png) as cs_img, Image.open(telemetry_png) as tel_img:
            base = cs_img.convert("RGBA")
            w, _ = base.size
            crop_box = _detect_telemetry_card_bbox(tel_img)
            card = tel_img.convert("RGBA").crop(crop_box)
            max_width = 242
            if card.width > max_width and card.width > 0:
                scaled_height = max(1, round(card.height * (max_width / float(card.width))))
                card = card.resize((max_width, scaled_height), Image.Resampling.LANCZOS)
            base.paste(card, (w - card.width - 12, 18), card)
            base.convert("RGB").save(out_png)
    elif char_select_png.is_file():
        shutil.copy2(char_select_png, out_png)
    elif telemetry_png.is_file():
        shutil.copy2(telemetry_png, out_png)
    else:
        raise FileNotFoundError("Neither char_select_male.png nor telemetry_ref.png was captured.")


def _assemble_hero_webp(frame_paths: list[Path], out_webp: Path) -> None:
    if not frame_paths:
        raise RuntimeError("No hero frames captured for showcase_hero_loop.webp")
    frames: list[Image.Image] = []
    for fp in frame_paths:
        with Image.open(fp) as im:
            frames.append(im.convert("RGB").resize((1280, 720), Image.Resampling.LANCZOS))
    frames[0].save(
        out_webp,
        format="WEBP",
        save_all=True,
        append_images=frames[1:],
        duration=550,
        loop=0,
        quality=82,
        method=4,
    )


def capture_showcase_media(repo_root: Path, media_dir: Path) -> list[Path]:
    """Run Godot windowed capture and generate doc/media/ PNGs and animated WebP."""
    fgvm_version = _read_fgvm_version(repo_root)
    godot_bin = _resolve_godot_bin(fgvm_version)
    runtime_dir = repo_root / "src" / "Runtime"
    media_dir.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory(prefix="bodyfps_media_") as tmp_str:
        tmp_dir = Path(tmp_str)
        frames_dir = tmp_dir / "frames"
        frames_dir.mkdir(parents=True, exist_ok=True)
        gd_script = tmp_dir / "capture_media.gd"
        gd_script.write_text(CAPTURE_GD_TEMPLATE, encoding="utf-8")

        cmd = [
            str(godot_bin),
            "--path",
            str(runtime_dir),
            "--windowed",
            "--resolution",
            "1280x720",
            "--fixed-fps",
            "60",
            "--script",
            str(gd_script),
            "--",
            str(media_dir),
            str(frames_dir),
        ]
        proc = subprocess.run(
            cmd,
            cwd=str(repo_root),
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=180,
        )
        combined_lines = (proc.stdout + "\n" + proc.stderr).splitlines()
        godot_errors = [
            ln.strip() for ln in combined_lines if any(m in ln for m in GODOT_ERROR_MARKERS)
        ]
        if proc.returncode != 0 or godot_errors:
            raise RuntimeError(
                f"Godot media capture failed (rc={proc.returncode}): errors={godot_errors}\n"
                f"stderr={proc.stderr[-800:]}"
            )

        shot04 = media_dir / "shot_04_character_preview_and_telemetry.png"
        _compose_shot04(
            frames_dir / "char_select_male.png",
            frames_dir / "telemetry_ref.png",
            shot04,
        )

        hero_frames = sorted(frames_dir.glob("hero_*.png"))
        hero_webp = media_dir / "showcase_hero_loop.webp"
        _assemble_hero_webp(hero_frames, hero_webp)

    expected_outputs = [
        media_dir / "shot_01_downward_fullbody.png",
        media_dir / "shot_02_shadow_grounding.png",
        media_dir / "shot_03_crouch_and_sprint.png",
        media_dir / "shot_04_character_preview_and_telemetry.png",
        media_dir / "showcase_hero_loop.webp",
    ]
    for out_file in expected_outputs:
        if not out_file.is_file():
            raise FileNotFoundError(f"Expected showcase media missing: {out_file}")
        stddev = _compute_luma_stddev(out_file)
        if not math.isfinite(stddev) or stddev < 5.0:
            raise RuntimeError(f"Captured media {out_file.name} failed variance check: stddev={stddev:.2f}")
        print(f"[capture_showcase_media] Verified {out_file.name} (stddev={stddev:.2f})")

    return expected_outputs


def main() -> int:
    """CLI entrypoint for showcase media generation."""
    parser = argparse.ArgumentParser(description="Capture BodyFPS 1280x720 showcase media into doc/media/.")
    parser.add_argument(
        "--repo-root",
        type=Path,
        default=Path(__file__).resolve().parents[2],
        help="Repository root directory.",
    )
    parser.add_argument(
        "--media-dir",
        type=Path,
        default=Path("doc/media"),
        help="Destination directory for showcase PNGs and animated WebP.",
    )
    args = parser.parse_args()

    media_dir = args.media_dir if args.media_dir.is_absolute() else (args.repo_root / args.media_dir)
    capture_showcase_media(repo_root=args.repo_root, media_dir=media_dir)
    return 0


if __name__ == "__main__":
    sys.exit(main())
