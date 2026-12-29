extends Control
class_name TouchControls

@export var joystick_radius: float = 92.0
@export var look_sensitivity: float = 0.004
var move_vector := Vector2.ZERO
var _left_finger := -1
var _right_finger := -1
var _joystick_origin := Vector2.ZERO
var _joystick_point := Vector2.ZERO
var _look_delta := Vector2.ZERO


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_process_input(true)
	queue_redraw()


func _input(event: InputEvent) -> void:
	var screen_size := get_viewport_rect().size
	if event is InputEventScreenTouch:
		if event.pressed:
			if event.position.x < screen_size.x * 0.42 and _left_finger == -1:
				_left_finger = event.index
				_joystick_origin = event.position
				_joystick_point = event.position
				move_vector = Vector2.ZERO
				queue_redraw()
			elif event.position.x >= screen_size.x * 0.42 and _right_finger == -1:
				_right_finger = event.index
		else:
			if event.index == _left_finger:
				_left_finger = -1
				move_vector = Vector2.ZERO
				queue_redraw()
			if event.index == _right_finger:
				_right_finger = -1
	elif event is InputEventScreenDrag:
		if event.index == _left_finger:
			_joystick_point = event.position
			var pointer_delta: Vector2 = event.position - _joystick_origin
			move_vector = Vector2(pointer_delta.x, pointer_delta.y).limit_length(joystick_radius) / joystick_radius
			queue_redraw()
		elif event.index == _right_finger:
			_look_delta += event.relative
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.pressed and event.position.x >= screen_size.x * 0.42:
			_right_finger = -2
		elif not event.pressed and _right_finger == -2:
			_right_finger = -1
	elif event is InputEventMouseMotion and _right_finger == -2 and Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
		_look_delta += event.relative * 1.8


func consume_look_delta() -> Vector2:
	var value := _look_delta
	_look_delta = Vector2.ZERO
	return value


func get_move_vector() -> Vector2:
	return move_vector


func _draw() -> void:
	var size := get_viewport_rect().size
	if _left_finger == -1:
		var home := Vector2(130.0, size.y - 135.0)
		draw_circle(home, joystick_radius, Color(0.07, 0.10, 0.14, 0.20))
		draw_arc(home, joystick_radius, 0.0, TAU, 48, Color(0.65, 0.76, 0.86, 0.26), 3.0)
	else:
		draw_circle(_joystick_origin, joystick_radius, Color(0.07, 0.10, 0.14, 0.32))
		draw_arc(_joystick_origin, joystick_radius, 0.0, TAU, 48, Color(0.65, 0.76, 0.86, 0.55), 3.0)
		draw_circle(_joystick_point, 34.0, Color(0.40, 0.66, 0.88, 0.72))
