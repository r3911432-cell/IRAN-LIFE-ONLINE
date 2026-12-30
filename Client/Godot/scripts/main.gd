extends Node3D

const PLAYER_SCENE: PackedScene = preload("res://scenes/player.tscn")
const TOUCH_SCRIPT = preload("res://scripts/touch_controls.gd")
const HUD_SCRIPT = preload("res://scripts/needs_hud.gd")
const SKIN_PICKER_SCRIPT = preload("res://scripts/skin_picker.gd")
const REMOTE_PLAYERS_SCRIPT = preload("res://scripts/remote_players.gd")
const GAMEPLAY_SERVICES_SCRIPT = preload("res://scripts/gameplay_services.gd")
const NEARBY_CHAT_SCRIPT = preload("res://scripts/nearby_chat.gd")
const PHONE_PANEL_SCRIPT = preload("res://scripts/phone_panel.gd")
const FINSTAGRAM_PANEL_SCRIPT = preload("res://scripts/finstagram_panel.gd")
const VEHICLE_MANAGER_SCRIPT = preload("res://scripts/vehicle_manager.gd")
const PROPERTY_INTERIOR_SCRIPT = preload("res://scripts/property_interior.gd")

var _register_mode := false
var _url_input: LineEdit
var _username_input: LineEdit
var _display_name_input: LineEdit
var _password_input: LineEdit
var _status_label: Label
var _submit_button: Button
var _display_row: HBoxContainer
var _auth_layer: CanvasLayer
var _game_ui_layer: CanvasLayer
var _player: CharacterBody3D
var _touch_controls: TouchControls
var _city_root: Node3D
var _property_interior: Node3D


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _ready() -> void:
	_create_prototype_world()
	_build_auth_ui()
	GameClient.connection_error.connect(_on_connection_error)
	GameClient.game_disconnected.connect(_on_game_disconnected)
	GameClient.server_message.connect(_on_server_message)


func _create_prototype_world() -> void:
	_city_root = Node3D.new()
	_city_root.name = "TemporaryCityGreybox"
	add_child(_city_root)

	var environment_node := WorldEnvironment.new()
	var world_env := Environment.new()
	world_env.background_mode = Environment.BG_SKY
	world_env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	world_env.ambient_light_color = Color(0.42, 0.48, 0.58)
	world_env.ambient_light_energy = 0.65
	environment_node.environment = world_env
	add_child(environment_node)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-48.0, -28.0, 0.0)
	sun.light_energy = 1.0
	add_child(sun)

	var ground := StaticBody3D.new()
	ground.name = "TemporaryGreyboxGround"
	var shape_node := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(600.0, 0.5, 600.0)
	shape_node.shape = box
	shape_node.position.y = -0.25
	ground.add_child(shape_node)
	var mesh_node := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(600.0, 600.0)
	mesh_node.mesh = plane
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(0.22, 0.25, 0.24)
	material.roughness = 1.0
	mesh_node.material_override = material
	ground.add_child(mesh_node)
	_city_root.add_child(ground)

	_add_location_marker("MISSION BOARD", Vector3(0.0, 0.0, 0.0), Color(0.95, 0.82, 0.32))
	_add_location_marker("GENERAL STORE", Vector3(20.0, 0.0, 20.0), Color(0.95, 0.66, 0.20))
	_add_location_marker("ARCADE GEAR SHOP", Vector3(45.0, 0.0, 20.0), Color(0.20, 0.88, 0.92))
	_add_location_marker("CAR DEALERSHIP", Vector3(5.0, 0.0, 7.0), Color(0.24, 0.72, 0.42))
	_add_location_marker("ESTATE OFFICE", Vector3(-5.0, 0.0, -7.0), Color(0.72, 0.54, 0.92))
	_add_location_marker("DRIVING SCHOOL", Vector3(-60.0, 0.0, 45.0), Color(0.26, 0.70, 0.96))
	_add_location_marker("TEST 1", Vector3(-40.0, 0.0, 45.0), Color(0.96, 0.85, 0.25))
	_add_location_marker("TEST 2", Vector3(-20.0, 0.0, 65.0), Color(0.96, 0.85, 0.25))
	_add_location_marker("TEST 3", Vector3(0.0, 0.0, 85.0), Color(0.96, 0.85, 0.25))
	_add_location_marker("POLICE SERVICE", Vector3(-110.0, 0.0, 110.0), Color(0.35, 0.58, 0.95))
	_add_location_marker("STUDIO APARTMENT ENTRANCE", Vector3(-45.0, 0.0, 20.0), Color(0.78, 0.66, 0.44))
	_add_location_marker("FAMILY HOUSE ENTRANCE", Vector3(-65.0, 0.0, 20.0), Color(0.78, 0.66, 0.44))
	_add_location_marker("GARDEN VILLA ENTRANCE", Vector3(-85.0, 0.0, 20.0), Color(0.78, 0.66, 0.44))


