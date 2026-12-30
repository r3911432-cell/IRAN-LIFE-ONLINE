extends CharacterBody3D

@export var move_speed: float = 5.2
@export var acceleration: float = 18.0
@export var rotation_speed: float = 10.0
var touch_controls: TouchControls
@onready var camera_rig: Node3D = $CameraRig
@onready var avatar_visual: Node3D = $AvatarRig


func _physics_process(delta: float) -> void:
	var input_vector := Input.get_vector("move_left", "move_right", "move_forward", "move_back")
	if touch_controls != null:
		var touch_vector := touch_controls.get_move_vector()
		if touch_vector.length() > 0.05:
			input_vector = touch_vector
	var forward := -camera_rig.global_transform.basis.z
	var right := camera_rig.global_transform.basis.x
	forward.y = 0.0
	right.y = 0.0
	forward = forward.normalized()
	right = right.normalized()
	var direction := (right * input_vector.x) + (forward * -input_vector.y)
	if direction.length() > 1.0:
		direction = direction.normalized()
	velocity.x = move_toward(velocity.x, direction.x * move_speed, acceleration * delta)
	velocity.z = move_toward(velocity.z, direction.z * move_speed, acceleration * delta)
	if not is_on_floor():
		velocity.y -= float(ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)) * delta
	else:
		velocity.y = -0.5
	if avatar_visual != null and avatar_visual.has_method("set_moving"):
		avatar_visual.call("set_moving", direction.length() > 0.08)
	if direction.length() > 0.08:
		var target_yaw := atan2(-direction.x, -direction.z)
		rotation.y = lerp_angle(rotation.y, target_yaw, 1.0 - exp(-rotation_speed * delta))
	move_and_slide()
