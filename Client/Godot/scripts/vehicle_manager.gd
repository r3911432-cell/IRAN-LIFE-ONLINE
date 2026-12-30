extends Node3D
class_name VehicleManager

var local_player: CharacterBody3D
var _vehicles: Dictionary = {}
var _vehicle_data: Dictionary = {}
var _vehicle_targets: Dictionary = {}
var _active_vehicle: CharacterBody3D
var _active_vehicle_id := ""
var _controls_layer: CanvasLayer
var _throttle := 0.0
var _steering := 0.0
var _speed := 0.0
var _send_elapsed := 0.0
var _driving := false


func _ready() -> void:
	GameClient.server_message.connect(_on_server_message)
	for vehicle in GameClient.latest_vehicles:
		if vehicle is Dictionary:
			_upsert_vehicle(vehicle)


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _process(delta: float) -> void:
	for network_id in _vehicles.keys():
		if str(network_id) == _active_vehicle_id:
			continue
		var remote_vehicle = _vehicles[network_id] as CharacterBody3D
		var target: Dictionary = _vehicle_targets.get(network_id, {})
		if remote_vehicle == null or target.is_empty():
			continue
		var target_position := Vector3(float(target.get("x", 0.0)), float(target.get("y", 0.0)), float(target.get("z", 0.0)))
		var target_heading := deg_to_rad(float(target.get("heading", 0.0)))
		var blend := 1.0 - exp(-12.0 * delta)
		remote_vehicle.global_position = remote_vehicle.global_position.lerp(target_position, blend)
		remote_vehicle.rotation.y = lerp_angle(remote_vehicle.rotation.y, target_heading, blend)


func _physics_process(delta: float) -> void:
	if not _driving or _active_vehicle == null or not is_instance_valid(_active_vehicle):
		return
	_speed = move_toward(_speed, _throttle * 9.5, (5.0 if _throttle >= 0.0 else 8.0) * delta)
	if absf(_speed) < 0.05:
		_speed = 0.0
	_active_vehicle.rotation.y -= _steering * delta * clampf(absf(_speed) / 5.0, 0.0, 1.0) * signf(_speed)
	var forward := -_active_vehicle.global_transform.basis.z
	_active_vehicle.velocity.x = forward.x * _speed
	_active_vehicle.velocity.z = forward.z * _speed
	if _active_vehicle.is_on_floor():
		_active_vehicle.velocity.y = -0.5
	else:
		_active_vehicle.velocity.y -= float(ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)) * delta
	_active_vehicle.move_and_slide()
	if _active_vehicle.is_on_wall():
		_speed = 0.0
	if local_player != null:
		local_player.global_position = _active_vehicle.global_position + Vector3(0.0, 0.35, 0.0)
		local_player.rotation.y = _active_vehicle.rotation.y
	_send_elapsed += delta
	if _send_elapsed >= 0.1:
		_send_elapsed = 0.0
		var heading := _active_vehicle.rotation.y
		GameClient.send_vehicle_move(_active_vehicle_id, _active_vehicle.global_position, heading)
		GameClient.send_vehicle_occupant_position(local_player.global_position, heading, _active_vehicle_id)


func _on_server_message(message: Dictionary) -> void:
	match str(message.get("type", "")):
		"vehicleSnapshot":
			_clear_vehicles()
			var vehicles = message.get("vehicles", [])
			if vehicles is Array:
				for state in vehicles:
					if state is Dictionary:
						_upsert_vehicle(state)
		"vehicleSpawned", "vehicleMoved":
			var vehicle = message.get("vehicle", {})
			if vehicle is Dictionary:
				_upsert_vehicle(vehicle)
		"vehicleDespawned":
			_remove_vehicle(str(message.get("vehicleNetworkId", "")))
		"vehicleStored":
			if _driving:
				_exit_vehicle()
		"propertyTransition":
			var is_outdoor := str(message.get("interiorId", "outdoor")) == "outdoor"
			for node in _vehicles.values():
				if node is Node3D and is_instance_valid(node):
					node.visible = is_outdoor


