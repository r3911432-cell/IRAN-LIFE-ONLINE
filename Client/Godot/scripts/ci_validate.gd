extends SceneTree

const REQUIRED_SCRIPTS := [
	"res://scripts/game_client.gd",
	"res://scripts/main.gd",
	"res://scripts/player_controller.gd",
	"res://scripts/camera_orbit.gd",
	"res://scripts/touch_controls.gd",
	"res://scripts/network_sync.gd",
	"res://scripts/remote_players.gd",
	"res://scripts/needs_hud.gd",
	"res://scripts/skin_picker.gd",
	"res://scripts/gameplay_services.gd",
	"res://scripts/nearby_chat.gd",
	"res://scripts/phone_panel.gd",
	"res://scripts/finstagram_panel.gd",
	"res://scripts/vehicle_manager.gd",
	"res://scripts/arcade_gear_visual.gd",
	"res://scripts/avatar_visual.gd",
	"res://scripts/property_interior.gd"
]


func _initialize() -> void:
	call_deferred("_validate_scripts")


func _validate_scripts() -> void:
	var failures: Array[String] = []
	for path in REQUIRED_SCRIPTS:
		var script_resource = load(path)
		if script_resource == null:
			failures.append(path)
		elif not script_resource is GDScript:
			failures.append(path + " (not GDScript)")
	if not failures.is_empty():
		push_error("GDScript validation failed: " + ", ".join(failures))
		quit(1)
		return
	print("PASS: all required Godot client scripts parse successfully.")
	quit(0)
