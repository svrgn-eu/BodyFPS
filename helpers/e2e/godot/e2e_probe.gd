extends SceneTree

var _out_dir: String = ""
var _mode: String = "full"
var _scene_root: Node = null
var _player: CharacterBody3D = null
var _camera: Camera3D = null
var _skeleton: Skeleton3D = null
var _anim_player: AnimationPlayer = null

var _step: int = 0
var _busy: bool = false
var _started: bool = false
var _done: bool = false

var _report: Dictionary = {}
var _held_actions: Dictionary = {}
var _yaw_per_px: float = -0.0025
var _pitch_per_px: float = -0.0025
var _room_bounds: Dictionary = {}
var _blocks: Array[Dictionary] = []
var _walls: Array[Dictionary] = []
var _target_block: Dictionary = {}
var _target_wall: Dictionary = {}
var _player_radius: float = 0.30


func _initialize() -> void:
	var user_args: PackedStringArray = OS.get_cmdline_user_args()
	if user_args.size() >= 1:
		_out_dir = user_args[0]
	if user_args.size() >= 3 and user_args[1] == "--mode":
		_mode = user_args[2]

	if _out_dir.is_empty():
		_out_dir = OS.get_user_data_dir()

	DirAccess.make_dir_recursive_absolute(_out_dir)
	var render_dir: String = _out_dir.path_join("renders").path_join("godot")
	DirAccess.make_dir_recursive_absolute(render_dir)

	var main_scene_path: String = str(ProjectSettings.get_setting("application/run/main_scene", ""))
	_report["main_scene_path"] = main_scene_path
	_report["display_driver"] = DisplayServer.get_name()
	_report["mode"] = _mode

	if main_scene_path.is_empty() or not ResourceLoader.exists(main_scene_path):
		_report["fatal_error"] = "Main scene missing or invalid: " + main_scene_path
		_write_report_and_quit(2)
		return

	var packed: Resource = ResourceLoader.load(main_scene_path)
	if packed == null or not (packed is PackedScene):
		_report["fatal_error"] = "Failed to load PackedScene: " + main_scene_path
		_write_report_and_quit(3)
		return

	var packed_scene: PackedScene = packed as PackedScene
	var inst: Node = packed_scene.instantiate()
	if inst == null:
		_report["fatal_error"] = "Failed to instantiate main scene"
		_write_report_and_quit(4)
		return

	_scene_root = inst
	root.add_child(_scene_root)
	_started = true


func _physics_process(_delta: float) -> bool:
	if _done or not _started or _busy:
		return false

	_step += 1

	# Wait 3 ticks so _Ready() and transforms inside SceneTree are fully initialized
	if _step < 3:
		return false

	if _step == 3:
		_discover_nodes()
		_inspect_static_structure()
		_inspect_materials_and_head()
		_inspect_glb_asset()
		if _player == null or _camera == null:
			_report["fatal_error"] = "Missing CharacterBody3D or Camera3D in main scene"
			_write_report_and_quit(5)
			return true
		if _mode == "headless_only":
			_write_report_and_quit(0)
			return true
		if _mode == "e2e_overlay_check":
			_write_e2e_overlay_check_and_quit()
			return true
		_busy = true
		_run_full_probe()
		return false

	return false


func _discover_nodes() -> void:
	var bodies: Array[Node] = _scene_root.find_children("*", "CharacterBody3D", true, false)
	if not bodies.is_empty():
		_player = bodies[0] as CharacterBody3D

	var search_root: Node = _player if _player != null else _scene_root
	var cams: Array[Node] = search_root.find_children("*", "Camera3D", true, false)
	if cams.is_empty():
		cams = _scene_root.find_children("*", "Camera3D", true, false)
	if not cams.is_empty():
		_camera = cams[0] as Camera3D

	var skels: Array[Node] = search_root.find_children("*", "Skeleton3D", true, false)
	if skels.is_empty():
		skels = _scene_root.find_children("*", "Skeleton3D", true, false)
	if not skels.is_empty():
		_skeleton = skels[0] as Skeleton3D

	var anims: Array[Node] = search_root.find_children("*", "AnimationPlayer", true, false)
	if anims.is_empty():
		anims = _scene_root.find_children("*", "AnimationPlayer", true, false)
	if not anims.is_empty():
		_anim_player = anims[0] as AnimationPlayer

	var required_actions: Array[String] = [
		"game_move_forward",
		"game_move_back",
		"game_move_left",
		"game_move_right",
		"game_jump",
		"game_crouch",
		"game_sprint",
		"ui_pause_menu_toggle",
		"ui_showcase_help_toggle",
		"ui_showcase_telemetry_toggle",
		"ui_fullscreen_toggle",
	]
	var action_map: Dictionary = {}
	for act: String in required_actions:
		action_map[act] = InputMap.has_action(StringName(act))

	var anim_list: Array[String] = []
	var anim_track_counts: Dictionary = {}
	var anim_lengths: Dictionary = {}
	if _anim_player != null:
		for a_name: StringName in _anim_player.get_animation_list():
			var s_name: String = str(a_name)
			anim_list.append(s_name)
			var anim_res: Animation = _anim_player.get_animation(a_name)
			if anim_res != null:
				anim_track_counts[s_name] = anim_res.get_track_count()
				anim_lengths[s_name] = anim_res.length

	_player_radius = _get_player_capsule_radius()

	var skel_bone_names: Array[String] = []
	var skel_bone_parents: Dictionary = {}
	if _skeleton != null:
		var b_cnt: int = _skeleton.get_bone_count()
		for bi: int in range(b_cnt):
			var b_name: String = str(_skeleton.get_bone_name(bi))
			skel_bone_names.append(b_name)
			var p_idx: int = _skeleton.get_bone_parent(bi)
			if p_idx >= 0:
				skel_bone_parents[b_name] = str(_skeleton.get_bone_name(p_idx))
			else:
				skel_bone_parents[b_name] = null

	var model_scale_arr: Array[float] = [1.0, 1.0, 1.0]
	var model_root: Node3D = null
	if _skeleton != null:
		var cur: Node = _skeleton
		while cur != null and cur != _player:
			if cur is Node3D and str(cur.name).begins_with("Mdl"):
				model_root = cur as Node3D
				break
			cur = cur.get_parent()
		if model_root == null and _skeleton.get_parent() is Node3D and _skeleton.get_parent() != _player:
			model_root = _skeleton.get_parent() as Node3D
	if model_root != null:
		model_scale_arr = [model_root.scale.x, model_root.scale.y, model_root.scale.z]

	var body_aabb_height: float = -1.0
	var body_aabb_min_y: float = 0.0
	if _player != null:
		var p_meshes: Array[Node] = _player.find_children("*", "MeshInstance3D", true, false)
		var has_pts: bool = false
		var min_my: float = 1e9
		var max_my: float = -1e9
		var player_y: float = _player.global_position.y
		for pm_node: Node in p_meshes:
			var pmi: MeshInstance3D = pm_node as MeshInstance3D
			if pmi == null or pmi.mesh == null:
				continue
			var local_aabb: AABB = pmi.get_aabb()
			for ci: int in range(8):
				var corner: Vector3 = pmi.global_transform * local_aabb.get_endpoint(ci)
				min_my = min(min_my, corner.y)
				max_my = max(max_my, corner.y)
				has_pts = true
		if has_pts:
			body_aabb_height = max_my - min_my
			body_aabb_min_y = min_my - player_y

	_report["nodes"] = {
		"has_player": _player != null,
		"player_name": _player.name if _player != null else "",
		"player_capsule_radius": _player_radius,
		"has_camera": _camera != null,
		"camera_name": _camera.name if _camera != null else "",
		"camera_near": _camera.near if _camera != null else -1.0,
		"camera_eye_height": (_camera.global_position.y - _player.global_position.y) if (_player != null and _camera != null) else -1.0,
		"has_skeleton": _skeleton != null,
		"skeleton_bone_count": _skeleton.get_bone_count() if _skeleton != null else 0,
		"bone_names": skel_bone_names,
		"bone_parents": skel_bone_parents,
		"model_scale": model_scale_arr,
		"body_aabb_height": body_aabb_height,
		"body_aabb_min_y": body_aabb_min_y,
		"has_anim_player": _anim_player != null,
		"animations": anim_list,
		"animation_track_counts": anim_track_counts,
		"animation_lengths": anim_lengths,
		"initial_anim": str(_anim_player.current_animation) if _anim_player != null else "",
		"initial_mouse_mode": int(Input.mouse_mode),
		"input_actions": action_map,
	}


func _inspect_static_structure() -> void:
	var static_bodies: Array[Node] = _scene_root.find_children("*", "StaticBody3D", true, false)
	var floors: Array[Dictionary] = []
	_walls.clear()
	_blocks.clear()

	for sb_node: Node in static_bodies:
		var sb: StaticBody3D = sb_node as StaticBody3D
		if sb == null:
			continue
		var vis_mesh: bool = false
		var sb_meshes: Array[Node] = sb.find_children("*", "MeshInstance3D", true, false)
		for m_node: Node in sb_meshes:
			var sb_mi: MeshInstance3D = m_node as MeshInstance3D
			if sb_mi != null and sb_mi.mesh != null and sb_mi.is_visible_in_tree():
				vis_mesh = true
				break
		var shapes: Array[Node] = sb.find_children("*", "CollisionShape3D", true, false)
		for sh_node: Node in shapes:
			var cs: CollisionShape3D = sh_node as CollisionShape3D
			if cs == null or cs.shape == null:
				continue
			var pos: Vector3 = cs.global_position
			var size: Vector3 = Vector3.ZERO
			if cs.shape is BoxShape3D:
				var box: BoxShape3D = cs.shape as BoxShape3D
				var b: Basis = cs.global_transform.basis
				var half: Vector3 = box.size * 0.5
				var world_half: Vector3 = Vector3(
					abs(b.x.x) * half.x + abs(b.y.x) * half.y + abs(b.z.x) * half.z,
					abs(b.x.y) * half.x + abs(b.y.y) * half.y + abs(b.z.y) * half.z,
					abs(b.x.z) * half.x + abs(b.y.z) * half.y + abs(b.z.z) * half.z
				)
				size = world_half * 2.0
			elif cs.shape is WorldBoundaryShape3D:
				size = Vector3(40.0, 0.2, 40.0)
			else:
				continue

			var display_name: String = str(sb.name)
			if display_name == "StaticBody3D" and sb.get_parent() != null:
				display_name = str(sb.get_parent().name) + "/" + display_name

			var entry: Dictionary = {
				"name": display_name,
				"instance_id": sb.get_instance_id(),
				"has_visible_mesh": vis_mesh,
				"cx": pos.x,
				"cy": pos.y,
				"cz": pos.z,
				"sx": size.x,
				"sy": size.y,
				"sz": size.z,
				"min_x": pos.x - size.x * 0.5,
				"max_x": pos.x + size.x * 0.5,
				"min_y": pos.y - size.y * 0.5,
				"max_y": pos.y + size.y * 0.5,
				"min_z": pos.z - size.z * 0.5,
				"max_z": pos.z + size.z * 0.5,
			}

			if size.x >= 8.0 and size.z >= 8.0 and size.y <= 2.5:
				floors.append(entry)
			elif size.y >= 2.0 and max(size.x, size.z) >= 8.0 and min(size.x, size.z) <= 2.5:
				_walls.append(entry)
			else:
				_blocks.append(entry)

	# Derive room inner bounds from walls or floor
	var min_rx: float = -10.0
	var max_rx: float = 10.0
	var min_rz: float = -10.0
	var max_rz: float = 10.0
	if not floors.is_empty():
		var fl: Dictionary = floors[0]
		min_rx = float(fl["min_x"])
		max_rx = float(fl["max_x"])
		min_rz = float(fl["min_z"])
		max_rz = float(fl["max_z"])

	_room_bounds = {
		"min_x": min_rx,
		"max_x": max_rx,
		"min_z": min_rz,
		"max_z": max_rz,
	}

	var visible_floor_count: int = 0
	for fl_e: Dictionary in floors:
		if bool(fl_e.get("has_visible_mesh", false)):
			visible_floor_count += 1
	var visible_wall_count: int = 0
	var has_wall_pos_x: bool = false
	var has_wall_neg_x: bool = false
	var has_wall_pos_z: bool = false
	var has_wall_neg_z: bool = false
	var wall_inner_pos_x: float = max_rx
	var wall_inner_neg_x: float = min_rx
	var wall_inner_pos_z: float = max_rz
	var wall_inner_neg_z: float = min_rz
	var mid_x: float = 0.5 * (min_rx + max_rx)
	var mid_z: float = 0.5 * (min_rz + max_rz)
	for wl_e: Dictionary in _walls:
		if bool(wl_e.get("has_visible_mesh", false)):
			visible_wall_count += 1
		var wcx: float = float(wl_e["cx"])
		var wcz: float = float(wl_e["cz"])
		var wsx: float = float(wl_e["sx"])
		var wsz: float = float(wl_e["sz"])
		if wsz > wsx:
			if wcx > mid_x + 2.0:
				has_wall_pos_x = true
				wall_inner_pos_x = min(wall_inner_pos_x, float(wl_e["min_x"]))
			elif wcx < mid_x - 2.0:
				has_wall_neg_x = true
				wall_inner_neg_x = max(wall_inner_neg_x, float(wl_e["max_x"]))
		elif wsx > wsz:
			if wcz > mid_z + 2.0:
				has_wall_pos_z = true
				wall_inner_pos_z = min(wall_inner_pos_z, float(wl_e["min_z"]))
			elif wcz < mid_z - 2.0:
				has_wall_neg_z = true
				wall_inner_neg_z = max(wall_inner_neg_z, float(wl_e["max_z"]))
	var visible_block_count: int = 0
	for bl_e: Dictionary in _blocks:
		if bool(bl_e.get("has_visible_mesh", false)):
			visible_block_count += 1
	var perimeter_4_sides_ok: bool = has_wall_pos_x and has_wall_neg_x and has_wall_pos_z and has_wall_neg_z
	if perimeter_4_sides_ok:
		_room_bounds = {
			"min_x": wall_inner_neg_x,
			"max_x": wall_inner_pos_x,
			"min_z": wall_inner_neg_z,
			"max_z": wall_inner_pos_z,
		}

	_report["environment"] = {
		"floor_count": floors.size(),
		"wall_count": _walls.size(),
		"block_count": _blocks.size(),
		"visible_floor_count": visible_floor_count,
		"visible_wall_count": visible_wall_count,
		"visible_block_count": visible_block_count,
		"perimeter_4_sides_ok": perimeter_4_sides_ok,
		"floors": floors,
		"walls": _walls,
		"blocks": _blocks,
		"room_bounds": _room_bounds,
	}