func _upsert_vehicle(state: Dictionary) -> void:
	var network_id := str(state.get("vehicleNetworkId", ""))
	if network_id.is_empty():
		return
	var owner_id := str(state.get("ownerPlayerId", ""))
	var vehicle: CharacterBody3D = _vehicles.get(network_id)
	if vehicle == null or not is_instance_valid(vehicle):
		vehicle = _create_greybox_vehicle(str(state.get("vehicleId", "compact_sedan")))
		vehicle.name = "TemporaryGreyboxVehicle_" + network_id.validate_node_name()
		add_child(vehicle)
		_vehicles[network_id] = vehicle
	_vehicle_data[network_id] = state.duplicate(true)
	var incoming_position := Vector3(float(state.get("x", 0.0)), float(state.get("y", 0.0)), float(state.get("z", 0.0)))
	var incoming_heading := deg_to_rad(float(state.get("heading", 0.0)))
	if owner_id == GameClient.local_player_id:
		vehicle.global_position = incoming_position
		vehicle.rotation.y = incoming_heading
	else:
		_vehicle_targets[network_id] = state.duplicate(true)
		if not vehicle.has_meta("remote_initialized"):
			vehicle.global_position = incoming_position
			vehicle.rotation.y = incoming_heading
			vehicle.set_meta("remote_initialized", true)
	vehicle.visible = true
	vehicle.collision_layer = 2 if owner_id == GameClient.local_player_id else 0
	vehicle.collision_mask = 1 if owner_id == GameClient.local_player_id else 0
	if owner_id == GameClient.local_player_id and network_id != _active_vehicle_id:
		_active_vehicle_id = network_id
		_active_vehicle = vehicle
		_enter_vehicle()


func _create_greybox_vehicle(vehicle_id: String) -> CharacterBody3D:
	var root := CharacterBody3D.new()
	root.name = "TemporaryVehicleBody"
	root.floor_snap_length = 0.25
	var collision := CollisionShape3D.new()
	var body_shape := BoxShape3D.new()
	body_shape.size = Vector3(1.9, 1.1, 3.8)
	collision.shape = body_shape
	collision.position.y = 0.55
	root.add_child(collision)
	var palette := {
		"compact_sedan": Color(0.16, 0.38, 0.72),
		"family_sedan": Color(0.70, 0.24, 0.18),
		"utility_pickup": Color(0.30, 0.48, 0.32),
		"city_taxi": Color(0.88, 0.72, 0.16),
		"executive_sedan": Color(0.17, 0.18, 0.22)
	}
	var body := MeshInstance3D.new()
	var body_mesh := BoxMesh.new()
	body_mesh.size = Vector3(1.8, 0.55, 3.7)
	body.mesh = body_mesh
	body.position.y = 0.62
	var paint := StandardMaterial3D.new()
	paint.albedo_color = palette.get(vehicle_id, Color(0.25, 0.32, 0.42))
	body.material_override = paint
	root.add_child(body)

	var cabin := MeshInstance3D.new()
	var cabin_mesh := BoxMesh.new()
	cabin_mesh.size = Vector3(1.45, 0.55, 1.65)
	cabin.mesh = cabin_mesh
	cabin.position = Vector3(0.0, 1.12, -0.12)
	var glass := StandardMaterial3D.new()
	glass.albedo_color = Color(0.12, 0.23, 0.31, 0.8)
	glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	cabin.material_override = glass
	root.add_child(cabin)

	for side in [-1.0, 1.0]:
		for axle in [-1.15, 1.15]:
			var wheel := MeshInstance3D.new()
			var wheel_mesh := CylinderMesh.new()
			wheel_mesh.top_radius = 0.34
			wheel_mesh.bottom_radius = 0.34
			wheel_mesh.height = 0.22
			wheel.mesh = wheel_mesh
			wheel.rotation_degrees.z = 90.0
			wheel.position = Vector3(side * 0.91, 0.34, axle)
			var rubber := StandardMaterial3D.new()
			rubber.albedo_color = Color(0.05, 0.06, 0.07)
			wheel.material_override = rubber
			root.add_child(wheel)
	return root


func _enter_vehicle() -> void:
	if local_player != null:
		local_player.set_meta("in_vehicle", true)
		local_player.set_physics_process(false)
		var sync_node = local_player.get_node_or_null("NetworkSync")
		if sync_node != null:
			sync_node.set_physics_process(false)
		local_player.collision_layer = 0
		var visual = local_player.get_node_or_null("Visual")
		if visual != null:
			visual.visible = false
		var avatar = local_player.get_node_or_null("AvatarRig")
		if avatar != null:
			avatar.visible = false
		var gear = local_player.get_node_or_null("ArcadeGear")
		if gear != null:
			gear.visible = false
		local_player.global_position = _active_vehicle.global_position + Vector3(0.0, 0.35, 0.0)
		local_player.rotation.y = _active_vehicle.rotation.y
	_driving = true
	_speed = 0.0
	_build_controls()


