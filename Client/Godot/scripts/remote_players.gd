extends Node3D

const MAX_VISIBLE_DISTANCE_SQUARED := 19600.0
var local_player: Node3D
var _remote_nodes: Dictionary = {}
var _remote_states: Dictionary = {}
var _refresh_elapsed: float = 0.0


func _process(delta: float) -> void:
	_refresh_elapsed += delta
	if _refresh_elapsed >= 0.4:
		_refresh_elapsed = 0.0
		_refresh_visibility()


func _ready() -> void:
	GameClient.server_message.connect(handle_server_message)
	if not GameClient.latest_world_snapshot.is_empty():
		handle_server_message(GameClient.latest_world_snapshot)


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(handle_server_message):
		GameClient.server_message.disconnect(handle_server_message)


func handle_server_message(message: Dictionary) -> void:
	var kind := str(message.get("type", ""))
	match kind:
		"worldSnapshot":
			_clear_all()
			var players = message.get("players", [])
			if players is Array:
				for player_state in players:
					if player_state is Dictionary:
						_upsert(player_state)
		"playerJoined", "playerMoved", "playerSkinChanged":
			var player_state = message.get("player", {})
			if player_state is Dictionary:
				_upsert(player_state)
		"playerLeft":
			_remove(str(message.get("playerId", "")))
		"propertyTransition":
			_refresh_visibility()


func _upsert(state: Dictionary) -> void:
	var player_id := str(state.get("playerId", ""))
	if player_id.is_empty() or player_id == GameClient.local_player_id:
		return
	_remote_states[player_id] = state
	if not _is_visible_state(state):
		_remove_visual(player_id)
		return
	var remote: Node3D = _remote_nodes.get(player_id)
	if remote == null or not is_instance_valid(remote):
		remote = _make_temporary_remote(str(state.get("displayName", "Remote Player")))
		_remote_nodes[player_id] = remote
	var target_position := Vector3(
		float(state.get("x", 0.0)),
		float(state.get("y", 0.0)),
		float(state.get("z", 0.0))
	)
	remote.global_position = target_position
	remote.rotation.y = deg_to_rad(float(state.get("heading", 0.0)))
	_apply_skin(remote, str(state.get("skinId", "urban_blue")))


func _is_visible_state(state: Dictionary) -> bool:
	if str(state.get("worldId", "main")) != "main" or str(state.get("interiorId", "outdoor")) != "outdoor":
		return false
	if local_player == null:
		return false
	var target := Vector3(float(state.get("x", 0.0)), float(state.get("y", 0.0)), float(state.get("z", 0.0)))
	return local_player.global_position.distance_squared_to(target) <= MAX_VISIBLE_DISTANCE_SQUARED


func _make_temporary_remote(display_name: String) -> Node3D:
	var root := Node3D.new()
	root.name = display_name.validate_node_name() + "_temporary_greybox"
	var mesh_node := MeshInstance3D.new()
	var mesh := CapsuleMesh.new()
	mesh.radius = 0.34
	mesh.height = 1.7
	mesh.radial_segments = 10
	mesh.rings = 3
	mesh_node.mesh = mesh
	mesh_node.position.y = 0.85
	root.add_child(mesh_node)
	add_child(root)
	return root


func _apply_skin(remote: Node3D, skin_id: String) -> void:
	var colors := {
		"urban_blue": Color(0.12, 0.38, 0.72),
		"urban_red": Color(0.68, 0.16, 0.18),
		"forest": Color(0.18, 0.42, 0.25),
		"sand": Color(0.70, 0.55, 0.32),
		"graphite": Color(0.20, 0.23, 0.27),
		"violet": Color(0.40, 0.24, 0.62)
	}
	var mesh_node := remote.get_child(0) as MeshInstance3D
	if mesh_node == null:
		return
	var material := StandardMaterial3D.new()
	material.albedo_color = colors.get(skin_id, colors["urban_blue"])
	mesh_node.material_override = material


func _refresh_visibility() -> void:
	for state in _remote_states.values():
		if state is Dictionary:
			_upsert(state)


func _remove(player_id: String) -> void:
	_remote_states.erase(player_id)
	_remove_visual(player_id)


func _remove_visual(player_id: String) -> void:
	if _remote_nodes.has(player_id):
		var node = _remote_nodes[player_id]
		if is_instance_valid(node):
			node.queue_free()
		_remote_nodes.erase(player_id)


func _clear_all() -> void:
	for player_id in _remote_nodes.keys():
		_remove_visual(str(player_id))
	_remote_states.clear()
