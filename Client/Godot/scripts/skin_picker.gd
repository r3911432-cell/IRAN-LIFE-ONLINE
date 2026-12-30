extends Control

const SKINS := [
	{"id": "urban_blue", "label": "URBAN BLUE", "color": Color(0.12, 0.38, 0.72)},
	{"id": "urban_red", "label": "URBAN RED", "color": Color(0.68, 0.16, 0.18)},
	{"id": "forest", "label": "FOREST", "color": Color(0.18, 0.42, 0.25)},
	{"id": "sand", "label": "SAND", "color": Color(0.70, 0.55, 0.32)},
	{"id": "graphite", "label": "GRAPHITE", "color": Color(0.20, 0.23, 0.27)},
	{"id": "violet", "label": "VIOLET", "color": Color(0.40, 0.24, 0.62)}
]

var _selected_id := "urban_blue"
var _status: Label
var local_player: Node3D


func _ready() -> void:
	_build_picker()
	GameClient.server_message.connect(_on_server_message)


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _build_picker() -> void:
	var shade := ColorRect.new()
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	shade.color = Color(0.01, 0.02, 0.035, 0.78)
	add_child(shade)

	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)

	var panel := PanelContainer.new()
	panel.custom_minimum_size = Vector2(420.0, 450.0)
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.035, 0.055, 0.075, 0.98)
	style.border_color = Color(0.20, 0.36, 0.48)
	style.set_border_width_all(2)
	style.set_corner_radius_all(12)
	style.content_margin_left = 20
	style.content_margin_right = 20
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)

	var stack := VBoxContainer.new()
	stack.add_theme_constant_override("separation", 9)
	panel.add_child(stack)
	var title := Label.new()
	title.text = "CHOOSE YOUR CHARACTER"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 21)
	stack.add_child(title)

	for skin in SKINS:
		var button := Button.new()
		button.text = str(skin["label"])
		button.custom_minimum_size.y = 38
		var button_style := StyleBoxFlat.new()
		button_style.bg_color = skin["color"]
		button_style.set_corner_radius_all(6)
		button.add_theme_stylebox_override("normal", button_style)
		button.pressed.connect(_select_skin.bind(str(skin["id"])))
		stack.add_child(button)

	_status = Label.new()
	_status.text = "Pick a look, then save it to your account."
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	stack.add_child(_status)

	var confirm := Button.new()
	confirm.text = "SAVE SKIN & ENTER WORLD"
	confirm.custom_minimum_size.y = 46
	confirm.pressed.connect(_confirm_selection)
	stack.add_child(confirm)


func _select_skin(skin_id: String) -> void:
	_selected_id = skin_id
	_apply_local_preview(skin_id)
	_status.text = "Selected: " + skin_id.replace("_", " ").to_upper()


func _confirm_selection() -> void:
	if not GameClient.is_game_connected:
		_status.text = "Game connection is not active."
		return
	if not GameClient.send_skin(_selected_id):
		_status.text = "Could not send the skin selection. Try again."
		return
	_status.text = "Saving appearance to your account..."


func _apply_local_preview(skin_id: String) -> void:
	if local_player == null:
		return
	var avatar := local_player.get_node_or_null("AvatarRig")
	if avatar != null and avatar.has_method("set_skin"):
		avatar.call("set_skin", skin_id)
	var visual := local_player.get_node_or_null("Visual") as MeshInstance3D
	if visual != null:
		for skin in SKINS:
			if str(skin["id"]) == skin_id:
				var material := StandardMaterial3D.new()
				material.albedo_color = skin["color"]
				visual.material_override = material
				return


func _on_server_message(message: Dictionary) -> void:
	if str(message.get("type", "")) == "skinUpdated":
		_apply_local_preview(_selected_id)
		visible = false
