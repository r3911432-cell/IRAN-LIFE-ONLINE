extends Control
class_name PhonePanel

var _toggle: Button
var _panel: PanelContainer
var _number_input: LineEdit
var _status: Label
var _call_id := ""


func _ready() -> void:
	name = "PhonePanel"
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	GameClient.server_message.connect(_on_server_message)
	_build_ui()


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _build_ui() -> void:
	_toggle = Button.new()
	_toggle.text = "PHONE"
	_toggle.custom_minimum_size = Vector2(124.0, 44.0)
	_toggle.anchor_left = 0.0
	_toggle.anchor_right = 0.0
	_toggle.anchor_top = 0.0
	_toggle.anchor_bottom = 0.0
	_toggle.offset_left = 16.0
	_toggle.offset_right = 140.0
	_toggle.offset_top = 170.0
	_toggle.offset_bottom = 214.0
	_toggle.mouse_filter = Control.MOUSE_FILTER_STOP
	_toggle.pressed.connect(_toggle_panel)
	add_child(_toggle)

	_panel = PanelContainer.new()
	_panel.anchor_left = 0.0
	_panel.anchor_right = 0.0
	_panel.anchor_top = 1.0
	_panel.anchor_bottom = 1.0
	_panel.offset_left = 12.0
	_panel.offset_right = 342.0
	_panel.offset_top = -510.0
	_panel.offset_bottom = -72.0
	_panel.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_panel)

	var scroll := ScrollContainer.new()
	_panel.add_child(scroll)
	var stack := VBoxContainer.new()
	stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(stack)

	var title := Label.new()
	title.text = "ISFAHAN MOBILE NETWORK"
	title.add_theme_font_size_override("font_size", 17)
	stack.add_child(title)

	_add_button(stack, "Sync SIM status", func() -> void: _send(GameClient.send_phone_action("sync"), "SIM status requested."))
	_add_button(stack, "Activate SIM (at Chaharbagh shop)", func() -> void: _send(GameClient.send_phone_action("buySim"), "SIM activation requested."))
	_number_input = LineEdit.new()
	_number_input.placeholder_text = "ISF-123-4567"
	_number_input.custom_minimum_size.y = 42.0
	stack.add_child(_number_input)
	_add_button(stack, "Call number", _call_number)
	_add_button(stack, "Accept incoming call", func() -> void: _call_action("accept"))
	_add_button(stack, "Decline incoming call", func() -> void: _call_action("decline"))
	_add_button(stack, "Hang up", func() -> void: _call_action("hangup"))
	_add_button(stack, "Open Finstagram", _open_finstagram)

	var note := Label.new()
	note.text = "Call signalling only. Live phone audio is not connected in this build."
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note.add_theme_color_override("font_color", Color(1.0, 0.75, 0.42))
	stack.add_child(note)

	_status = Label.new()
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	stack.add_child(_status)
	_panel.visible = false


func _add_button(parent: VBoxContainer, caption: String, callback: Callable) -> void:
	var button := Button.new()
	button.text = caption
	button.custom_minimum_size.y = 42.0
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.pressed.connect(callback)
	parent.add_child(button)


func _toggle_panel() -> void:
	_panel.visible = not _panel.visible
	if _panel.visible:
		_send(GameClient.send_phone_action("sync"), "Phone sync requested.")


func _send(accepted: bool, success_message: String) -> void:
	_status.text = success_message if accepted else "Not sent. Join the game first."


func _call_number() -> void:
	var number := _number_input.text.strip_edges().to_upper()
	if number.is_empty():
		_status.text = "Enter the other player's in-game ISF number."
		return
	_send(GameClient.send_phone_action("call", {"phoneNumber": number}), "Call request sent.")


func _call_action(action: String) -> void:
	if _call_id.is_empty():
		_status.text = "No active or incoming call."
		return
	_send(GameClient.send_phone_action(action, {"callId": _call_id}), action.capitalize() + " request sent.")


func _open_finstagram() -> void:
	var panel = get_tree().root.find_child("FinstagramPanel", true, false)
	if panel != null and panel.has_method("open_panel"):
		panel.open_panel()
		_panel.visible = false
	else:
		_status.text = "Finstagram panel is not available."


func _on_server_message(message: Dictionary) -> void:
	var kind := str(message.get("type", ""))
	match kind:
		"phoneState":
			_status.text = "SIM: " + str(message.get("phoneNumber", "not activated")) if bool(message.get("hasSim", false)) else "SIM not activated. Visit the mobile-network shop."
		"phoneCallRinging":
			_call_id = str(message.get("callId", ""))
			_status.text = "Calling " + str(message.get("displayName", message.get("phoneNumber", "player"))) + "."
		"phoneIncomingCall":
			_call_id = str(message.get("callId", ""))
			_status.text = "Incoming call from " + str(message.get("callerDisplayName", "player")) + ". Accept or decline."
		"phoneCallConnected":
			_call_id = str(message.get("callId", ""))
			_status.text = "Call connected with " + str(message.get("otherPlayerDisplayName", "player")) + ". Audio is not connected."
		"phoneCallEnded":
			_call_id = ""
			_status.text = "Call ended: " + str(message.get("reason", "finished")) + "."
		"scooterBerozStatus":
			if str(message.get("status", "")) == "delivered":
				_status.text = "Scooter Beroz delivered your selected car."
		"error":
			if _status != null:
				_status.text = str(message.get("message", "Phone request rejected."))


func open_panel() -> void:
	_panel.visible = true