func _check_material_textures(mat: Material, owner_name: String, out_violations: Array[Dictionary]) -> void:
	if mat == null:
		return
	if mat is BaseMaterial3D:
		var bmat: BaseMaterial3D = mat as BaseMaterial3D
		var slots: Array[int] = [
			BaseMaterial3D.TEXTURE_ALBEDO,
			BaseMaterial3D.TEXTURE_METALLIC,
			BaseMaterial3D.TEXTURE_ROUGHNESS,
			BaseMaterial3D.TEXTURE_EMISSION,
			BaseMaterial3D.TEXTURE_NORMAL,
			BaseMaterial3D.TEXTURE_RIM,
			BaseMaterial3D.TEXTURE_CLEARCOAT,
			BaseMaterial3D.TEXTURE_FLOWMAP,
			BaseMaterial3D.TEXTURE_AMBIENT_OCCLUSION,
			BaseMaterial3D.TEXTURE_HEIGHTMAP,
			BaseMaterial3D.TEXTURE_SUBSURFACE_SCATTERING,
			BaseMaterial3D.TEXTURE_SUBSURFACE_TRANSMITTANCE,
			BaseMaterial3D.TEXTURE_BACKLIGHT,
			BaseMaterial3D.TEXTURE_REFRACTION,
			BaseMaterial3D.TEXTURE_DETAIL_MASK,
			BaseMaterial3D.TEXTURE_DETAIL_ALBEDO,
			BaseMaterial3D.TEXTURE_DETAIL_NORMAL,
		]
		for extra_slot: int in range(BaseMaterial3D.TEXTURE_MAX):
			if not slots.has(extra_slot):
				slots.append(extra_slot)
		for slot_idx: int in slots:
			var tex: Texture2D = bmat.get_texture(slot_idx)
			if tex != null:
				out_violations.append({
					"node": owner_name,
					"material": str(bmat.resource_name),
					"slot": slot_idx,
					"texture": str(tex.resource_path),
				})
	elif mat is ShaderMaterial:
		var smat: ShaderMaterial = mat as ShaderMaterial
		var shader_path: String = str(smat.shader.resource_path) if smat.shader != null else ""
		var found_tex: bool = false
		if smat.shader != null:
			var plist: Array = RenderingServer.get_shader_parameter_list(smat.shader.get_rid())
			for p_entry in plist:
				if p_entry is Dictionary:
					var pname: String = str((p_entry as Dictionary).get("name", ""))
					if not pname.is_empty():
						var pval: Variant = smat.get_shader_parameter(StringName(pname))
						if pval is Texture:
							found_tex = true
							out_violations.append({
								"node": owner_name,
								"material": "ShaderMaterial:" + str(smat.resource_name),
								"slot": pname,
								"texture": str((pval as Texture).resource_path),
							})
		if not found_tex:
			out_violations.append({
				"node": owner_name,
				"material": "ShaderMaterial:" + str(smat.resource_name),
				"slot": "shader",
				"texture": shader_path,
			})
	elif mat is PanoramaSkyMaterial:
		var psky: PanoramaSkyMaterial = mat as PanoramaSkyMaterial
		if psky.panorama != null:
			out_violations.append({
				"node": owner_name,
				"material": "PanoramaSkyMaterial",
				"slot": "panorama",
				"texture": str(psky.panorama.resource_path),
			})
	elif mat is ProceduralSkyMaterial:
		var prsky: ProceduralSkyMaterial = mat as ProceduralSkyMaterial
		if prsky.sky_cover != null:
			out_violations.append({
				"node": owner_name,
				"material": "ProceduralSkyMaterial",
				"slot": "sky_cover",
				"texture": str(prsky.sky_cover.resource_path),
			})


func _inspect_materials_and_head() -> void:
	var tex_violations: Array[Dictionary] = []
	var meshes: Array[Node] = _scene_root.find_children("*", "MeshInstance3D", true, false)
	var head_nodes_found: Array[Dictionary] = []
	var body_nodes_found: Array[Dictionary] = []

	for m_node: Node in meshes:
		var mi: MeshInstance3D = m_node as MeshInstance3D
		if mi == null:
			continue

		if mi.material_override != null:
			_check_material_textures(mi.material_override, str(mi.name), tex_violations)
		if mi.material_overlay != null:
			_check_material_textures(mi.material_overlay, str(mi.name) + ":overlay", tex_violations)
		if mi.mesh != null:
			var surf_count: int = mi.mesh.get_surface_count()
			for s_idx: int in range(surf_count):
				var surf_mat: Material = mi.get_active_material(s_idx)
				_check_material_textures(surf_mat, str(mi.name) + ":surf" + str(s_idx), tex_violations)

		if _player != null and _player.is_ancestor_of(mi) and str(mi.name).to_lower().contains("head"):
			var vis_in_tree_head: bool = mi.is_visible_in_tree()
			var is_shadows_only: bool = (mi.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY)
			var culled_from_cam: bool = false
			if _camera != null:
				culled_from_cam = ((mi.layers & _camera.cull_mask) == 0)
			head_nodes_found.append({
				"name": str(mi.name),
				"visible_in_tree": vis_in_tree_head,
				"cast_shadow": int(mi.cast_shadow),
				"layers": int(mi.layers),
				"shadows_only": is_shadows_only,
				"culled_from_camera": culled_from_cam,
			})
		elif _player != null and _player.is_ancestor_of(mi):
			var vis_in_tree: bool = mi.is_visible_in_tree()
			var not_shadows_only: bool = (mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY)
			var cam_layer_match: bool = false
			if _camera != null:
				cam_layer_match = ((mi.layers & _camera.cull_mask) != 0)
			body_nodes_found.append({
				"name": str(mi.name),
				"visible_in_tree": vis_in_tree,
				"cast_shadow": int(mi.cast_shadow),
				"layers": int(mi.layers),
				"not_shadows_only": not_shadows_only,
				"camera_layer_match": cam_layer_match,
			})

	var head_hidden_ok: bool = not head_nodes_found.is_empty()
	for hn: Dictionary in head_nodes_found:
		if not ((bool(hn["shadows_only"]) and bool(hn["visible_in_tree"])) or bool(hn["culled_from_camera"])):
			head_hidden_ok = false
			break

	var body_visible_ok: bool = not body_nodes_found.is_empty()
	for bn: Dictionary in body_nodes_found:
		if not (bool(bn["visible_in_tree"]) and bool(bn["not_shadows_only"]) and bool(bn["camera_layer_match"])):
			body_visible_ok = false
			break

	var csgs: Array[Node] = _scene_root.find_children("*", "CSGShape3D", true, false)
	for c_node: Node in csgs:
		if c_node is CSGPrimitive3D:
			var cp: CSGPrimitive3D = c_node as CSGPrimitive3D
			_check_material_textures(cp.material, str(cp.name), tex_violations)

	var world_envs: Array[Node] = _scene_root.find_children("*", "WorldEnvironment", true, false)
	for we_node: Node in world_envs:
		var we: WorldEnvironment = we_node as WorldEnvironment
		if we != null and we.environment != null and we.environment.sky != null:
			var sky_mat: Material = we.environment.sky.sky_material
			if sky_mat != null:
				_check_material_textures(sky_mat, str(we.name) + ":sky", tex_violations)

	_report["rendering_audit"] = {
		"mesh_instance_count": meshes.size(),
		"texture_violations": tex_violations,
		"head_nodes": head_nodes_found,
		"head_hidden_ok": head_hidden_ok,
		"body_nodes": body_nodes_found,
		"body_visible_ok": body_visible_ok,
	}


func _inspect_glb_asset() -> void:
	var glb_path: String = "res://assets/models/MdlFemaleBase.glb"
	if not ResourceLoader.exists(glb_path):
		_report["glb_import"] = {"exists": false, "path": glb_path}
		return

	var res: Resource = ResourceLoader.load(glb_path)
	if res == null or not (res is PackedScene):
		_report["glb_import"] = {"exists": true, "loaded": false, "path": glb_path}
		return

	var ps: PackedScene = res as PackedScene
	var inst: Node = ps.instantiate()
	var skels: Array[Node] = inst.find_children("*", "Skeleton3D", true, false)
	var meshes: Array[Node] = inst.find_children("*", "MeshInstance3D", true, false)
	var anims: Array[Node] = inst.find_children("*", "AnimationPlayer", true, false)

	var bone_count: int = 0
	var bone_names: Array[String] = []
	if not skels.is_empty():
		var sk: Skeleton3D = skels[0] as Skeleton3D
		bone_count = sk.get_bone_count()
		for i: int in range(bone_count):
			bone_names.append(str(sk.get_bone_name(i)))

	var anim_names: Array[String] = []
	var glb_anim_tracks: Dictionary = {}
	var glb_anim_lengths: Dictionary = {}
	if not anims.is_empty():
		var ap: AnimationPlayer = anims[0] as AnimationPlayer
		for an: StringName in ap.get_animation_list():
			var sn: String = str(an)
			anim_names.append(sn)
			var a_res: Animation = ap.get_animation(an)
			if a_res != null:
				glb_anim_tracks[sn] = a_res.get_track_count()
				glb_anim_lengths[sn] = a_res.length

	inst.free()
	_report["glb_import"] = {
		"exists": true,
		"loaded": true,
		"path": glb_path,
		"skeleton_count": skels.size(),
		"mesh_count": meshes.size(),
		"bone_count": bone_count,
		"bone_names": bone_names,
		"animations": anim_names,
		"animation_track_counts": glb_anim_tracks,
		"animation_lengths": glb_anim_lengths,
	}


func _get_cam_yaw() -> float:
	var fwd: Vector3 = -_camera.global_transform.basis.z
	return atan2(-fwd.x, -fwd.z)


func _get_cam_pitch() -> float:
	var fwd: Vector3 = -_camera.global_transform.basis.z
	return asin(clamp(fwd.y, -1.0, 1.0))


func _wrap_angle(a: float) -> float:
	var res: float = fmod(a + PI, TAU)
	if res < 0.0:
		res += TAU
	return res - PI


func _inject_action(action_name: String, pressed: bool) -> void:
	var ev: InputEventAction = InputEventAction.new()
	ev.action = StringName(action_name)
	ev.pressed = pressed
	ev.strength = 1.0 if pressed else 0.0
	Input.parse_input_event(ev)
	_held_actions[action_name] = pressed


func _release_all_actions() -> void:
	for k: String in _held_actions.keys():
		if bool(_held_actions[k]):
			_inject_action(k, false)


func _inject_mouse_motion(dx: float, dy: float) -> void:
	var ev: InputEventMouseMotion = InputEventMouseMotion.new()
	ev.relative = Vector2(dx, dy)
	ev.velocity = Vector2(dx * 60.0, dy * 60.0)
	Input.parse_input_event(ev)
	Input.flush_buffered_events()


func _wait_physics_ticks(count: int) -> void:
	for _i: int in range(count):
		await physics_frame


func _capture_png(filename: String) -> String:
	var out_path: String = _out_dir.path_join("renders").path_join("godot").path_join(filename)
	if DisplayServer.get_name() == "headless":
		return ""
	await process_frame
	await RenderingServer.frame_post_draw
	var img: Image = root.get_texture().get_image()
	if img != null:
		img.save_png(out_path)
	return out_path


func _steer_yaw_toward(target_yaw: float) -> void:
	if abs(_yaw_per_px) < 1e-7:
		return
	for _iter: int in range(8):
		var err: float = _wrap_angle(target_yaw - _get_cam_yaw())
		if abs(err) < 0.02:
			break
		var dx: float = clamp(err / _yaw_per_px, -600.0, 600.0)
		_inject_mouse_motion(dx, 0.0)
		await _wait_physics_ticks(2)


func _steer_pitch_toward(target_pitch: float) -> void:
	if abs(_pitch_per_px) < 1e-7:
		return
	for _iter: int in range(10):
		var err: float = target_pitch - _get_cam_pitch()
		if abs(err) < 0.02:
			break
		var dy: float = clamp(err / _pitch_per_px, -600.0, 600.0)
		_inject_mouse_motion(0.0, dy)
		await _wait_physics_ticks(2)


func _walk_toward_xz(target_xz: Vector2, max_ticks: int = 240, stop_dist: float = 0.22) -> bool:
	var cur_2d: Vector2 = Vector2(_player.global_position.x, _player.global_position.z)
	if cur_2d.distance_to(target_xz) <= stop_dist:
		return true
	var init_to: Vector2 = target_xz - cur_2d
	await _steer_yaw_toward(atan2(-init_to.x, -init_to.y))
	_inject_action("game_move_forward", true)
	var reached: bool = false
	for _t: int in range(max_ticks):
		var now_2d: Vector2 = Vector2(_player.global_position.x, _player.global_position.z)
		var rem: Vector2 = target_xz - now_2d
		if rem.length() <= stop_dist:
			reached = true
			break
		if _t % 6 == 0 and abs(_yaw_per_px) > 1e-7:
			var des_yaw: float = atan2(-rem.x, -rem.y)
			var y_err: float = _wrap_angle(des_yaw - _get_cam_yaw())
			if abs(y_err) > 0.03:
				_inject_mouse_motion(clamp(y_err / _yaw_per_px, -300.0, 300.0), 0.0)
		await _wait_physics_ticks(1)
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(3)
	return reached || (Vector2(_player.global_position.x, _player.global_position.z).distance_to(target_xz) <= stop_dist + 0.10)


func _get_player_capsule_radius() -> float:
	var radius: float = 0.30
	if _player != null:
		var shapes: Array[Node] = _player.find_children("*", "CollisionShape3D", true, false)
		for sh_node: Node in shapes:
			var cs: CollisionShape3D = sh_node as CollisionShape3D
			if cs != null and cs.shape != null:
				if cs.shape is CapsuleShape3D:
					var cap: CapsuleShape3D = cs.shape as CapsuleShape3D
					var scale_xz: float = max(cs.global_transform.basis.x.length(), cs.global_transform.basis.z.length())
					radius = cap.radius * scale_xz
					break
				elif cs.shape is CylinderShape3D:
					var cyl: CylinderShape3D = cs.shape as CylinderShape3D
					var scale_xz_c: float = max(cs.global_transform.basis.x.length(), cs.global_transform.basis.z.length())
					radius = cyl.radius * scale_xz_c
					break
	return radius


func _get_player_capsule_height() -> float:
	var height: float = -1.0
	if _player != null:
		var shapes: Array[Node] = _player.find_children("*", "CollisionShape3D", true, false)
		for sh_node: Node in shapes:
			var cs: CollisionShape3D = sh_node as CollisionShape3D
			if cs != null and cs.shape is CapsuleShape3D:
				var cap: CapsuleShape3D = cs.shape as CapsuleShape3D
				height = cap.height * cs.global_transform.basis.y.length()
				break
	return height


func _refresh_player_rig_refs() -> String:
	_skeleton = null
	_anim_player = null
	var active_model_name: String = ""
	if _player != null:
		for child_idx: int in range(_player.get_child_count()):
			var ch: Node = _player.get_child(child_idx)
			if not ch.is_queued_for_deletion() and str(ch.name).begins_with("Mdl"):
				active_model_name = str(ch.name)
				var skels: Array[Node] = ch.find_children("*", "Skeleton3D", true, false)
				if not skels.is_empty():
					_skeleton = skels[0] as Skeleton3D
				var anims: Array[Node] = ch.find_children("*", "AnimationPlayer", true, false)
				if not anims.is_empty():
					_anim_player = anims[0] as AnimationPlayer
				break
	return active_model_name