func _build_controls() -> void:
	if _controls_layer != null:
		_controls_layer.queue_free()
	_controls_layer = CanvasLayer.new()
	_controls_layer.layer = 15
	add_child(_controls_layer)
	var panel := PanelContainer.new()
	panel.anchor_left = 1.0
	panel.anchor_right = 1.0
	panel.anchor_top = 1.0
	panel.anchor_bottom = 1.0
	panel.offset_left = -286.0
	panel.offset_right = -12.0
	panel.offset_top = -168.0
	panel.offset_bottom = -12.0
	_controls_layer.add_child(panel)
	var rows := VBoxContainer.new()
	panel.add_child(rows)
	var steering := HBoxContainer.new()
	rows.add_child(steering)
	_add_hold_button(steering, "LEFT", func(value: bool) -> void: _steering = -1.0 if value else 0.0)
	_add_hold_button(steering, "RIGHT", func(value: bool) -> void: _steering = 1.0 if value else 0.0)
	var pedals := HBoxContainer.new()
	rows.add_child(pedals)
	_add_hold_button(pedals, "BRAKE", func(value: bool) -> void: _throttle = -0.35 if value else 0.0)
	_add_hold_button(pedals, "ACCEL", func(value: bool) -> void: _throttle = 1.0 if value else 0.0)
	var exit_button := Button.new()
	exit_button.text = "EXIT CAR"
	exit_button.custom_minimum_size = Vector2(0.0, 42.0)
	exit_button.pressed.connect(_exit_vehicle)
	rows.add_child(exit_button)


func _add_hold_button(parent: HBoxContainer, caption: String, callback: Callable) -> void:
	var button := Button.new()
	button.text = caption
	button.custom_minimum_size = Vector2(116.0, 48.0)
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.button_down.connect(func() -> void: callback.call(true))
	button.button_up.connect(func() -> void: callback.call(false))
	parent.add_child(button)


func _exit_vehicle() -> void:
	if not _driving:
		return
	_driving = false
	_throttle = 0.0
	_steering = 0.0
	_speed = 0.0
	if _active_vehicle != null and is_instance_valid(_active_vehicle) and local_player != null:
		var exit_position := _active_vehicle.global_position + _active_vehicle.global_transform.basis.x * 1.4
		local_player.global_position = Vector3(exit_position.x, 0.0, exit_position.z)
		local_player.rotation.y = _active_vehicle.rotation.y
		local_player.remove_meta("in_vehicle")
		local_player.set_physics_process(true)
		var sync_node = local_player.get_node_or_null("NetworkSync")
		if sync_node != null:
			sync_node.set_physics_process(true)
		local_player.collision_layer = 1
		var visual = local_player.get_node_or_null("Visual")
		if visual != null:
			visual.visible = false
		var avatar = local_player.get_node_or_null("AvatarRig")
		if avatar != null:
			avatar.visible = true
		var gear = local_player.get_node_or_null("ArcadeGear")
		if gear != null:
			gear.visible = true
		GameClient.send_position(local_player.global_position, local_player.rotation.y)
	if _controls_layer != null:
		_controls_layer.queue_free()
		_controls_layer = null
	_active_vehicle_id = ""
	_active_vehicle = null


func _remove_vehicle(network_id: String) -> void:
	if network_id.is_empty():
		return
	if network_id == _active_vehicle_id:
		_exit_vehicle()
	var node = _vehicles.get(network_id)
	if node != null and is_instance_valid(node):
		node.queue_free()
	_vehicles.erase(network_id)
	_vehicle_data.erase(network_id)
	_vehicle_targets.erase(network_id)


func _clear_vehicles() -> void:
	if _driving:
		_exit_vehicle()
	for network_id in _vehicles.keys():
		var node = _vehicles[network_id]
		if is_instance_valid(node):
			node.queue_free()
	_vehicles.clear()
	_vehicle_data.clear()
	_vehicle_targets.clear()
