extends Node

@export var send_interval: float = 0.1
@export var position_threshold: float = 0.025
var _elapsed: float = 0.0
var _last_position := Vector3.ZERO
var _last_heading: float = 0.0
var _has_sent := false


func _ready() -> void:
	GameClient.game_connected.connect(_on_connected)
	GameClient.server_message.connect(_on_server_message)


func _exit_tree() -> void:
	if GameClient.game_connected.is_connected(_on_connected):
		GameClient.game_connected.disconnect(_on_connected)
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _on_connected() -> void:
	_elapsed = send_interval
	_has_sent = false


func _physics_process(delta: float) -> void:
	if not GameClient.is_game_connected:
		return
	if get_parent() != null and get_parent().has_meta("in_vehicle") and bool(get_parent().get_meta("in_vehicle")):
		return
	_elapsed += delta
	if _elapsed < send_interval:
		return
	_elapsed = 0.0
	var player := get_parent() as Node3D
	if player == null:
		return
	var current_position := player.global_position
	var current_heading := player.rotation.y
	if _has_sent and current_position.distance_squared_to(_last_position) < position_threshold * position_threshold and absf(wrapf(current_heading - _last_heading, -PI, PI)) < deg_to_rad(0.5):
		return
	if GameClient.send_position(current_position, current_heading):
		_last_position = current_position
		_last_heading = current_heading
		_has_sent = true


func _on_server_message(message: Dictionary) -> void:
	if str(message.get("type", "")) != "positionCorrected":
		return
	var player := get_parent() as Node3D
	if player == null:
		return
	player.global_position = Vector3(
		float(message.get("x", 0.0)),
		float(message.get("y", 0.0)),
		float(message.get("z", 0.0))
	)
	player.rotation.y = deg_to_rad(float(message.get("heading", 0.0)))
	_last_position = player.global_position
	_last_heading = player.rotation.y
	_has_sent = true