func _add_location_marker(caption: String, world_position: Vector3, tint: Color) -> void:
	var marker := Node3D.new()
	marker.name = caption.validate_node_name() + "_temporary_marker"
	marker.position = world_position
	var pad := MeshInstance3D.new()
	var pad_mesh := CylinderMesh.new()
	pad_mesh.top_radius = 1.8
	pad_mesh.bottom_radius = 1.8
	pad_mesh.height = 0.16
	pad.mesh = pad_mesh
	pad.position.y = 0.08
	var material := StandardMaterial3D.new()
	material.albedo_color = tint
	material.emission_enabled = true
	material.emission = tint * 0.35
	pad.material_override = material
	marker.add_child(pad)
	var label := Label3D.new()
	label.text = caption
	label.position.y = 2.2
	label.font_size = 48
	label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	label.modulate = tint
	marker.add_child(label)
	_city_root.add_child(marker)


func _build_auth_ui() -> void:
	print("[IRAN-LIFE] Building login UI")
	_auth_layer = CanvasLayer.new()
	_auth_layer.layer = 10
	add_child(_auth_layer)

	var root := Control.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_auth_layer.add_child(root)

	var shade := ColorRect.new()
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	shade.color = Color(0.015, 0.025, 0.04, 0.88)
	shade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(shade)

	# ScrollContainer keeps the complete login form reachable on short/compact phones.
	var scroll := ScrollContainer.new()
	scroll.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	scroll.follow_focus = true
	root.add_child(scroll)

	var center := CenterContainer.new()
	center.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	center.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.add_child(center)

	var panel := PanelContainer.new()
	var viewport_width := get_viewport().get_visible_rect().size.x
	var panel_width := minf(460.0, maxf(280.0, viewport_width - 32.0))
	panel.custom_minimum_size = Vector2(panel_width, 0.0)
	panel.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	var panel_style := StyleBoxFlat.new()
	panel_style.bg_color = Color(0.035, 0.055, 0.075, 0.98)
	panel_style.border_color = Color(0.19, 0.33, 0.43)
	panel_style.set_border_width_all(2)
	panel_style.set_corner_radius_all(14)
	panel_style.content_margin_left = 22
	panel_style.content_margin_right = 22
	panel_style.content_margin_top = 22
	panel_style.content_margin_bottom = 22
	panel.add_theme_stylebox_override("panel", panel_style)
	center.add_child(panel)

	var stack := VBoxContainer.new()
	stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	stack.add_theme_constant_override("separation", 12)
	panel.add_child(stack)

	var title := Label.new()
	title.text = "IRAN-LIFE-ONLINE"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 28)
	stack.add_child(title)

	var subtitle := Label.new()
	subtitle.text = "ISFAHAN ONLINE CITY  •  GODOT CLIENT PILOT"
	subtitle.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	subtitle.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	subtitle.modulate = Color(0.62, 0.76, 0.86)
	subtitle.add_theme_font_size_override("font_size", 12)
	stack.add_child(subtitle)

	print("[IRAN-LIFE] Login UI: creating server field")
	_url_input = _make_input("HTTPS game server address")
	var client_node := get_node_or_null("/root/GameClient")
	if client_node != null:
		_url_input.text = str(client_node.get("api_base_url"))
	stack.add_child(_url_input)

	print("[IRAN-LIFE] Login UI: creating username field")
	_username_input = _make_input("Username (3–24 letters, numbers, underscores)")
	stack.add_child(_username_input)

	_display_row = HBoxContainer.new()
	_display_row.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_display_name_input = _make_input("Display name (2–20 characters)")
	_display_row.add_child(_display_name_input)
	stack.add_child(_display_row)
	_display_row.visible = false

	_password_input = _make_input("Password (12–128 characters)")
	_password_input.secret = true
	stack.add_child(_password_input)

	_submit_button = Button.new()
	_submit_button.text = "LOGIN"
	_submit_button.custom_minimum_size.y = 48
	_submit_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_submit_button.pressed.connect(_on_submit_pressed)
	stack.add_child(_submit_button)

	var mode_button := Button.new()
	mode_button.text = "Create a new account"
	mode_button.flat = true
	mode_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	mode_button.pressed.connect(_toggle_register_mode)
	stack.add_child(mode_button)

	_status_label = Label.new()
	_status_label.text = "Private prototype. Enter your server URL to connect."
	_status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status_label.add_theme_font_size_override("font_size", 13)
	_status_label.modulate = Color(0.78, 0.84, 0.9)
	stack.add_child(_status_label)
	print("[IRAN-LIFE] Login UI ready")


func _make_input(hint: String) -> LineEdit:
	var field := LineEdit.new()
	field.placeholder_text = hint
	field.custom_minimum_size.y = 44
	field.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	return field


func _toggle_register_mode() -> void:
	_register_mode = not _register_mode
	_display_row.visible = _register_mode
	_submit_button.text = "CREATE ACCOUNT" if _register_mode else "LOGIN"