func _audit_active_player_rig() -> Dictionary:
	var head_ok: bool = false
	var body_ok: bool = false
	var tex_violations: Array[Dictionary] = []
	var head_count: int = 0
	var body_count: int = 0
	if _player != null:
		var p_meshes: Array[Node] = _player.find_children("*", "MeshInstance3D", true, false)
		head_ok = true
		body_ok = true
		for pm_node: Node in p_meshes:
			var mi: MeshInstance3D = pm_node as MeshInstance3D
			if mi == null or mi.is_queued_for_deletion():
				continue
			if mi.material_override != null:
				_check_material_textures(mi.material_override, str(mi.name), tex_violations)
			if mi.mesh != null:
				for s_idx: int in range(mi.mesh.get_surface_count()):
					var sm: Material = mi.get_active_material(s_idx)
					_check_material_textures(sm, str(mi.name) + ":surf" + str(s_idx), tex_violations)
			if str(mi.name).to_lower().contains("head"):
				head_count += 1
				var is_so: bool = (mi.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY)
				if not (is_so and mi.is_visible_in_tree()):
					head_ok = false
			else:
				body_count += 1
				var not_so: bool = (mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY)
				if not (not_so and mi.is_visible_in_tree()):
					body_ok = false
	if head_count == 0:
		head_ok = false
	if body_count == 0:
		body_ok = false
	return {
		"head_shadows_only_ok": head_ok,
		"body_visible_ok": body_ok,
		"head_count": head_count,
		"body_count": body_count,
		"texture_violation_count": tex_violations.size(),
		"bone_count": _skeleton.get_bone_count() if _skeleton != null else 0,
	}


func _xz_penetration_into_aabb(pos: Vector3, box: Dictionary) -> float:
	if box.is_empty():
		return 0.0
	var cap_h: float = _get_player_capsule_height()
	if cap_h <= 0.0:
		cap_h = 1.70
	var p_min_y: float = pos.y + 0.02
	var p_max_y: float = pos.y + cap_h - 0.02
	var b_min_y: float = float(box.get("min_y", 0.0))
	var b_max_y: float = float(box.get("max_y", 4.0))
	if p_max_y <= b_min_y or p_min_y >= b_max_y:
		return 0.0
	var radius: float = _player_radius
	var min_x: float = float(box["min_x"])
	var max_x: float = float(box["max_x"])
	var min_z: float = float(box["min_z"])
	var max_z: float = float(box["max_z"])
	var px: float = pos.x
	var pz: float = pos.z
	if px >= min_x and px <= max_x and pz >= min_z and pz <= max_z:
		var inside_depth: float = min(min(px - min_x, max_x - px), min(pz - min_z, max_z - pz))
		return radius + inside_depth
	var cx: float = clamp(px, min_x, max_x)
	var cz: float = clamp(pz, min_z, max_z)
	var dist: float = Vector2(px - cx, pz - cz).length()
	return max(0.0, radius - dist)


func _max_penetration_in_boxes(pos: Vector3, boxes: Array[Dictionary]) -> float:
	var max_pen: float = 0.0
	for b: Dictionary in boxes:
		max_pen = max(max_pen, _xz_penetration_into_aabb(pos, b))
	return max_pen


func _is_inside_room_xz(pos: Vector3) -> bool:
	var margin: float = _player_radius - 0.04
	var lo_x: float = float(_room_bounds["min_x"]) + margin
	var hi_x: float = float(_room_bounds["max_x"]) - margin
	var lo_z: float = float(_room_bounds["min_z"]) + margin
	var hi_z: float = float(_room_bounds["max_z"]) - margin
	return pos.x >= lo_x and pos.x <= hi_x and pos.z >= lo_z and pos.z <= hi_z


func _pick_nearest_block(from_pos: Vector3) -> Dictionary:
	var best: Dictionary = {}
	var best_dist: float = 1e9
	for blk: Dictionary in _blocks:
		if float(blk.get("min_y", 0.0)) > 0.15:
			continue
		var d: float = Vector2(float(blk["cx"]) - from_pos.x, float(blk["cz"]) - from_pos.z).length()
		if d < best_dist:
			best_dist = d
			best = blk
	return best


func _segment_hits_block_xz(p0: Vector2, p1: Vector2, blk: Dictionary, pad: float) -> bool:
	var min_x: float = float(blk["min_x"]) - pad
	var max_x: float = float(blk["max_x"]) + pad
	var min_z: float = float(blk["min_z"]) - pad
	var max_z: float = float(blk["max_z"]) + pad
	var d: Vector2 = p1 - p0
	var seg_len: float = d.length()
	if seg_len < 1e-4:
		return false
	var t_min: float = 0.0
	var t_max: float = 1.0

	if abs(d.x) < 1e-6:
		if p0.x < min_x or p0.x > max_x:
			return false
	else:
		var inv_x: float = 1.0 / d.x
		var t1: float = (min_x - p0.x) * inv_x
		var t2: float = (max_x - p0.x) * inv_x
		if t1 > t2:
			var tmp: float = t1
			t1 = t2
			t2 = tmp
		t_min = max(t_min, t1)
		t_max = min(t_max, t2)
		if t_min > t_max:
			return false

	if abs(d.y) < 1e-6:
		if p0.y < min_z or p0.y > max_z:
			return false
	else:
		var inv_z: float = 1.0 / d.y
		var t1z: float = (min_z - p0.y) * inv_z
		var t2z: float = (max_z - p0.y) * inv_z
		if t1z > t2z:
			var tmpz: float = t1z
			t1z = t2z
			t2z = tmpz
		t_min = max(t_min, t1z)
		t_max = min(t_max, t2z)
		if t_min > t_max:
			return false

	var blk_center: Vector2 = Vector2(float(blk["cx"]), float(blk["cz"]))
	var overlap_len: float = (t_max - t_min) * seg_len
	if t_min <= 0.0 and d.dot(blk_center - p0) <= 0.0 and overlap_len < 0.25:
		return false
	return overlap_len > 0.05


func _pick_wall_approach(from_pos: Vector3) -> Dictionary:
	var p0: Vector2 = Vector2(from_pos.x, from_pos.z)
	var best_clear: Dictionary = {}
	var best_clear_dist: float = 1e9
	var best_fallback: Dictionary = {}
	var best_fallback_dist: float = 1e9
	var fractions: Array[float] = [0.5, 0.35, 0.65, 0.22, 0.78, 0.12, 0.88]

	for wl: Dictionary in _walls:
		var sx: float = float(wl["sx"])
		var sz: float = float(wl["sz"])
		var min_x: float = float(wl["min_x"])
		var max_x: float = float(wl["max_x"])
		var min_z: float = float(wl["min_z"])
		var max_z: float = float(wl["max_z"])
		var cx: float = float(wl["cx"])
		var cz: float = float(wl["cz"])

		var candidates: Array[Vector2] = []
		if sx >= sz:
			var face_z: float = max_z if from_pos.z >= cz else min_z
			var margin_x: float = min(1.5, sx * 0.2)
			var lo_x: float = min_x + margin_x
			var hi_x: float = max_x - margin_x
			if lo_x > hi_x:
				lo_x = min_x
				hi_x = max_x
			candidates.append(Vector2(clamp(from_pos.x, lo_x, hi_x), face_z))
			for frac: float in fractions:
				candidates.append(Vector2(lerp(lo_x, hi_x, frac), face_z))
		else:
			var face_x: float = max_x if from_pos.x >= cx else min_x
			var margin_z: float = min(1.5, sz * 0.2)
			var lo_z: float = min_z + margin_z
			var hi_z: float = max_z - margin_z
			if lo_z > hi_z:
				lo_z = min_z
				hi_z = max_z
			candidates.append(Vector2(face_x, clamp(from_pos.z, lo_z, hi_z)))
			for frac: float in fractions:
				candidates.append(Vector2(face_x, lerp(lo_z, hi_z, frac)))

		for cand: Vector2 in candidates:
			var d: float = p0.distance_to(cand)
			if d < best_fallback_dist:
				best_fallback_dist = d
				best_fallback = {"wall": wl, "aim": Vector3(cand.x, from_pos.y, cand.y)}
			var blocked: bool = false
			for blk: Dictionary in _blocks:
				if _segment_hits_block_xz(p0, cand, blk, 0.45):
					blocked = true
					break
			if not blocked and d < best_clear_dist:
				best_clear_dist = d
				best_clear = {"wall": wl, "aim": Vector3(cand.x, from_pos.y, cand.y)}

	if not best_clear.is_empty():
		return best_clear
	return best_fallback


