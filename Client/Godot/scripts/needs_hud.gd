extends CanvasLayer

var _health_bar: ProgressBar
var _hunger_bar: ProgressBar
var _thirst_bar: ProgressBar
var _health_value: Label
var _hunger_value: Label
var _thirst_value: Label


func _ready() -> void:
	_build_ui()
	GameClient.server_message.connect(_on_server_message)
	if not GameClient.latest_inventory.is_empty():
		_set_vitals(GameClient.latest_inventory)


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _build_ui() -> void:
	var root := Control.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)

	var panel := PanelContainer.new()
	panel.position = Vector2(18.0, 18.0)
	panel.custom_minimum_size = Vector2(290.0, 142.0)
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.025, 0.045, 0.065, 0.86)
	style.border_color = Color(0.2, 0.32, 0.42, 0.9)
	style.set_border_width_all(1)
	style.set_corner_radius_all(10)
	style.content_margin_left = 14
	style.content_margin_right = 14
	style.content_margin_top = 10
	style.content_margin_bottom = 10
	panel.add_theme_stylebox_override("panel", style)
	root.add_child(panel)

	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 5)
	panel.add_child(rows)

	var heading := Label.new()
	heading.text = "PLAYER STATUS"
	heading.add_theme_font_size_override("font_size", 15)
	rows.add_child(heading)

	_health_bar = _add_meter(rows, "HEALTH", Color(0.82, 0.22, 0.25))
	_hunger_bar = _add_meter(rows, "HUNGER", Color(0.91, 0.60, 0.20))
	_thirst_bar = _add_meter(rows, "THIRST", Color(0.20, 0.62, 0.88))
	_health_value = rows.get_child(1).get_node("Value") as Label
	_hunger_value = rows.get_child(2).get_node("Value") as Label
	_thirst_value = rows.get_child(3).get_node("Value") as Label
	_set_vitals({})


func _add_meter(parent: VBoxContainer, title: String, tint: Color) -> ProgressBar:
	var row := HBoxContainer.new()
	row.name = title
	row.add_theme_constant_override("separation", 8)
	parent.add_child(row)
	var label := Label.new()
	label.text = title
	label.custom_minimum_size.x = 62
	label.add_theme_font_size_override("font_size", 12)
	row.add_child(label)
	var bar := ProgressBar.new()
	bar.name = "Meter"
	bar.min_value = 0
	bar.max_value = 100
	bar.value = 0
	bar.show_percentage = false
	bar.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bar.custom_minimum_size.y = 16
	row.add_child(bar)
	var fill := StyleBoxFlat.new()
	fill.bg_color = tint
	fill.set_corner_radius_all(4)
	bar.add_theme_stylebox_override("fill", fill)
	var background := StyleBoxFlat.new()
	background.bg_color = Color(0.14, 0.18, 0.22)
	background.set_corner_radius_all(4)
	bar.add_theme_stylebox_override("background", background)
	var value := Label.new()
	value.name = "Value"
	value.text = "--"
	value.custom_minimum_size.x = 34
	value.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	value.add_theme_font_size_override("font_size", 12)
	row.add_child(value)
	return bar


func _on_server_message(message: Dictionary) -> void:
	if str(message.get("type", "")) == "inventoryState":
		var inventory = message.get("inventory", {})
		if inventory is Dictionary:
			_set_vitals(inventory)
			var local_player = get_tree().root.find_child("LocalPlayer", true, false)
			if local_player != null:
				var flashlight = local_player.get_node_or_null("Flashlight")
				if flashlight != null:
					flashlight.visible = bool(inventory.get("flashlightEnabled", false))


func _set_vitals(inventory: Dictionary) -> void:
	_set_meter(_health_bar, _health_value, inventory.get("health", -1))
	_set_meter(_hunger_bar, _hunger_value, inventory.get("hunger", -1))
	_set_meter(_thirst_bar, _thirst_value, inventory.get("hydration", inventory.get("thirst", -1)))


func _set_meter(bar: ProgressBar, label: Label, raw_value: Variant) -> void:
	if bar == null or label == null:
		return
	var amount := int(raw_value)
	if amount < 0:
		bar.value = 0
		label.text = "--"
	else:
		amount = clampi(amount, 0, 100)
		bar.value = amount
		label.text = str(amount)
