extends Node3D

# Lightweight animated greybox avatar. This deliberately remains replaceable
# by a licensed, authored San Andreas-style skeleton/GLB model.
var _body: Node3D
var _torso: MeshInstance3D
var _head: MeshInstance3D
var _left_arm: Node3D
var _right_arm: Node3D
var _left_leg: Node3D
var _right_leg: Node3D
var _arm_material: StandardMaterial3D
var _emote := ""
var _emote_time := 0.0
var _moving := false
var _elapsed := 0.0


func _ready() -> void:
	_build_greybox()


func _build_greybox() -> void:
	if _body != null:
		return
	_body = Node3D.new()
	_body.name = "AnimatedGreyboxBody"
	add_child(_body)

	_torso = _make_capsule(_body, 0.27, 0.82, Vector3(0.0, 1.15, 0.0), Color(0.18, 0.34, 0.58))
	_head = _make_sphere(_body, 0.22, Vector3(0.0, 1.78, 0.0), Color(0.72, 0.57, 0.43))

	_left_arm = _make_limb_pivot(_body, Vector3(-0.33, 1.48, 0.0), "LeftArm")
	_right_arm = _make_limb_pivot(_body, Vector3(0.33, 1.48, 0.0), "RightArm")
	_make_capsule(_left_arm, 0.105, 0.68, Vector3(0.0, -0.34, 0.0), Color(0.18, 0.34, 0.58))
	_make_capsule(_right_arm, 0.105, 0.68, Vector3(0.0, -0.34, 0.0), Color(0.18, 0.34, 0.58))

	_left_leg = _make_limb_pivot(_body, Vector3(-0.14, 0.77, 0.0), "LeftLeg")
	_right_leg = _make_limb_pivot(_body, Vector3(0.14, 0.77, 0.0), "RightLeg")
	_make_capsule(_left_leg, 0.125, 0.76, Vector3(0.0, -0.37, 0.0), Color(0.12, 0.15, 0.20))
	_make_capsule(_right_leg, 0.125, 0.76, Vector3(0.0, -0.37, 0.0), Color(0.12, 0.15, 0.20))


func _make_limb_pivot(parent: Node3D, local_position: Vector3, node_name: String) -> Node3D:
	var pivot := Node3D.new()
	pivot.name = node_name
	pivot.position = local_position
	parent.add_child(pivot)
	return pivot


func _make_capsule(parent: Node3D, radius: float, height: float, local_position: Vector3, tint: Color) -> MeshInstance3D:
	var node := MeshInstance3D.new()
	var mesh := CapsuleMesh.new()
	mesh.radius = radius
	mesh.height = height
	mesh.radial_segments = 8
	mesh.rings = 3
	node.mesh = mesh
	node.position = local_position
	var material := StandardMaterial3D.new()
	material.albedo_color = tint
	node.material_override = material
	parent.add_child(node)
	return node


func _make_sphere(parent: Node3D, radius: float, local_position: Vector3, tint: Color) -> MeshInstance3D:
	var node := MeshInstance3D.new()
	var mesh := SphereMesh.new()
	mesh.radius = radius
	mesh.height = radius * 2.0
	mesh.radial_segments = 10
	mesh.rings = 6
	node.mesh = mesh
	node.position = local_position
	var material := StandardMaterial3D.new()
	material.albedo_color = tint
	node.material_override = material
	parent.add_child(node)
	return node


func set_skin(skin_id: String) -> void:
	if _body == null:
		_build_greybox()
	var colors := {
		"urban_blue": Color(0.12, 0.38, 0.72),
		"urban_red": Color(0.68, 0.16, 0.18),
		"forest": Color(0.18, 0.42, 0.25),
		"sand": Color(0.70, 0.55, 0.32),
		"graphite": Color(0.20, 0.23, 0.27),
		"violet": Color(0.40, 0.24, 0.62)
	}
	var tint: Color = colors.get(skin_id, colors["urban_blue"])
	for limb in [_left_arm, _right_arm]:
		var mesh_node := limb.get_child(0) as MeshInstance3D
		if mesh_node != null:
			var material := StandardMaterial3D.new()
			material.albedo_color = tint
			mesh_node.material_override = material
	var torso_material := StandardMaterial3D.new()
	torso_material.albedo_color = tint
	_torso.material_override = torso_material


func set_moving(value: bool) -> void:
	_moving = value


func play_emote(emote_id: String) -> void:
	if emote_id not in ["sit", "stand", "wave", "greet", "clap", "cheer", "dance", "point"]:
		return
	if emote_id == "stand":
		_emote = ""
		_emote_time = 0.0
		return
	_emote = emote_id
	_emote_time = 1.25 if emote_id != "sit" else 0.0


func _process(delta: float) -> void:
	if _body == null:
		return
	_elapsed += delta
	if _emote != "sit" and _emote_time > 0.0:
		_emote_time = maxf(0.0, _emote_time - delta)
		if _emote_time == 0.0:
			_emote = ""

	var left_arm := 0.0
	var right_arm := 0.0
	var left_leg := 0.0
	var right_leg := 0.0
	var body_y := 0.0
	var body_sway := 0.0
	var torso_pitch := 0.0

	if _emote == "sit":
		body_y = -0.20
		torso_pitch = -0.16
		left_leg = -1.08
		right_leg = -1.08
		left_arm = -0.25
		right_arm = 0.25
	elif _emote == "wave" or _emote == "greet":
		right_arm = -2.35 + sin(_elapsed * 13.0) * 0.22
		left_arm = 0.10
	elif _emote == "clap":
		left_arm = 0.82 + sin(_elapsed * 17.0) * 0.18
		right_arm = -0.82 - sin(_elapsed * 17.0) * 0.18
	elif _emote == "cheer":
		left_arm = 2.45
		right_arm = -2.45
	elif _emote == "dance":
		left_arm = 1.2 + sin(_elapsed * 8.0) * 0.55
		right_arm = -1.2 - sin(_elapsed * 8.0) * 0.55
		body_sway = sin(_elapsed * 5.0) * 0.35
	elif _emote == "point":
		right_arm = -1.65
	elif _moving:
		left_leg = sin(_elapsed * 10.0) * 0.55
		right_leg = -left_leg
		left_arm = -left_leg * 0.65
		right_arm = -right_leg * 0.65

	var walk_bob := absf(sin(_elapsed * 10.0)) * 0.035 if (_moving and _emote.is_empty()) else 0.0
	_body.position.y = lerpf(_body.position.y, body_y + walk_bob, 1.0 - exp(-12.0 * delta))
	_body.rotation.y = lerp_angle(_body.rotation.y, body_sway, 1.0 - exp(-10.0 * delta))
	_torso.rotation.x = lerp_angle(_torso.rotation.x, torso_pitch, 1.0 - exp(-12.0 * delta))
	_left_arm.rotation.z = lerp_angle(_left_arm.rotation.z, left_arm, 1.0 - exp(-14.0 * delta))
	_right_arm.rotation.z = lerp_angle(_right_arm.rotation.z, right_arm, 1.0 - exp(-14.0 * delta))
	_left_leg.rotation.x = lerp_angle(_left_leg.rotation.x, left_leg, 1.0 - exp(-14.0 * delta))
	_right_leg.rotation.x = lerp_angle(_right_leg.rotation.x, right_leg, 1.0 - exp(-14.0 * delta))