func _run_full_probe() -> void:
	var sim: Dictionary = {}
	var captures: Dictionary = {}

	# Phase 0: Settle Idle and capture eye_level_straight.png
	await _wait_physics_ticks(5)
	var start_pos: Vector3 = _player.global_position
	var start_yaw: float = _get_cam_yaw()
	var start_pitch: float = _get_cam_pitch()
	sim["start_pos"] = [start_pos.x, start_pos.y, start_pos.z]
	sim["start_yaw_rad"] = start_yaw
	sim["start_pitch_rad"] = start_pitch
	sim["idle_anim_at_start"] = str(_anim_player.current_animation) if _anim_player != null else ""

	captures["eye_level_straight.png"] = await _capture_png("eye_level_straight.png")

	# Phase 1: Zero-input stability for 1.0s (60 ticks)
	await _wait_physics_ticks(60)
	var pos_after_idle: Vector3 = _player.global_position
	sim["zero_input_pos_drift"] = pos_after_idle.distance_to(start_pos)
	sim["zero_input_yaw_drift"] = abs(_wrap_angle(_get_cam_yaw() - start_yaw))
	sim["zero_input_pitch_drift"] = abs(_get_cam_pitch() - start_pitch)

	# Calibrate yaw and pitch mouse sensitivity opaque-box
	var yaw_before_cal: float = _get_cam_yaw()
	_inject_mouse_motion(300.0, 0.0)
	await _wait_physics_ticks(3)
	var yaw_delta_300: float = _wrap_angle(_get_cam_yaw() - yaw_before_cal)
	sim["yaw_delta_300px_deg"] = rad_to_deg(yaw_delta_300)
	if abs(yaw_delta_300) > 1e-4:
		_yaw_per_px = yaw_delta_300 / 300.0

	var pitch_before_cal: float = _get_cam_pitch()
	_inject_mouse_motion(0.0, 200.0)
	await _wait_physics_ticks(3)
	var pitch_delta_200: float = _get_cam_pitch() - pitch_before_cal
	sim["pitch_delta_200px_deg"] = rad_to_deg(pitch_delta_200)
	if abs(pitch_delta_200) > 1e-4:
		_pitch_per_px = pitch_delta_200 / 200.0

	# Restore neutral yaw/pitch
	await _steer_yaw_toward(start_yaw)
	await _steer_pitch_toward(0.0)

	# Phase 2: Look down -65 deg for look_down_body.png
	await _steer_pitch_toward(deg_to_rad(-65.0))
	sim["look_down_pitch_deg"] = rad_to_deg(_get_cam_pitch())
	captures["look_down_body.png"] = await _capture_png("look_down_body.png")

	# Phase 3: Walk forward while looking down -60 deg for walking_look_down.png
	await _steer_pitch_toward(deg_to_rad(-55.0))
	var walk_look_start: Vector3 = _player.global_position
	var walk_cam_fwd: Vector3 = -_camera.global_transform.basis.z
	var walk_cam_fwd_xz: Vector2 = Vector2(walk_cam_fwd.x, walk_cam_fwd.z).normalized()
	var walk_anim_pos_before: float = _anim_player.current_animation_position if _anim_player != null else 0.0
	var walk_anim_pos_mid: float = walk_anim_pos_before
	_inject_action("game_move_forward", true)
	var pitch_step_dy: float = (deg_to_rad(-5.0) / _pitch_per_px) / 10.0 if abs(_pitch_per_px) > 1e-7 else 2.0
	for _wt: int in range(35):
		if _wt < 10:
			_inject_mouse_motion(0.0, pitch_step_dy)
		await _wait_physics_ticks(1)
		if _wt == 15 and _anim_player != null:
			walk_anim_pos_mid = _anim_player.current_animation_position
	sim["walk_anim_during_move"] = str(_anim_player.current_animation) if _anim_player != null else ""
	sim["walk_anim_is_playing"] = _anim_player.is_playing() if _anim_player != null else false
	sim["walk_anim_pos_before"] = walk_anim_pos_before
	sim["walk_anim_pos_mid"] = walk_anim_pos_mid
	sim["walk_anim_pos_during"] = _anim_player.current_animation_position if _anim_player != null else 0.0
	sim["walk_look_down_pitch_deg"] = rad_to_deg(_get_cam_pitch())
	captures["walking_look_down.png"] = await _capture_png("walking_look_down.png")
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(5)
	var walk_vec: Vector3 = _player.global_position - walk_look_start
	var walk_horiz: Vector2 = Vector2(walk_vec.x, walk_vec.z)
	sim["walk_look_down_disp"] = walk_vec.length()
	sim["walk_look_down_horiz_disp"] = walk_horiz.length()
	sim["walk_look_down_dy"] = walk_vec.y
	sim["walk_look_down_forward_dot"] = walk_horiz.normalized().dot(walk_cam_fwd_xz) if walk_horiz.length() > 0.01 else 0.0
	await _wait_physics_ticks(6)
	sim["post_walk_idle_anim"] = str(_anim_player.current_animation) if _anim_player != null else ""

	# Restore pitch to 0
	await _steer_pitch_toward(0.0)

	# Phase 4: Opposing simultaneous inputs (W+S, A+D)
	var opp_fb_start: Vector3 = _player.global_position
	_inject_action("game_move_forward", true)
	_inject_action("game_move_back", true)
	await _wait_physics_ticks(20)
	_release_all_actions()
	await _wait_physics_ticks(3)
	sim["opposing_fb_disp"] = _player.global_position.distance_to(opp_fb_start)

	var opp_lr_start: Vector3 = _player.global_position
	_inject_action("game_move_left", true)
	_inject_action("game_move_right", true)
	await _wait_physics_ticks(20)
	_release_all_actions()
	await _wait_physics_ticks(3)
	sim["opposing_lr_disp"] = _player.global_position.distance_to(opp_lr_start)

	# Phase 5: Forward & Backward movement
	var cam_fwd_horiz: Vector3 = -_camera.global_transform.basis.z
	cam_fwd_horiz.y = 0.0
	cam_fwd_horiz = cam_fwd_horiz.normalized()
	var cam_right_horiz: Vector3 = _camera.global_transform.basis.x
	cam_right_horiz.y = 0.0
	cam_right_horiz = cam_right_horiz.normalized()

	var fwd_start: Vector3 = _player.global_position
	_inject_action("game_move_forward", true)
	await _wait_physics_ticks(35)
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(5)
	var fwd_vec: Vector3 = _player.global_position - fwd_start
	sim["forward_disp"] = Vector2(fwd_vec.x, fwd_vec.z).length()
	sim["forward_dot"] = Vector2(fwd_vec.x, fwd_vec.z).normalized().dot(Vector2(cam_fwd_horiz.x, cam_fwd_horiz.z)) if sim["forward_disp"] > 0.01 else 0.0

	var bwd_start: Vector3 = _player.global_position
	_inject_action("game_move_back", true)
	await _wait_physics_ticks(35)
	_inject_action("game_move_back", false)
	await _wait_physics_ticks(5)
	var bwd_vec: Vector3 = _player.global_position - bwd_start
	sim["backward_disp"] = Vector2(bwd_vec.x, bwd_vec.z).length()
	sim["backward_dot"] = Vector2(bwd_vec.x, bwd_vec.z).normalized().dot(Vector2(cam_fwd_horiz.x, cam_fwd_horiz.z)) if sim["backward_disp"] > 0.01 else 0.0

	# Phase 6: Left & Right Strafe
	var left_start: Vector3 = _player.global_position
	_inject_action("game_move_left", true)
	await _wait_physics_ticks(30)
	_inject_action("game_move_left", false)
	await _wait_physics_ticks(5)
	var left_vec: Vector3 = _player.global_position - left_start
	sim["left_disp"] = Vector2(left_vec.x, left_vec.z).length()
	sim["left_lateral_dot"] = Vector2(left_vec.x, left_vec.z).normalized().dot(Vector2(cam_right_horiz.x, cam_right_horiz.z)) if sim["left_disp"] > 0.01 else 0.0

	var right_start: Vector3 = _player.global_position
	_inject_action("game_move_right", true)
	await _wait_physics_ticks(30)
	_inject_action("game_move_right", false)
	await _wait_physics_ticks(5)
	var right_vec: Vector3 = _player.global_position - right_start
	sim["right_disp"] = Vector2(right_vec.x, right_vec.z).length()
	sim["right_lateral_dot"] = Vector2(right_vec.x, right_vec.z).normalized().dot(Vector2(cam_right_horiz.x, cam_right_horiz.z)) if sim["right_disp"] > 0.01 else 0.0

	# Phase 7: Extreme Pitch Clamping (+6000px & -12000px)
	for _i: int in range(6):
		_inject_mouse_motion(0.0, 1000.0)
		await _wait_physics_ticks(1)
	var pitch_pos_extreme_deg: float = rad_to_deg(_get_cam_pitch())

	for _i: int in range(12):
		_inject_mouse_motion(0.0, -1000.0)
		await _wait_physics_ticks(1)
	var pitch_neg_extreme_deg: float = rad_to_deg(_get_cam_pitch())

	sim["pitch_down_clamp_deg"] = pitch_pos_extreme_deg
	sim["pitch_up_clamp_deg"] = pitch_neg_extreme_deg
	sim["min_pitch_deg"] = pitch_pos_extreme_deg
	sim["max_pitch_deg"] = pitch_neg_extreme_deg
	await _steer_pitch_toward(0.0)

	# Phase 8: Simultaneous Strafe + Yaw (ensure clear open floor space away from BlockLowStep)
	if _player.global_position.z < 2.2:
		_inject_action("game_move_back", true)
		await _wait_physics_ticks(30)
		_inject_action("game_move_back", false)
		await _wait_physics_ticks(4)

	var sy_start_pos: Vector3 = _player.global_position
	var sy_start_yaw: float = _get_cam_yaw()
	var sy_path_len: float = 0.0
	var sy_prev: Vector3 = sy_start_pos
	var sy_col_count: int = 0
	var sy_p0: Vector2 = Vector2(sy_start_pos.x, sy_start_pos.z)
	var sy_p5: Vector2 = sy_p0
	var sy_p25: Vector2 = sy_p0
	_inject_action("game_move_left", true)
	for _i: int in range(30):
		_inject_mouse_motion(12.0, 0.0)
		await _wait_physics_ticks(1)
		var cur_p: Vector3 = _player.global_position
		sy_path_len += Vector2(cur_p.x - sy_prev.x, cur_p.z - sy_prev.z).length()
		sy_prev = cur_p
		var col_count_tick: int = _player.get_slide_collision_count()
		for ci: int in range(col_count_tick):
			var col_p8: KinematicCollision3D = _player.get_slide_collision(ci)
			if col_p8 != null and abs(col_p8.get_normal().y) < 0.7:
				sy_col_count += 1
		if _i == 4:
			sy_p5 = Vector2(cur_p.x, cur_p.z)
		elif _i == 24:
			sy_p25 = Vector2(cur_p.x, cur_p.z)
	var sy_p30: Vector2 = Vector2(_player.global_position.x, _player.global_position.z)
	_inject_action("game_move_left", false)
	await _wait_physics_ticks(4)
	var sy_signed_yaw: float = _wrap_angle(_get_cam_yaw() - sy_start_yaw)
	var end_cam_fwd: Vector3 = -_camera.global_transform.basis.z
	var end_player_fwd: Vector3 = -_player.global_transform.basis.z
	var end_cam_yaw: float = atan2(-end_cam_fwd.x, -end_cam_fwd.z)
	var end_player_yaw: float = atan2(-end_player_fwd.x, -end_player_fwd.z)
	var end_cam_right_xz: Vector2 = Vector2(_camera.global_transform.basis.x.x, _camera.global_transform.basis.x.z).normalized()
	var sy_init_vel: Vector2 = sy_p5 - sy_p0
	var sy_end_vel: Vector2 = sy_p30 - sy_p25
	var end_vel_dot_right: float = sy_end_vel.normalized().dot(end_cam_right_xz) if sy_end_vel.length() > 0.01 else 0.0
	var vel_turn_deg: float = 0.0
	if sy_init_vel.length() > 0.01 and sy_end_vel.length() > 0.01:
		var init_ang: float = atan2(-sy_init_vel.x, -sy_init_vel.y)
		var end_ang: float = atan2(-sy_end_vel.x, -sy_end_vel.y)
		vel_turn_deg = rad_to_deg(_wrap_angle(end_ang - init_ang))

	sim["strafe_yaw_total_yaw_deg"] = rad_to_deg(abs(sy_signed_yaw))
	sim["strafe_yaw_signed_deg"] = rad_to_deg(sy_signed_yaw)
	sim["strafe_yaw_path_len"] = sy_path_len
	sim["strafe_yaw_chord"] = (sy_p30 - sy_p0).length()
	sim["strafe_yaw_collision_count"] = sy_col_count
	sim["player_body_cam_yaw_diff_deg"] = rad_to_deg(_wrap_angle(end_player_yaw - end_cam_yaw))
	sim["end_vel_dot_end_right"] = end_vel_dot_right
	sim["strafe_yaw_vel_turn_deg"] = vel_turn_deg

	# Phase 9: ui_pause_menu_toggle Pause/Resume & Input Recovery
	var mm_before: int = int(Input.mouse_mode)
	_inject_action("ui_pause_menu_toggle", true)
	await _wait_physics_ticks(2)
	_inject_action("ui_pause_menu_toggle", false)
	await _wait_physics_ticks(3)
	var mm_paused: int = int(Input.mouse_mode)

	# Verify movement and mouse-look (both yaw and pitch) input are suppressed while paused
	var paused_pos_before: Vector3 = _player.global_position
	var paused_yaw_before: float = _get_cam_yaw()
	var paused_pitch_before: float = _get_cam_pitch()
	_inject_action("game_move_forward", true)
	_inject_mouse_motion(100.0, -80.0)
	await _wait_physics_ticks(10)
	var paused_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	await _wait_physics_ticks(2)
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(2)
	var paused_disp: float = _player.global_position.distance_to(paused_pos_before)
	var paused_yaw_deg: float = rad_to_deg(abs(_wrap_angle(_get_cam_yaw() - paused_yaw_before)))
	var paused_pitch_deg: float = rad_to_deg(abs(_get_cam_pitch() - paused_pitch_before))

	_inject_action("ui_pause_menu_toggle", true)
	await _wait_physics_ticks(2)
	_inject_action("ui_pause_menu_toggle", false)
	await _wait_physics_ticks(3)
	var mm_resumed: int = int(Input.mouse_mode)

	var pp_pos_before: Vector3 = _player.global_position
	var pp_yaw_before: float = _get_cam_yaw()
	var pp_pitch_before: float = _get_cam_pitch()
	_inject_action("game_move_forward", true)
	_inject_mouse_motion(120.0, -80.0)
	await _wait_physics_ticks(20)
	var post_pause_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(3)
	var pp_yaw_signed: float = rad_to_deg(_wrap_angle(_get_cam_yaw() - pp_yaw_before))
	var pp_pitch_signed: float = rad_to_deg(_get_cam_pitch() - pp_pitch_before)
	sim["mouse_mode_before"] = mm_before
	sim["mouse_mode_paused"] = mm_paused
	sim["mouse_mode_resumed"] = mm_resumed
	sim["paused_disp"] = paused_disp
	sim["paused_yaw_deg"] = paused_yaw_deg
	sim["paused_pitch_deg"] = paused_pitch_deg
	sim["paused_anim"] = paused_anim
	sim["post_pause_disp"] = _player.global_position.distance_to(pp_pos_before)
	sim["post_pause_yaw_deg"] = abs(pp_yaw_signed)
	sim["post_pause_yaw_signed_deg"] = pp_yaw_signed
	sim["post_pause_pitch_deg"] = pp_pitch_signed
	sim["post_pause_anim"] = post_pause_anim

	# Phase 10: Interior Block Collision + Corner Slide + facing_block.png
	_target_block = _pick_nearest_block(_player.global_position)
	var block_hit: bool = false
	var block_slide_count: int = 0
	var max_block_penetration: float = 0.0
	var block_corner_penetration: float = 0.0
	var max_wall_penetration: float = 0.0
	var stayed_inside_room: bool = _is_inside_room_xz(_player.global_position)

	var block_stopped_cleanly: bool = false
	var block_approach_disp: float = 0.0
	var block_approach_pitch_deg: float = 0.0

	if not _target_block.is_empty():
		var target_blk_id: int = int(_target_block.get("instance_id", 0))
		var to_blk: Vector2 = Vector2(
			float(_target_block["cx"]) - _player.global_position.x,
			float(_target_block["cz"]) - _player.global_position.z
		)
		var target_yaw_blk: float = atan2(-to_blk.x, -to_blk.y)
		await _steer_yaw_toward(target_yaw_blk)
		await _steer_pitch_toward(deg_to_rad(-20.0))

		var blk_approach_start: Vector3 = _player.global_position
		_inject_action("game_move_forward", true)
		var stall_ticks: int = 0
		var last_p: Vector3 = _player.global_position
		for _t: int in range(200):
			# Gently keep aiming at block center until contact
			if not block_hit and _t % 10 == 0:
				var cur_to: Vector2 = Vector2(
					float(_target_block["cx"]) - _player.global_position.x,
					float(_target_block["cz"]) - _player.global_position.z
				)
				if cur_to.length() > 0.3:
					var desired_y: float = atan2(-cur_to.x, -cur_to.y)
					var yerr: float = _wrap_angle(desired_y - _get_cam_yaw())
					if abs(yerr) > 0.05 and abs(_yaw_per_px) > 1e-7:
						_inject_mouse_motion(clamp(yerr / _yaw_per_px, -300.0, 300.0), 0.0)

			await _wait_physics_ticks(1)
			max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
			max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
			if not _is_inside_room_xz(_player.global_position):
				stayed_inside_room = false
			var sc: int = _player.get_slide_collision_count()
			if sc > 0:
				for ci: int in range(sc):
					var col: KinematicCollision3D = _player.get_slide_collision(ci)
					if col != null and col.get_collider_id() == target_blk_id:
						block_hit = true
						block_slide_count += 1
			if _player.global_position.distance_to(last_p) < 0.003:
				stall_ticks += 1
			else:
				stall_ticks = 0
			last_p = _player.global_position
			if block_hit and stall_ticks >= 6:
				block_stopped_cleanly = true
				break
		block_approach_pitch_deg = rad_to_deg(_get_cam_pitch())
		block_approach_disp = Vector2(_player.global_position.x - blk_approach_start.x, _player.global_position.z - blk_approach_start.z).length()
		captures["facing_block.png"] = await _capture_png("facing_block.png")

		# Corner diagonal slide against block
		_inject_action("game_move_right", true)
		for _t: int in range(45):
			await _wait_physics_ticks(1)
			block_corner_penetration = max(block_corner_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
			max_block_penetration = max(max_block_penetration, block_corner_penetration)
			max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
			if not _is_inside_room_xz(_player.global_position):
				stayed_inside_room = false
		_release_all_actions()
		await _wait_physics_ticks(4)

	sim["block_target_name"] = str(_target_block.get("name", ""))
	sim["block_hit"] = block_hit
	sim["block_stopped_cleanly"] = block_stopped_cleanly
	sim["block_approach_disp"] = block_approach_disp
	sim["block_approach_pitch_deg"] = block_approach_pitch_deg
	sim["block_slide_count"] = block_slide_count
	sim["block_penetration"] = max_block_penetration
	sim["block_corner_penetration"] = block_corner_penetration

	# Phase 11: Perimeter Wall Collision + Corner Slide + facing_wall.png
	await _steer_pitch_toward(0.0)
	var wall_plan: Dictionary = _pick_wall_approach(_player.global_position)
	_target_wall = wall_plan.get("wall", {})
	var wall_aim: Vector3 = wall_plan.get("aim", Vector3.ZERO)
	var wall_hit: bool = false
	var wall_slide_count: int = 0
	var wall_slide_disp: float = 0.0
	var wall_slide_tangent_disp: float = 0.0
	var wall_slide_contact_ticks: int = 0
	var wall_slide_yaw_deg: float = 0.0
	var facing_wall_pitch_deg: float = 0.0

	if not _target_wall.is_empty():
		var target_wall_id: int = int(_target_wall.get("instance_id", 0))
		var to_wl: Vector2 = Vector2(
			wall_aim.x - _player.global_position.x,
			wall_aim.z - _player.global_position.z
		)
		var target_yaw_wl: float = atan2(-to_wl.x, -to_wl.y)
		await _steer_yaw_toward(target_yaw_wl)

		_inject_action("game_move_forward", true)
		var stall_w: int = 0
		var last_pw: Vector3 = _player.global_position
		for _t: int in range(300):
			if not wall_hit and _t % 12 == 0:
				var cur_wl: Vector2 = Vector2(
					wall_aim.x - _player.global_position.x,
					wall_aim.z - _player.global_position.z
				)
				if cur_wl.length() > 0.6:
					var desired_yw: float = atan2(-cur_wl.x, -cur_wl.y)
					var yerrw: float = _wrap_angle(desired_yw - _get_cam_yaw())
					if abs(yerrw) > 0.05 and abs(_yaw_per_px) > 1e-7:
						_inject_mouse_motion(clamp(yerrw / _yaw_per_px, -300.0, 300.0), 0.0)
			await _wait_physics_ticks(1)
			max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
			max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
			var p_now: Vector3 = _player.global_position
			if not _is_inside_room_xz(p_now):
				stayed_inside_room = false
			var scw: int = _player.get_slide_collision_count()
			if scw > 0:
				for ci: int in range(scw):
					var colw: KinematicCollision3D = _player.get_slide_collision(ci)
					if colw != null and colw.get_collider_id() == target_wall_id:
						wall_hit = true
						wall_slide_count += 1
			if p_now.distance_to(last_pw) < 0.003:
				stall_w += 1
			else:
				stall_w = 0
			last_pw = p_now
			if wall_hit and stall_w >= 6:
				break

		await _steer_pitch_toward(deg_to_rad(-48.0))
		facing_wall_pitch_deg = rad_to_deg(_get_cam_pitch())
		captures["facing_wall.png"] = await _capture_png("facing_wall.png")
		await _steer_pitch_toward(0.0)

		# Corner-aware lateral slide along wall plane (away from nearer corner, with opposite-direction fallback)
		var p_slide: Vector3 = _player.global_position
		var desired_slide_dir: Vector2 = Vector2.ZERO
		var wall_tangent_axis: Vector2 = Vector2(1.0, 0.0)
		if float(_target_wall["sx"]) >= float(_target_wall["sz"]):
			var d_neg_x: float = p_slide.x - float(_target_wall["min_x"])
			var d_pos_x: float = float(_target_wall["max_x"]) - p_slide.x
			desired_slide_dir = Vector2(1.0, 0.0) if d_pos_x >= d_neg_x else Vector2(-1.0, 0.0)
			wall_tangent_axis = Vector2(1.0, 0.0)
		else:
			var d_neg_z: float = p_slide.z - float(_target_wall["min_z"])
			var d_pos_z: float = float(_target_wall["max_z"]) - p_slide.z
			desired_slide_dir = Vector2(0.0, 1.0) if d_pos_z >= d_neg_z else Vector2(0.0, -1.0)
			wall_tangent_axis = Vector2(0.0, 1.0)

		var cam_right_xz: Vector2 = Vector2(_camera.global_transform.basis.x.x, _camera.global_transform.basis.x.z).normalized()
		var primary_slide_action: String = "game_move_right" if cam_right_xz.dot(desired_slide_dir) >= 0.0 else "game_move_left"
		var fallback_slide_action: String = "game_move_left" if primary_slide_action == "game_move_right" else "game_move_right"
		var yaw_step_px: float = 2.0 if primary_slide_action == "game_move_right" else -2.0

		var slide_start: Vector3 = _player.global_position
		var slide_start_yaw: float = _get_cam_yaw()
		_inject_action("game_move_forward", true)
		_inject_action(primary_slide_action, true)
		for _t: int in range(60):
			_inject_mouse_motion(yaw_step_px, 0.0)
			await _wait_physics_ticks(1)
			max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
			max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
			if not _is_inside_room_xz(_player.global_position):
				stayed_inside_room = false
			var scs: int = _player.get_slide_collision_count()
			for ci: int in range(scs):
				var cols: KinematicCollision3D = _player.get_slide_collision(ci)
				if cols != null and cols.get_collider_id() == target_wall_id:
					wall_slide_contact_ticks += 1
					break
		_inject_action(primary_slide_action, false)
		wall_slide_disp = _player.global_position.distance_to(slide_start)
		wall_slide_tangent_disp = abs(Vector2(_player.global_position.x - slide_start.x, _player.global_position.z - slide_start.z).dot(wall_tangent_axis))
		wall_slide_yaw_deg = rad_to_deg(_wrap_angle(_get_cam_yaw() - slide_start_yaw))

		if wall_slide_disp < 0.25:
			var fb_start: Vector3 = _player.global_position
			var fb_start_yaw: float = _get_cam_yaw()
			var fb_contact_ticks: int = 0
			_inject_action(fallback_slide_action, true)
			for _t: int in range(60):
				_inject_mouse_motion(-yaw_step_px, 0.0)
				await _wait_physics_ticks(1)
				max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
				max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
				if not _is_inside_room_xz(_player.global_position):
					stayed_inside_room = false
				var scf: int = _player.get_slide_collision_count()
				for ci: int in range(scf):
					var colf: KinematicCollision3D = _player.get_slide_collision(ci)
					if colf != null and colf.get_collider_id() == target_wall_id:
						fb_contact_ticks += 1
						break
			_inject_action(fallback_slide_action, false)
			var fb_disp: float = _player.global_position.distance_to(fb_start)
			if fb_disp > wall_slide_disp:
				wall_slide_disp = fb_disp
				wall_slide_tangent_disp = abs(Vector2(_player.global_position.x - fb_start.x, _player.global_position.z - fb_start.z).dot(wall_tangent_axis))
				wall_slide_contact_ticks = fb_contact_ticks
				wall_slide_yaw_deg = rad_to_deg(_wrap_angle(_get_cam_yaw() - fb_start_yaw))

		_release_all_actions()
		await _wait_physics_ticks(3)

	var wall_settled_penetration: float = _max_penetration_in_boxes(_player.global_position, _walls)

	# Phase 12: Dedicated 2-Wall Room Corner Collision Probe
	var room_corner_hit: bool = false
	var room_corner_penetration: float = 0.0
	var corner_wall_ids: Dictionary = {}
	var chosen_corner: Vector2 = Vector2(float(_room_bounds["max_x"]), float(_room_bounds["min_z"]))
	if not _walls.is_empty():
		var wall_id_set: Dictionary = {}
		for wl_item: Dictionary in _walls:
			wall_id_set[int(wl_item.get("instance_id", 0))] = true

		var min_rx_b: float = float(_room_bounds["min_x"])
		var max_rx_b: float = float(_room_bounds["max_x"])
		var min_rz_b: float = float(_room_bounds["min_z"])
		var max_rz_b: float = float(_room_bounds["max_z"])
		var corners: Array[Vector2] = [
			Vector2(min_rx_b, min_rz_b),
			Vector2(max_rx_b, min_rz_b),
			Vector2(min_rx_b, max_rz_b),
			Vector2(max_rx_b, max_rz_b),
		]
		var p_cur_2d: Vector2 = Vector2(_player.global_position.x, _player.global_position.z)
		var best_c_dist: float = 1e9
		for c_cand: Vector2 in corners:
			var dc: float = p_cur_2d.distance_to(c_cand)
			if dc < best_c_dist:
				best_c_dist = dc
				chosen_corner = c_cand

		var room_mid: Vector2 = Vector2(0.5 * (min_rx_b + max_rx_b), 0.5 * (min_rz_b + max_rz_b))
		var outward_dir: Vector2 = (chosen_corner - room_mid).normalized()
		var corner_aim_xz: Vector2 = chosen_corner + outward_dir * 0.6

		var to_rc: Vector2 = corner_aim_xz - p_cur_2d
		var target_yaw_rc: float = atan2(-to_rc.x, -to_rc.y)
		await _steer_yaw_toward(target_yaw_rc)

		_inject_action("game_move_forward", true)
		var stall_rc: int = 0
		var last_prc: Vector3 = _player.global_position
		for _t: int in range(260):
			if _t % 12 == 0:
				var cur_rc: Vector2 = corner_aim_xz - Vector2(_player.global_position.x, _player.global_position.z)
				if cur_rc.length() > 0.25:
					var desired_yrc: float = atan2(-cur_rc.x, -cur_rc.y)
					var yerr_rc: float = _wrap_angle(desired_yrc - _get_cam_yaw())
					if abs(yerr_rc) > 0.05 and abs(_yaw_per_px) > 1e-7:
						_inject_mouse_motion(clamp(yerr_rc / _yaw_per_px, -300.0, 300.0), 0.0)
			await _wait_physics_ticks(1)
			var pen_w_rc: float = _max_penetration_in_boxes(_player.global_position, _walls)
			room_corner_penetration = max(room_corner_penetration, pen_w_rc)
			max_wall_penetration = max(max_wall_penetration, pen_w_rc)
			max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
			if not _is_inside_room_xz(_player.global_position):
				stayed_inside_room = false
			var scc: int = _player.get_slide_collision_count()
			for ci: int in range(scc):
				var colc: KinematicCollision3D = _player.get_slide_collision(ci)
				if colc != null and wall_id_set.has(colc.get_collider_id()):
					corner_wall_ids[colc.get_collider_id()] = true
			if _player.global_position.distance_to(last_prc) < 0.003:
				stall_rc += 1
			else:
				stall_rc = 0
			last_prc = _player.global_position
			var d_to_c: float = Vector2(_player.global_position.x, _player.global_position.z).distance_to(chosen_corner)
			if corner_wall_ids.size() >= 2 and d_to_c <= (_player_radius * 1.42 + 0.15) and stall_rc >= 6:
				break
		_inject_action("game_move_forward", false)

		# Ensure 45-degree diagonal press into the corner intersection so both perpendicular walls register
		var corner_diag_aim: Vector2 = chosen_corner + Vector2(sign(chosen_corner.x - room_mid.x), sign(chosen_corner.y - room_mid.y))
		var diag_vec: Vector2 = corner_diag_aim - Vector2(_player.global_position.x, _player.global_position.z)
		await _steer_yaw_toward(atan2(-diag_vec.x, -diag_vec.y))
		_inject_action("game_move_forward", true)
		for _t: int in range(15):
			await _wait_physics_ticks(1)
			var pen_w_diag: float = _max_penetration_in_boxes(_player.global_position, _walls)
			room_corner_penetration = max(room_corner_penetration, pen_w_diag)
			max_wall_penetration = max(max_wall_penetration, pen_w_diag)
			max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
			if not _is_inside_room_xz(_player.global_position):
				stayed_inside_room = false
			var scd: int = _player.get_slide_collision_count()
			for ci: int in range(scd):
				var cold: KinematicCollision3D = _player.get_slide_collision(ci)
				if cold != null and wall_id_set.has(cold.get_collider_id()):
					corner_wall_ids[cold.get_collider_id()] = true
		_release_all_actions()
		await _wait_physics_ticks(3)

		var final_corner_dist: float = Vector2(_player.global_position.x, _player.global_position.z).distance_to(chosen_corner)
		room_corner_hit = corner_wall_ids.size() >= 2 and final_corner_dist <= (_player_radius * 1.42 + 0.15)

	sim["block_penetration"] = max_block_penetration
	sim["wall_target_name"] = str(_target_wall.get("name", ""))
	sim["wall_hit"] = wall_hit
	sim["wall_slide_count"] = wall_slide_count
	sim["wall_penetration"] = max_wall_penetration
	sim["wall_settled_penetration"] = wall_settled_penetration
	sim["wall_slide_disp"] = wall_slide_disp
	sim["wall_slide_tangent_disp"] = wall_slide_tangent_disp
	sim["wall_slide_contact_ticks"] = wall_slide_contact_ticks
	sim["wall_slide_yaw_deg"] = wall_slide_yaw_deg
	sim["facing_wall_pitch_deg"] = facing_wall_pitch_deg
	sim["room_corner_hit"] = room_corner_hit
	sim["room_corner_penetration"] = room_corner_penetration
	sim["room_corner_wall_count"] = corner_wall_ids.size()
	sim["room_corner_target"] = [chosen_corner.x, chosen_corner.y]
	sim["stayed_inside_room"] = stayed_inside_room

	# Phase 13: ScrPauseMenu -> ScrCharacterSelect Live 3D Preview, Cancel Escape & Apply (Female -> Male -> Female)
	var char_sel: Dictionary = {"has_character_button": false}
	var char_btns: Array[Node] = _scene_root.find_children("CharacterButton", "Button", true, false)
	var pause_menu_nodes: Array[Node] = _scene_root.find_children("ScrPauseMenu", "Control", true, false)
	var char_select_nodes: Array[Node] = _scene_root.find_children("ScrCharacterSelect", "Control", true, false)
	var pause_menu_ctrl: Control = pause_menu_nodes[0] as Control if not pause_menu_nodes.is_empty() else null
	var char_select_ctrl: Control = char_select_nodes[0] as Control if not char_select_nodes.is_empty() else null
	if not char_btns.is_empty():
		var char_btn: Button = char_btns[0] as Button
		char_sel["has_character_button"] = char_btn != null
		if char_btn != null:
			# Aim inward toward room center and advance into mid-stride Walk before opening Pause Menu
			var to_center: Vector2 = Vector2(-_player.global_position.x, -_player.global_position.z)
			if to_center.length() > 0.2:
				await _steer_yaw_toward(atan2(-to_center.x, -to_center.y))
			await _steer_pitch_toward(0.0)
			_inject_action("game_move_forward", true)
			await _wait_physics_ticks(14)
			_inject_action("ui_pause_menu_toggle", true)
			await _wait_physics_ticks(2)
			_inject_action("ui_pause_menu_toggle", false)
			_inject_action("game_move_forward", false)
			await _wait_physics_ticks(2)

			var model_before: String = _refresh_player_rig_refs()
			var eye_before: float = _camera.global_position.y - _player.global_position.y
			var cap_before: float = _get_player_capsule_height()
			var label_before: String = char_btn.text
			var anim_before: String = str(_anim_player.current_animation) if _anim_player != null else ""
			var anim_len_before: float = _anim_player.current_animation_length if (_anim_player != null and not anim_before.is_empty()) else 0.0
			var anim_pos_before: float = _anim_player.current_animation_position if (_anim_player != null and not anim_before.is_empty()) else 0.0
			var phase_before: float = (anim_pos_before / anim_len_before) if anim_len_before > 0.0 else 0.0

			# Open ScrCharacterSelect via CharacterButton and inspect OwnWorld3D 3D preview + Escape cancel safety
			var preview_own_world_3d: bool = false
			var preview_transparent_bg: bool = false
			var preview_head_visible_ok: bool = false
			var preview_body_visible_ok: bool = false
			var preview_idle_anim: String = ""
			var cancel_preserved_female_ok: bool = false
			var has_char_select_modal: bool = char_select_ctrl != null

			char_btn.pressed.emit()
			await process_frame
			if char_select_ctrl != null and char_select_ctrl.visible:
				var preview_vps: Array[Node] = char_select_ctrl.find_children("PreviewViewport", "SubViewport", true, false)
				var turntable_nodes: Array[Node] = char_select_ctrl.find_children("TurntablePivot", "Node3D", true, false)
				if not preview_vps.is_empty() and preview_vps[0] is SubViewport:
					var pvp: SubViewport = preview_vps[0] as SubViewport
					preview_own_world_3d = pvp.own_world_3d
					preview_transparent_bg = pvp.transparent_bg
				if not turntable_nodes.is_empty() and turntable_nodes[0] is Node3D:
					var t_pivot: Node3D = turntable_nodes[0] as Node3D
					var p_meshes: Array[Node] = t_pivot.find_children("*", "MeshInstance3D", true, false)
					for pm_node: Node in p_meshes:
						var pmi: MeshInstance3D = pm_node as MeshInstance3D
						if pmi != null and not pmi.is_queued_for_deletion():
							if str(pmi.name).to_lower().contains("head"):
								preview_head_visible_ok = pmi.visible and pmi.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_ON
							else:
								preview_body_visible_ok = pmi.visible
					var p_anims: Array[Node] = t_pivot.find_children("*", "AnimationPlayer", true, false)
					if not p_anims.is_empty() and p_anims[0] is AnimationPlayer:
						preview_idle_anim = str((p_anims[0] as AnimationPlayer).current_animation)

				# Preview Male without committing, then press Escape -> returns to PauseMenu leaving EntPlayer Female
				var male_btns_cancel: Array[Node] = char_select_ctrl.find_children("RosterButton_Male", "Button", true, false)
				if not male_btns_cancel.is_empty() and male_btns_cancel[0] is Button:
					(male_btns_cancel[0] as Button).pressed.emit()
					await process_frame
				_inject_action("ui_pause_menu_toggle", true)
				await _wait_physics_ticks(2)
				_inject_action("ui_pause_menu_toggle", false)
				await process_frame
				var model_after_cancel: String = _refresh_player_rig_refs()
				cancel_preserved_female_ok = (not char_select_ctrl.visible) and (pause_menu_ctrl != null and pause_menu_ctrl.visible) and (model_after_cancel == "MdlFemaleBase")

				# Re-open ScrCharacterSelect, select Male, and press ApplyButton (inspect same frame)
				char_btn.pressed.emit()
				await process_frame
				var male_btns: Array[Node] = char_select_ctrl.find_children("RosterButton_Male", "Button", true, false)
				if not male_btns.is_empty() and male_btns[0] is Button:
					(male_btns[0] as Button).pressed.emit()
					await process_frame
				var apply_btns: Array[Node] = char_select_ctrl.find_children("ApplyButton", "Button", true, false)
				if not apply_btns.is_empty() and apply_btns[0] is Button:
					(apply_btns[0] as Button).pressed.emit()

			var eye_male_same_frame: float = _camera.global_position.y - _player.global_position.y
			var cap_male_same_frame: float = _get_player_capsule_height()
			var label_male: String = char_btn.text
			var model_male: String = _refresh_player_rig_refs()
			var male_rig_audit: Dictionary = _audit_active_player_rig()
			var anim_male: String = str(_anim_player.current_animation) if _anim_player != null else ""
			var anim_len_male: float = _anim_player.current_animation_length if (_anim_player != null and not anim_male.is_empty()) else 0.0
			var anim_pos_male: float = _anim_player.current_animation_position if (_anim_player != null and not anim_male.is_empty()) else 0.0
			var phase_male: float = (anim_pos_male / anim_len_male) if anim_len_male > 0.0 else 0.0

			# Resume gameplay as Male, look down -65 deg, capture downward Male body PNG & check penetration
			_inject_action("ui_pause_menu_toggle", true)
			await _wait_physics_ticks(2)
			_inject_action("ui_pause_menu_toggle", false)
			await _wait_physics_ticks(3)

			await _steer_pitch_toward(deg_to_rad(-65.0))
			var male_look_down_pitch_deg: float = rad_to_deg(_get_cam_pitch())
			captures["look_down_body_male.png"] = await _capture_png("look_down_body_male.png")
			var male_blk_pen: float = _max_penetration_in_boxes(_player.global_position, _blocks)
			var male_wal_pen: float = _max_penetration_in_boxes(_player.global_position, _walls)

			# Open Pause Menu -> ScrCharacterSelect -> restore Female on the EXACT SAME FRAME
			_inject_action("ui_pause_menu_toggle", true)
			await _wait_physics_ticks(2)
			_inject_action("ui_pause_menu_toggle", false)
			await _wait_physics_ticks(2)

			if char_select_ctrl != null:
				char_btn.pressed.emit()
				await process_frame
				var fem_btns: Array[Node] = char_select_ctrl.find_children("RosterButton_Female", "Button", true, false)
				if not fem_btns.is_empty() and fem_btns[0] is Button:
					(fem_btns[0] as Button).pressed.emit()
					await process_frame
				var apply_btns_f: Array[Node] = char_select_ctrl.find_children("ApplyButton", "Button", true, false)
				if not apply_btns_f.is_empty() and apply_btns_f[0] is Button:
					(apply_btns_f[0] as Button).pressed.emit()

			var eye_female_restored: float = _camera.global_position.y - _player.global_position.y
			var cap_female_restored: float = _get_player_capsule_height()
			var label_female_restored: String = char_btn.text
			var model_female_restored: String = _refresh_player_rig_refs()
			var female_restored_audit: Dictionary = _audit_active_player_rig()

			# Resume gameplay cleanly
			_inject_action("ui_pause_menu_toggle", true)
			await _wait_physics_ticks(2)
			_inject_action("ui_pause_menu_toggle", false)
			await _wait_physics_ticks(3)
			await _steer_pitch_toward(0.0)

			char_sel = {
				"has_character_button": true,
				"has_character_select_modal": has_char_select_modal,
				"preview_own_world_3d": preview_own_world_3d,
				"preview_transparent_bg": preview_transparent_bg,
				"preview_head_visible_ok": preview_head_visible_ok,
				"preview_body_visible_ok": preview_body_visible_ok,
				"preview_idle_anim": preview_idle_anim,
				"cancel_preserved_female_ok": cancel_preserved_female_ok,
				"model_before": model_before,
				"model_male": model_male,
				"model_female_restored": model_female_restored,
				"label_before": label_before,
				"label_male": label_male,
				"label_female_restored": label_female_restored,
				"eye_height_before": eye_before,
				"eye_height_male_same_frame": eye_male_same_frame,
				"eye_height_female_restored_same_frame": eye_female_restored,
				"capsule_height_before": cap_before,
				"capsule_height_male_same_frame": cap_male_same_frame,
				"capsule_height_female_restored_same_frame": cap_female_restored,
				"anim_before": anim_before,
				"anim_male": anim_male,
				"phase_before": phase_before,
				"phase_male": phase_male,
				"phase_diff": abs(phase_male - phase_before),
				"male_rig_audit": male_rig_audit,
				"female_restored_audit": female_restored_audit,
				"male_look_down_pitch_deg": male_look_down_pitch_deg,
				"male_block_penetration": male_blk_pen,
				"male_wall_penetration": male_wal_pen,
			}
	_report["character_selection"] = char_sel

	# Phase 14: Jumping & Crouching Locomotion, BlockLowStep Mount & BlockCrouchLintel Clearance Guard
	var jc: Dictionary = {}
	var flank_x: float = 7.5 if _player.global_position.x >= 0.0 else -7.5
	if _player.global_position.z < 1.8 or _player.global_position.z > 4.2:
		await _walk_toward_xz(Vector2(flank_x, clamp(_player.global_position.z, -8.5, 8.5)), 240, 0.30)
		await _walk_toward_xz(Vector2(flank_x, 3.0), 300, 0.30)
	await _walk_toward_xz(Vector2(0.0, 3.0), 260, 0.25)
	await _wait_physics_ticks(6)

	# 14A: Open-floor vertical jump & mid-jump downward screenshot (jump_look_down.png)
	await _steer_pitch_toward(deg_to_rad(-75.0))
	var jump_look_down_pitch_deg: float = rad_to_deg(_get_cam_pitch())
	var jump_start_y: float = _player.global_position.y
	var jump_grounded_before: bool = _player.is_on_floor()
	var jump_apex_y: float = jump_start_y
	var jump_anim_airborne: String = ""
	var jump_captured: bool = false
	_inject_action("game_jump", true)
	for jt: int in range(72):
		if jt == 2:
			_inject_action("game_jump", false)
		await _wait_physics_ticks(1)
		var cur_jy: float = _player.global_position.y
		jump_apex_y = max(jump_apex_y, cur_jy)
		if not _player.is_on_floor() and _anim_player != null and jump_anim_airborne.is_empty() and jt >= 4:
			jump_anim_airborne = str(_anim_player.current_animation)
		if not jump_captured and jt == 20:
			if _anim_player != null and not _player.is_on_floor():
				jump_anim_airborne = str(_anim_player.current_animation)
			captures["jump_look_down.png"] = await _capture_png("jump_look_down.png")
			jump_captured = true
		if not _is_inside_room_xz(_player.global_position):
			stayed_inside_room = false
	_inject_action("game_jump", false)
	await _wait_physics_ticks(6)
	var jump_landed_on_floor: bool = _player.is_on_floor()
	var jump_landed_y: float = _player.global_position.y
	await _steer_pitch_toward(0.0)

	# 14B: Jump-up platform mount onto BlockLowStep (-2.6, 0.25, -0.2, top Y = 0.50m)
	await _walk_toward_xz(Vector2(-2.6, 3.0), 180, 0.22)
	await _walk_toward_xz(Vector2(-2.6, 1.35), 140, 0.18)
	var to_low_step: Vector2 = Vector2(-2.6 - _player.global_position.x, -0.2 - _player.global_position.z)
	await _steer_yaw_toward(atan2(-to_low_step.x, -to_low_step.y))
	_inject_action("game_move_forward", true)
	_inject_action("game_jump", true)
	for st: int in range(30):
		if st == 2:
			_inject_action("game_jump", false)
		await _wait_physics_ticks(1)
		if not _is_inside_room_xz(_player.global_position):
			stayed_inside_room = false
	_inject_action("game_jump", false)
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(36)
	var low_step_landed_y: float = _player.global_position.y
	var low_step_on_floor: bool = _player.is_on_floor()

	# Step off BlockLowStep under gravity back to Z = 3.0 floor without floor tunneling
	await _walk_toward_xz(Vector2(-2.6, 3.0), 180, 0.25)
	await _wait_physics_ticks(24)
	var step_off_y: float = _player.global_position.y
	var step_off_on_floor: bool = _player.is_on_floor()

	# 14C: BlockCrouchLintel (4.8, 1.45, 5.5, underside Y = 1.30m) standing block, crouched pass-through & stand-up lock
	await _walk_toward_xz(Vector2(4.8, 3.6), 280, 0.18)
	var to_lintel: Vector2 = Vector2(4.8 - _player.global_position.x, 7.5 - _player.global_position.z)
	await _steer_yaw_toward(atan2(-to_lintel.x, -to_lintel.y))

	# Standing collision check against BlockCrouchLintel
	_inject_action("game_move_forward", true)
	for _lt: int in range(45):
		await _wait_physics_ticks(1)
		max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(4)
	var lintel_standing_stop_z: float = _player.global_position.z
	var lintel_standing_blocked: bool = lintel_standing_stop_z < 4.78

	# Back up slightly, engage Hold-to-Crouch, inspect CrouchIdle & capture crouch_look_down.png
	_inject_action("game_move_back", true)
	await _wait_physics_ticks(12)
	_inject_action("game_move_back", false)
	await _wait_physics_ticks(4)

	_inject_action("game_crouch", true)
	await _wait_physics_ticks(16)
	var crouch_eye_height: float = _camera.global_position.y - _player.global_position.y
	var crouch_capsule_height: float = _get_player_capsule_height()
	var crouch_idle_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""

	await _steer_pitch_toward(deg_to_rad(-75.0))
	var crouch_look_down_pitch_deg: float = rad_to_deg(_get_cam_pitch())
	captures["crouch_look_down.png"] = await _capture_png("crouch_look_down.png")
	await _steer_pitch_toward(0.0)

	# CrouchWalk forward underneath BlockCrouchLintel to Z ~ 5.50
	var to_lintel_2: Vector2 = Vector2(4.8 - _player.global_position.x, 7.5 - _player.global_position.z)
	await _steer_yaw_toward(atan2(-to_lintel_2.x, -to_lintel_2.y))
	var cw_start_pos: Vector3 = _player.global_position
	var cw_ticks: int = 0
	var crouch_walk_anim: String = ""
	_inject_action("game_move_forward", true)
	for cwt: int in range(90):
		await _wait_physics_ticks(1)
		cw_ticks += 1
		max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
		if cwt >= 6 and _anim_player != null and crouch_walk_anim.is_empty():
			crouch_walk_anim = str(_anim_player.current_animation)
		if _player.global_position.z >= 5.48:
			break
	if crouch_walk_anim.is_empty() and _anim_player != null:
		crouch_walk_anim = str(_anim_player.current_animation)
	_inject_action("game_move_forward", false)
	var cw_dist: float = Vector2(_player.global_position.x - cw_start_pos.x, _player.global_position.z - cw_start_pos.z).length()
	var crouch_walk_speed_mps: float = (cw_dist / (float(max(1, cw_ticks)) / 60.0))
	var under_lintel_z: float = _player.global_position.z
	await _wait_physics_ticks(3)

	# Release game_crouch while underneath BlockCrouchLintel -> must stay locked in crouch & block jump!
	_inject_action("game_crouch", false)
	await _wait_physics_ticks(16)
	var under_lintel_eye_after_release: float = _camera.global_position.y - _player.global_position.y
	var under_lintel_capsule_after_release: float = _get_player_capsule_height()

	var under_lintel_jump_max_y: float = _player.global_position.y
	_inject_action("game_jump", true)
	for ujt: int in range(10):
		if ujt == 2:
			_inject_action("game_jump", false)
		await _wait_physics_ticks(1)
		under_lintel_jump_max_y = max(under_lintel_jump_max_y, _player.global_position.y)
	_inject_action("game_jump", false)

	# Walk clear past Z >= 6.8 (game_crouch remains released) -> must automatically stand back up
	var to_exit: Vector2 = Vector2(4.8 - _player.global_position.x, 8.0 - _player.global_position.z)
	await _steer_yaw_toward(atan2(-to_exit.x, -to_exit.y))
	_inject_action("game_move_forward", true)
	for _et: int in range(80):
		await _wait_physics_ticks(1)
		max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
		if _player.global_position.z >= 6.80:
			break
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(18)
	var post_lintel_z: float = _player.global_position.z
	var post_lintel_eye_height: float = _camera.global_position.y - _player.global_position.y
	var post_lintel_capsule_height: float = _get_player_capsule_height()

	# 14D: Perimeter 4.0m wall containment while jumping toward WallSouth
	var to_south_wall: Vector2 = Vector2(4.8 - _player.global_position.x, 10.2 - _player.global_position.z)
	await _steer_yaw_toward(atan2(-to_south_wall.x, -to_south_wall.y))
	_inject_action("game_move_forward", true)
	_inject_action("game_jump", true)
	for wjt: int in range(60):
		if wjt == 2:
			_inject_action("game_jump", false)
		await _wait_physics_ticks(1)
		max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
		if not _is_inside_room_xz(_player.global_position):
			stayed_inside_room = false
	_release_all_actions()
	await _wait_physics_ticks(12)

	sim["block_penetration"] = max_block_penetration
	sim["wall_penetration"] = max_wall_penetration
	sim["stayed_inside_room"] = stayed_inside_room

	jc = {
		"jump_grounded_before": jump_grounded_before,
		"jump_start_y": jump_start_y,
		"jump_apex_y": jump_apex_y,
		"jump_landed_on_floor": jump_landed_on_floor,
		"jump_landed_y": jump_landed_y,
		"jump_anim_airborne": jump_anim_airborne,
		"jump_look_down_pitch_deg": jump_look_down_pitch_deg,
		"low_step_landed_y": low_step_landed_y,
		"low_step_on_floor": low_step_on_floor,
		"step_off_y": step_off_y,
		"step_off_on_floor": step_off_on_floor,
		"lintel_standing_stop_z": lintel_standing_stop_z,
		"lintel_standing_blocked": lintel_standing_blocked,
		"crouch_eye_height": crouch_eye_height,
		"crouch_capsule_height": crouch_capsule_height,
		"crouch_idle_anim": crouch_idle_anim,
		"crouch_look_down_pitch_deg": crouch_look_down_pitch_deg,
		"crouch_walk_anim": crouch_walk_anim,
		"crouch_walk_speed_mps": crouch_walk_speed_mps,
		"under_lintel_z": under_lintel_z,
		"under_lintel_eye_after_release": under_lintel_eye_after_release,
		"under_lintel_capsule_after_release": under_lintel_capsule_after_release,
		"under_lintel_jump_max_y": under_lintel_jump_max_y,
		"post_lintel_z": post_lintel_z,
		"post_lintel_eye_height": post_lintel_eye_height,
		"post_lintel_capsule_height": post_lintel_capsule_height,
		"stayed_inside_room_during_jumps": stayed_inside_room,
	}
	_report["jumping_and_crouching"] = jc

	# Phase 15: First-Person Sprinting, Pure-Forward Gating, Dynamic FOV, Lintel Lock, Sprint-Jump & Dual-Rig Renders
	var spr: Dictionary = {}
	await _walk_toward_xz(Vector2(4.8, 7.8), 140, 0.25)
	await _walk_toward_xz(Vector2(-7.5, 7.8), 280, 0.25)
	await _walk_toward_xz(Vector2(-7.5, 7.5), 100, 0.18)
	await _steer_yaw_toward(0.0)
	await _steer_pitch_toward(0.0)
	await _wait_physics_ticks(12)
	var fov_at_rest: float = _camera.fov

	# 15A: Baseline 0.5s walk (30 ticks) vs 0.5s pure-forward sprint (30 ticks) + Female -75 deg render
	var walk_05s_start: Vector3 = _player.global_position
	_inject_action("game_move_forward", true)
	await _wait_physics_ticks(30)
	var walk_05s_disp: float = Vector2(_player.global_position.x - walk_05s_start.x, _player.global_position.z - walk_05s_start.z).length()
	var walk_05s_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var walk_05s_fov: float = _camera.fov
	_inject_action("game_move_forward", false)
	await _wait_physics_ticks(10)

	await _walk_toward_xz(Vector2(-7.5, 7.5), 160, 0.18)
	await _steer_yaw_toward(0.0)
	await _steer_pitch_toward(deg_to_rad(-75.0))
	await _wait_physics_ticks(10)
	var sprint_female_pitch_deg: float = rad_to_deg(_get_cam_pitch())

	_inject_action("game_sprint", true)
	_inject_action("game_move_forward", true)
	await _wait_physics_ticks(8)
	var sprint_05s_start: Vector3 = _player.global_position
	await _wait_physics_ticks(30)
	var sprint_05s_disp: float = Vector2(_player.global_position.x - sprint_05s_start.x, _player.global_position.z - sprint_05s_start.z).length()
	var sprint_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var sprint_fov_deg: float = _camera.fov
	var sprint_eye_height_female: float = _camera.global_position.y - _player.global_position.y
	var sprint_female_rig_audit: Dictionary = _audit_active_player_rig()
	captures["sprint_look_down_female.png"] = await _capture_png("sprint_look_down_female.png")
	_release_all_actions()
	await _wait_physics_ticks(16)
	var post_sprint_fov_deg: float = _camera.fov
	var post_sprint_idle_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	await _steer_pitch_toward(0.0)

	# 15B: Pure-forward directional gating (Shift+W+D diagonal, Shift+S backward, Shift+A strafe capped at 4.0 m/s)
	await _walk_toward_xz(Vector2(-8.2, 5.2), 180, 0.20)
	await _steer_yaw_toward(0.0)
	await _wait_physics_ticks(10)

	var diag_s_start: Vector3 = _player.global_position
	_inject_action("game_sprint", true)
	_inject_action("game_move_forward", true)
	_inject_action("game_move_right", true)
	await _wait_physics_ticks(30)
	var diag_sprint_05s_disp: float = Vector2(_player.global_position.x - diag_s_start.x, _player.global_position.z - diag_s_start.z).length()
	var diag_sprint_speed_mps: float = diag_sprint_05s_disp / 0.5
	var diag_sprint_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var diag_sprint_fov_deg: float = _camera.fov
	_release_all_actions()
	await _wait_physics_ticks(10)

	var back_s_start: Vector3 = _player.global_position
	_inject_action("game_sprint", true)
	_inject_action("game_move_back", true)
	await _wait_physics_ticks(24)
	var back_sprint_speed_mps: float = Vector2(_player.global_position.x - back_s_start.x, _player.global_position.z - back_s_start.z).length() / 0.4
	var back_sprint_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var back_sprint_fov_deg: float = _camera.fov
	_release_all_actions()
	await _wait_physics_ticks(10)

	var strafe_s_start: Vector3 = _player.global_position
	_inject_action("game_sprint", true)
	_inject_action("game_move_left", true)
	await _wait_physics_ticks(24)
	var strafe_sprint_speed_mps: float = Vector2(_player.global_position.x - strafe_s_start.x, _player.global_position.z - strafe_s_start.z).length() / 0.4
	var strafe_sprint_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var strafe_sprint_fov_deg: float = _camera.fov
	_release_all_actions()
	await _wait_physics_ticks(10)

	# 15C: Forced crouch retention under BlockCrouchLintel (4.8, 1.45, 5.5, Y = 1.30m) when pressing Shift + W
	await _walk_toward_xz(Vector2(-7.5, 7.8), 160, 0.25)
	await _walk_toward_xz(Vector2(4.8, 7.4), 280, 0.18)
	var to_lintel_north: Vector2 = Vector2(4.8 - _player.global_position.x, 3.5 - _player.global_position.z)
	await _steer_yaw_toward(atan2(-to_lintel_north.x, -to_lintel_north.y))
	_inject_action("game_crouch", true)
	await _wait_physics_ticks(14)
	_inject_action("game_move_forward", true)
	for _lct: int in range(90):
		await _wait_physics_ticks(1)
		max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
		if _player.global_position.z <= 5.85:
			break
	_inject_action("game_move_forward", false)
	_inject_action("game_crouch", false)
	await _wait_physics_ticks(8)

	var lintel_spr_start: Vector3 = _player.global_position
	_inject_action("game_sprint", true)
	_inject_action("game_move_forward", true)
	var lintel_spr_ticks: int = 0
	for _lst: int in range(18):
		await _wait_physics_ticks(1)
		lintel_spr_ticks += 1
		max_block_penetration = max(max_block_penetration, _max_penetration_in_boxes(_player.global_position, _blocks))
	var lintel_sprint_eye_height: float = _camera.global_position.y - _player.global_position.y
	var lintel_sprint_capsule_height: float = _get_player_capsule_height()
	var lintel_sprint_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var lintel_sprint_fov_deg: float = _camera.fov
	var lintel_spr_dist: float = Vector2(_player.global_position.x - lintel_spr_start.x, _player.global_position.z - lintel_spr_start.z).length()
	var lintel_sprint_speed_mps: float = lintel_spr_dist / (float(max(1, lintel_spr_ticks)) / 60.0)
	_inject_action("game_sprint", false)
	for _lex: int in range(80):
		await _wait_physics_ticks(1)
		if _player.global_position.z <= 4.10:
			break
	_release_all_actions()
	await _wait_physics_ticks(16)

	# 15D: Sprint-jump horizontal momentum conservation vs walk-jump, perimeter wall containment & wall-stop FOV decay
	await _walk_toward_xz(Vector2(7.8, 3.8), 160, 0.25)
	await _walk_toward_xz(Vector2(7.8, 7.8), 180, 0.25)
	await _walk_toward_xz(Vector2(-7.5, 7.8), 280, 0.20)
	await _steer_yaw_toward(0.0)
	await _wait_physics_ticks(10)

	_inject_action("game_move_forward", true)
	await _wait_physics_ticks(10)
	var wj_start_xz: Vector2 = Vector2(_player.global_position.x, _player.global_position.z)
	var wj_left_floor: bool = false
	_inject_action("game_jump", true)
	for wjt2: int in range(68):
		if wjt2 == 2:
			_inject_action("game_jump", false)
		await _wait_physics_ticks(1)
		if not _player.is_on_floor():
			wj_left_floor = true
		elif wj_left_floor and wjt2 >= 6:
			break
	var walk_jump_horiz_dist: float = Vector2(_player.global_position.x, _player.global_position.z).distance_to(wj_start_xz)
	_release_all_actions()
	await _wait_physics_ticks(10)

	await _walk_toward_xz(Vector2(-7.5, 7.8), 180, 0.20)
	await _steer_yaw_toward(0.0)
	await _wait_physics_ticks(10)

	_inject_action("game_sprint", true)
	_inject_action("game_move_forward", true)
	await _wait_physics_ticks(12)
	var sj_start_xz: Vector2 = Vector2(_player.global_position.x, _player.global_position.z)
	var sj_left_floor: bool = false
	var sprint_jump_airborne_anim: String = ""
	_inject_action("game_jump", true)
	for sjt: int in range(68):
		if sjt == 2:
			_inject_action("game_jump", false)
		await _wait_physics_ticks(1)
		if not _is_inside_room_xz(_player.global_position):
			stayed_inside_room = false
		if not _player.is_on_floor():
			sj_left_floor = true
			if sprint_jump_airborne_anim.is_empty() and sjt >= 5 and _anim_player != null:
				sprint_jump_airborne_anim = str(_anim_player.current_animation)
		elif sj_left_floor and sjt >= 6:
			break
	var sprint_jump_horiz_dist: float = Vector2(_player.global_position.x, _player.global_position.z).distance_to(sj_start_xz)
	await _wait_physics_ticks(8)
	var sprint_jump_post_land_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""

	# Continue sprinting head-on into WallNorth (Z = -10.0) to verify containment & wall-stop FOV/Idle recovery
	var spr_wall_stalled: int = 0
	var spr_last_pos: Vector3 = _player.global_position
	for _swt: int in range(180):
		await _wait_physics_ticks(1)
		max_wall_penetration = max(max_wall_penetration, _max_penetration_in_boxes(_player.global_position, _walls))
		if not _is_inside_room_xz(_player.global_position):
			stayed_inside_room = false
		if _player.global_position.distance_to(spr_last_pos) < 0.003:
			spr_wall_stalled += 1
		else:
			spr_wall_stalled = 0
		spr_last_pos = _player.global_position
		if spr_wall_stalled >= 18:
			break
	var wall_stop_anim: String = str(_anim_player.current_animation) if _anim_player != null else ""
	var wall_stop_fov_deg: float = _camera.fov
	_release_all_actions()
	await _wait_physics_ticks(10)

	# 15E: Mid-sprint Pause Menu -> ScrCharacterSelect character swap (Female -> Male) & Male -75 deg sprinting screenshot
	var male_sprint_anim: String = ""
	var male_paused_sprint_anim: String = ""
	var male_sprint_phase_diff: float = 99.0
	var male_sprint_fov_deg: float = 0.0
	var male_sprint_eye_height: float = 0.0
	var male_sprint_pitch_deg: float = 0.0
	var male_sprint_rig_audit: Dictionary = {}

	await _walk_toward_xz(Vector2(-7.5, 6.5), 320, 0.22)
	await _steer_yaw_toward(0.0)
	await _steer_pitch_toward(deg_to_rad(-75.0))
	await _wait_physics_ticks(8)

	if not char_btns.is_empty() and char_btns[0] is Button:
		var spr_char_btn: Button = char_btns[0] as Button
		_inject_action("game_sprint", true)
		_inject_action("game_move_forward", true)
		await _wait_physics_ticks(14)

		_inject_action("ui_pause_menu_toggle", true)
		await _wait_physics_ticks(2)
		_inject_action("ui_pause_menu_toggle", false)
		await _wait_physics_ticks(2)

		_refresh_player_rig_refs()
		var fem_spr_len: float = _anim_player.current_animation_length if _anim_player != null else 0.0
		var fem_spr_phase: float = (_anim_player.current_animation_position / fem_spr_len) if (_anim_player != null and fem_spr_len > 0.0) else 0.0

		if char_select_ctrl != null:
			spr_char_btn.pressed.emit()
			await process_frame
			var male_btns_spr: Array[Node] = char_select_ctrl.find_children("RosterButton_Male", "Button", true, false)
			if not male_btns_spr.is_empty() and male_btns_spr[0] is Button:
				(male_btns_spr[0] as Button).pressed.emit()
				await process_frame
			var apply_btns_spr: Array[Node] = char_select_ctrl.find_children("ApplyButton", "Button", true, false)
			if not apply_btns_spr.is_empty() and apply_btns_spr[0] is Button:
				(apply_btns_spr[0] as Button).pressed.emit()

		_refresh_player_rig_refs()
		male_paused_sprint_anim = str(_anim_player.current_animation) if _anim_player != null else ""
		var male_spr_len: float = _anim_player.current_animation_length if _anim_player != null else 0.0
		var male_spr_phase: float = (_anim_player.current_animation_position / male_spr_len) if (_anim_player != null and male_spr_len > 0.0) else 0.0
		male_sprint_phase_diff = abs(male_spr_phase - fem_spr_phase)

		_inject_action("ui_pause_menu_toggle", true)
		await _wait_physics_ticks(2)
		_inject_action("ui_pause_menu_toggle", false)

		_inject_action("game_sprint", true)
		_inject_action("game_move_forward", true)
		await _wait_physics_ticks(12)
		_refresh_player_rig_refs()
		male_sprint_anim = str(_anim_player.current_animation) if _anim_player != null else ""
		male_sprint_fov_deg = _camera.fov
		male_sprint_eye_height = _camera.global_position.y - _player.global_position.y
		male_sprint_pitch_deg = rad_to_deg(_get_cam_pitch())
		male_sprint_rig_audit = _audit_active_player_rig()
		captures["sprint_look_down_male.png"] = await _capture_png("sprint_look_down_male.png")

		_release_all_actions()
		await _wait_physics_ticks(4)
		_inject_action("ui_pause_menu_toggle", true)
		await _wait_physics_ticks(2)
		_inject_action("ui_pause_menu_toggle", false)
		await _wait_physics_ticks(2)
		if char_select_ctrl != null:
			spr_char_btn.pressed.emit()
			await process_frame
			var fem_btns_spr: Array[Node] = char_select_ctrl.find_children("RosterButton_Female", "Button", true, false)
			if not fem_btns_spr.is_empty() and fem_btns_spr[0] is Button:
				(fem_btns_spr[0] as Button).pressed.emit()
				await process_frame
			var apply_btns_spr_f: Array[Node] = char_select_ctrl.find_children("ApplyButton", "Button", true, false)
			if not apply_btns_spr_f.is_empty() and apply_btns_spr_f[0] is Button:
				(apply_btns_spr_f[0] as Button).pressed.emit()
		_refresh_player_rig_refs()
		_inject_action("ui_pause_menu_toggle", true)
		await _wait_physics_ticks(2)
		_inject_action("ui_pause_menu_toggle", false)
		await _wait_physics_ticks(4)

	await _steer_pitch_toward(0.0)

	sim["block_penetration"] = max_block_penetration
	sim["wall_penetration"] = max_wall_penetration
	sim["stayed_inside_room"] = stayed_inside_room
	jc["stayed_inside_room_during_jumps"] = stayed_inside_room

	spr = {
		"fov_at_rest": fov_at_rest,
		"walk_05s_disp": walk_05s_disp,
		"walk_05s_anim": walk_05s_anim,
		"walk_05s_fov": walk_05s_fov,
		"sprint_05s_disp": sprint_05s_disp,
		"sprint_anim": sprint_anim,
		"sprint_fov_deg": sprint_fov_deg,
		"sprint_eye_height_female": sprint_eye_height_female,
		"sprint_female_pitch_deg": sprint_female_pitch_deg,
		"sprint_female_rig_audit": sprint_female_rig_audit,
		"post_sprint_fov_deg": post_sprint_fov_deg,
		"post_sprint_idle_anim": post_sprint_idle_anim,
		"diag_sprint_05s_disp": diag_sprint_05s_disp,
		"diag_sprint_speed_mps": diag_sprint_speed_mps,
		"diag_sprint_anim": diag_sprint_anim,
		"diag_sprint_fov_deg": diag_sprint_fov_deg,
		"back_sprint_speed_mps": back_sprint_speed_mps,
		"back_sprint_anim": back_sprint_anim,
		"back_sprint_fov_deg": back_sprint_fov_deg,
		"strafe_sprint_speed_mps": strafe_sprint_speed_mps,
		"strafe_sprint_anim": strafe_sprint_anim,
		"strafe_sprint_fov_deg": strafe_sprint_fov_deg,
		"lintel_sprint_eye_height": lintel_sprint_eye_height,
		"lintel_sprint_capsule_height": lintel_sprint_capsule_height,
		"lintel_sprint_speed_mps": lintel_sprint_speed_mps,
		"lintel_sprint_anim": lintel_sprint_anim,
		"lintel_sprint_fov_deg": lintel_sprint_fov_deg,
		"walk_jump_horiz_dist": walk_jump_horiz_dist,
		"sprint_jump_horiz_dist": sprint_jump_horiz_dist,
		"sprint_jump_airborne_anim": sprint_jump_airborne_anim,
		"sprint_jump_post_land_anim": sprint_jump_post_land_anim,
		"wall_stop_anim": wall_stop_anim,
		"wall_stop_fov_deg": wall_stop_fov_deg,
		"male_paused_sprint_anim": male_paused_sprint_anim,
		"male_sprint_phase_diff": male_sprint_phase_diff,
		"male_sprint_anim": male_sprint_anim,
		"male_sprint_fov_deg": male_sprint_fov_deg,
		"male_sprint_eye_height": male_sprint_eye_height,
		"male_sprint_pitch_deg": male_sprint_pitch_deg,
		"male_sprint_rig_audit": male_sprint_rig_audit,
		"stayed_inside_room_during_sprint": stayed_inside_room,
	}
	_report["sprinting"] = spr

	# Phase 16: PUB-1..3 Public Showcase UX Checks (--e2e overlay suppression, F1/F3 toggles, F11 fullscreen, ResetPosition, FocusOut auto-pause)
	var pub_showcase: Dictionary = await _run_phase16_pub_showcase(pause_menu_ctrl)
	_report["pub_showcase"] = pub_showcase
	if not bool(pub_showcase.get("all_passed", false)):
		_report["fatal_error"] = "Phase 16 PUB-1..3 showcase checks failed: " + JSON.stringify(pub_showcase)

	_report["simulation"] = sim
	_report["captures"] = captures
	_write_report_and_quit(0)


func _write_e2e_overlay_check_and_quit() -> void:
	_done = true
	var overlay_nodes: Array[Node] = _scene_root.find_children("UiShowcaseOverlay", "Control", true, false)
	var overlay_ctrl: Control = overlay_nodes[0] as Control if not overlay_nodes.is_empty() else null
	var help_panels: Array[Node] = _scene_root.find_children("HelpCardPanel", "PanelContainer", true, false)
	var hint_panels: Array[Node] = _scene_root.find_children("HintPillPanel", "PanelContainer", true, false)
	var tele_panels: Array[Node] = _scene_root.find_children("TelemetryCardPanel", "PanelContainer", true, false)
	var payload: Dictionary = {
		"overlay_found": overlay_ctrl != null,
		"overlay_visible": overlay_ctrl.visible if overlay_ctrl != null else true,
		"help_panel_visible": (help_panels[0] as Control).visible if not help_panels.is_empty() else true,
		"hint_panel_visible": (hint_panels[0] as Control).visible if not hint_panels.is_empty() else true,
		"telemetry_panel_visible": (tele_panels[0] as Control).visible if not tele_panels.is_empty() else true,
	}
	var out_file: String = _out_dir.path_join("e2e_overlay_check.json")
	var fa: FileAccess = FileAccess.open(out_file, FileAccess.WRITE)
	if fa != null:
		fa.store_string(JSON.stringify(payload))
		fa.close()
	quit(0)


func _run_phase16_pub_showcase(pause_menu_ctrl: Control) -> Dictionary:
	# 16A: Verify --e2e hides UiShowcaseOverlay by default via a quick headless --e2e child check
	var e2e_suppressed_ok: bool = false
	var e2e_payload: Dictionary = {}
	var probe_abs_path: String = ProjectSettings.globalize_path("res://../../helpers/e2e/godot/e2e_probe.gd")
	var runtime_abs_path: String = ProjectSettings.globalize_path("res://")
	var e2e_json_path: String = _out_dir.path_join("e2e_overlay_check.json")
	if FileAccess.file_exists(e2e_json_path):
		DirAccess.remove_absolute(e2e_json_path)
	var exec_out: Array = []
	var exec_rc: int = OS.execute(
		OS.get_executable_path(),
		["--path", runtime_abs_path, "--headless", "--fixed-fps", "60", "--script", probe_abs_path, "--", _out_dir, "--mode", "e2e_overlay_check", "--e2e"],
		exec_out,
		true
	)
	if exec_rc == 0 and FileAccess.file_exists(e2e_json_path):
		var raw_text: String = FileAccess.get_file_as_string(e2e_json_path)
		var parsed: Variant = JSON.parse_string(raw_text)
		if parsed is Dictionary:
			e2e_payload = parsed as Dictionary
			e2e_suppressed_ok = bool(e2e_payload.get("overlay_found", false)) and (not bool(e2e_payload.get("overlay_visible", true))) and (not bool(e2e_payload.get("help_panel_visible", true)))

	# 16B: Verify F1 (Help) & F3 (Telemetry) overlay toggles + telemetry readout
	var overlay_nodes: Array[Node] = _scene_root.find_children("UiShowcaseOverlay", "Control", true, false)
	var overlay_ctrl: Control = overlay_nodes[0] as Control if not overlay_nodes.is_empty() else null
	var help_panels: Array[Node] = _scene_root.find_children("HelpCardPanel", "PanelContainer", true, false)
	var hint_panels: Array[Node] = _scene_root.find_children("HintPillPanel", "PanelContainer", true, false)
	var tele_panels: Array[Node] = _scene_root.find_children("TelemetryCardPanel", "PanelContainer", true, false)
	var tele_labels: Array[Node] = _scene_root.find_children("TelemetryBodyLabel", "Label", true, false)

	var f1_toggle_ok: bool = false
	var f3_telemetry_ok: bool = false
	var telemetry_sample: String = ""
	if overlay_ctrl != null and not help_panels.is_empty() and not hint_panels.is_empty() and not tele_panels.is_empty() and not tele_labels.is_empty():
		var help_panel: Control = help_panels[0] as Control
		var hint_panel: Control = hint_panels[0] as Control
		var tele_panel: Control = tele_panels[0] as Control
		var tele_label: Label = tele_labels[0] as Label

		var help_initial: bool = help_panel.visible
		_inject_action("ui_showcase_help_toggle", true)
		await process_frame
		_inject_action("ui_showcase_help_toggle", false)
		await process_frame
		var help_after_f1: bool = help_panel.visible
		var hint_after_f1: bool = hint_panel.visible

		_inject_action("ui_showcase_help_toggle", true)
		await process_frame
		_inject_action("ui_showcase_help_toggle", false)
		await process_frame
		var help_restored: bool = help_panel.visible
		f1_toggle_ok = (help_after_f1 != help_initial) and (hint_after_f1 == (not help_after_f1)) and (help_restored == help_initial)

		var tele_initial: bool = tele_panel.visible
		_inject_action("ui_showcase_telemetry_toggle", true)
		await process_frame
		_inject_action("ui_showcase_telemetry_toggle", false)
		await process_frame
		await process_frame
		var tele_on: bool = tele_panel.visible
		telemetry_sample = tele_label.text
		_inject_action("ui_showcase_telemetry_toggle", true)
		await process_frame
		_inject_action("ui_showcase_telemetry_toggle", false)
		await process_frame
		var tele_off: bool = tele_panel.visible
		f3_telemetry_ok = (not tele_initial) and tele_on and (not tele_off) and telemetry_sample.contains("Rig") and telemetry_sample.contains("HeadMesh") and telemetry_sample.contains("Eye/FOV") and telemetry_sample.contains("Near/Cap") and telemetry_sample.contains("Anim")

	# 16C: Verify F11 fullscreen toggle + safe windowed restoration
	var f11_toggle_ok: bool = false
	var window_btn_nodes: Array[Node] = _scene_root.find_children("WindowModeButton", "Button", true, false)
	var window_btn: Button = window_btn_nodes[0] as Button if not window_btn_nodes.is_empty() else null
	var window_text_fullscreen: String = ""
	var window_text_restored: String = ""
	_inject_action("ui_fullscreen_toggle", true)
	await process_frame
	_inject_action("ui_fullscreen_toggle", false)
	await process_frame
	_inject_action("ui_pause_menu_toggle", true)
	await _wait_physics_ticks(2)
	_inject_action("ui_pause_menu_toggle", false)
	await process_frame
	if window_btn != null:
		window_text_fullscreen = window_btn.text
	_inject_action("ui_fullscreen_toggle", true)
	await process_frame
	_inject_action("ui_fullscreen_toggle", false)
	await process_frame
	if window_btn != null:
		window_text_restored = window_btn.text
	_inject_action("ui_pause_menu_toggle", true)
	await _wait_physics_ticks(2)
	_inject_action("ui_pause_menu_toggle", false)
	await _wait_physics_ticks(2)
	f11_toggle_ok = (window_text_fullscreen == "Display: Fullscreen") and (window_text_restored == "Display: Windowed (1280x720)")

	# 16D: Verify ResetPositionButton returns EntPlayer to (0, 0, 3.5) and resumes gameplay
	var reset_pos_ok: bool = false
	var reset_btn_nodes: Array[Node] = _scene_root.find_children("ResetPositionButton", "Button", true, false)
	var reset_btn: Button = reset_btn_nodes[0] as Button if not reset_btn_nodes.is_empty() else null
	var pos_after_reset: Vector3 = Vector3.ZERO
	if reset_btn != null:
		_inject_action("ui_pause_menu_toggle", true)
		await _wait_physics_ticks(2)
		_inject_action("ui_pause_menu_toggle", false)
		await process_frame
		reset_btn.pressed.emit()
		await _wait_physics_ticks(2)
		pos_after_reset = _player.global_position
		var paused_after_reset: bool = paused
		var menu_vis_after_reset: bool = pause_menu_ctrl.visible if pause_menu_ctrl != null else false
		reset_pos_ok = (pos_after_reset.distance_to(Vector3(0.0, 0.0, 3.5)) <= 0.05) and (abs(_get_cam_pitch()) <= 0.02) and (not paused_after_reset) and (not menu_vis_after_reset)

	# 16E: Verify NotificationApplicationFocusOut auto-opens ScrPauseMenu
	var focus_out_auto_pause_ok: bool = false
	if pause_menu_ctrl != null:
		_scene_root.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
		await process_frame
		var paused_on_focus_out: bool = paused
		var menu_vis_on_focus_out: bool = pause_menu_ctrl.visible
		focus_out_auto_pause_ok = paused_on_focus_out and menu_vis_on_focus_out
		_inject_action("ui_pause_menu_toggle", true)
		await _wait_physics_ticks(2)
		_inject_action("ui_pause_menu_toggle", false)
		await _wait_physics_ticks(2)

	var all_passed: bool = e2e_suppressed_ok and f1_toggle_ok and f3_telemetry_ok and f11_toggle_ok and reset_pos_ok and focus_out_auto_pause_ok
	return {
		"all_passed": all_passed,
		"e2e_suppressed_ok": e2e_suppressed_ok,
		"e2e_payload": e2e_payload,
		"f1_toggle_ok": f1_toggle_ok,
		"f3_telemetry_ok": f3_telemetry_ok,
		"telemetry_sample": telemetry_sample,
		"f11_toggle_ok": f11_toggle_ok,
		"window_text_fullscreen": window_text_fullscreen,
		"window_text_restored": window_text_restored,
		"reset_pos_ok": reset_pos_ok,
		"pos_after_reset": [pos_after_reset.x, pos_after_reset.y, pos_after_reset.z],
		"focus_out_auto_pause_ok": focus_out_auto_pause_ok,
	}


func _write_report_and_quit(exit_code: int) -> void:
	_done = true
	_release_all_actions()
	var report_path: String = _out_dir.path_join("godot_probe_report.json")
	var fa: FileAccess = FileAccess.open(report_path, FileAccess.WRITE)
	if fa != null:
		fa.store_string(JSON.stringify(_report, "\t"))
		fa.close()
	print("E2E_PROBE_DONE exit_code=", exit_code, " report=", report_path)
	quit(exit_code)
