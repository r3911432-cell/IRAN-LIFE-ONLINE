extends Node3D

@export var target_height: float = 1.35
@export var sensitivity: float = 0.004
@export var min_pitch_degrees: float = -18.0
@export var max_pitch_degrees: float = 62.0
@export var follow_sharpness: float = 14.0
var touch_controls: TouchControls
var _yaw: float = 0.0
var _pitch: float = deg_to_rad(12.0)


func _ready() -> void:
	if get_parent() is Node3D:
		_yaw = (get_parent() as Node3D).rotation.y
	_update_transform(1.0)


func _process(delta: float) -> void:
	if get_parent() is Node3D:
		var target := get_parent() as Node3D
		global_position = global_position.lerp(
			target.global_position + Vector3.UP * target_height,
			1.0 - exp(-follow_sharpness * delta)
		)
	if touch_controls != null:
		var look := touch_controls.consume_look_delta()
		_yaw -= look.x * sensitivity
		_pitch = clampf(_pitch - look.y * sensitivity, deg_to_rad(min_pitch_degrees), deg_to_rad(max_pitch_degrees))
	_update_transform(delta)


func _update_transform(_delta: float) -> void:
	rotation = Vector3(_pitch, _yaw, 0.0)