func _on_submit_pressed() -> void:
	_submit_button.disabled = true
	_status_label.text = "Connecting to account service..."
	if not GameClient.set_server_url(_url_input.text):
		_submit_button.disabled = false
		return
	var result: Dictionary
	if _register_mode:
		result = await GameClient.register_account(
			_username_input.text,
			_display_name_input.text,
			_password_input.text
		)
	else:
		result = await GameClient.login_account(
			_username_input.text,
			_password_input.text
		)
	if result.has("error"):
		_status_label.text = "Account error: " + str(result["error"])
		_submit_button.disabled = false
		return
	_status_label.text = "Account accepted. Joining the city..."
	var joined: bool = await GameClient.connect_game()
	if not joined:
		_status_label.text = "Account is valid, but game connection failed. Check the server."
		_submit_button.disabled = false
		return
	_enter_world()


func _enter_world() -> void:
	_auth_layer.visible = false
	_player = PLAYER_SCENE.instantiate() as CharacterBody3D
	_player.name = "LocalPlayer"
	add_child(_player)

	_game_ui_layer = CanvasLayer.new()
	_game_ui_layer.layer = 5
	add_child(_game_ui_layer)

	var controls_node := Control.new()
	controls_node.set_script(TOUCH_SCRIPT)
	controls_node.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	controls_node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_game_ui_layer.add_child(controls_node)
	_touch_controls = controls_node as TouchControls
	_player.set("touch_controls", _touch_controls)
	var camera_rig: Node = _player.get_node("CameraRig")
	camera_rig.set("touch_controls", _touch_controls)

	var remote_players := Node3D.new()
	remote_players.name = "RemotePlayers"
	remote_players.set_script(REMOTE_PLAYERS_SCRIPT)
	remote_players.set("local_player", _player)
	add_child(remote_players)

	var hud := CanvasLayer.new()
	hud.set_script(HUD_SCRIPT)
	hud.layer = 8
	add_child(hud)

	var picker := Control.new()
	picker.set_script(SKIN_PICKER_SCRIPT)
	picker.set("local_player", _player)
	picker.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	picker.mouse_filter = Control.MOUSE_FILTER_STOP
	var picker_layer := CanvasLayer.new()
	picker_layer.layer = 12
	picker_layer.add_child(picker)
	add_child(picker_layer)

	var services := Control.new()
	services.set_script(GAMEPLAY_SERVICES_SCRIPT)
	services.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_game_ui_layer.add_child(services)

	var nearby_chat := Control.new()
	nearby_chat.set_script(NEARBY_CHAT_SCRIPT)
	nearby_chat.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_game_ui_layer.add_child(nearby_chat)

	var phone_panel := Control.new()
	phone_panel.set_script(PHONE_PANEL_SCRIPT)
	phone_panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_game_ui_layer.add_child(phone_panel)

	var finstagram_panel := Control.new()
	finstagram_panel.set_script(FINSTAGRAM_PANEL_SCRIPT)
	finstagram_panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_game_ui_layer.add_child(finstagram_panel)

	var vehicle_manager := Node3D.new()
	vehicle_manager.name = "VehicleManager"
	vehicle_manager.set_script(VEHICLE_MANAGER_SCRIPT)
	vehicle_manager.set("local_player", _player)
	add_child(vehicle_manager)


func _on_server_message(message: Dictionary) -> void:
	if str(message.get("type", "")) != "propertyTransition":
		return
	var action := str(message.get("action", ""))
	var destination := Vector3(
		float(message.get("x", 0.0)),
		float(message.get("y", 0.0)),
		float(message.get("z", 0.0))
	)
	if _player != null and is_instance_valid(_player):
		_player.global_position = destination
		_player.rotation.y = deg_to_rad(float(message.get("heading", 0.0)))
	if action == "enter":
		_city_root.visible = false
		if _property_interior != null and is_instance_valid(_property_interior):
			_property_interior.queue_free()
		_property_interior = Node3D.new()
		_property_interior.set_script(PROPERTY_INTERIOR_SCRIPT)
		add_child(_property_interior)
		_property_interior.call("configure", str(message.get("propertyId", "studio_apartment")))
	elif action == "exit":
		if _property_interior != null and is_instance_valid(_property_interior):
			_property_interior.queue_free()
		_property_interior = null
		_city_root.visible = true


func _on_connection_error(message: String) -> void:
	if is_instance_valid(_status_label) and _auth_layer.visible:
		_status_label.text = message


func _on_game_disconnected(reason: String) -> void:
	if _auth_layer != null:
		_auth_layer.visible = true
	if _property_interior != null and is_instance_valid(_property_interior):
		_property_interior.queue_free()
		_property_interior = null
	if _city_root != null:
		_city_root.visible = true
	if is_instance_valid(_status_label):
		_status_label.text = "Disconnected: " + reason
