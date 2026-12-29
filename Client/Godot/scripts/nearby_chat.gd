extends Control
class_name NearbyChatPanel

var _toggle: Button
var _panel: PanelContainer
var _messages: RichTextLabel
var _entry: LineEdit
var _status: Label
var _mute_button: Button
var _report_category: OptionButton
var _last_sender_id := ""
var _muted_ids: Array[String] = []
var _config := ConfigFile.new()


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_load_mutes()
	GameClient.server_message.connect(_on_server_message)
	_build_ui()


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _build_ui() -> void:
	_toggle = Button.new()
	_toggle.text = "CHAT"
	_toggle.custom_minimum_size = Vector2(120.0, 46.0)
	_toggle.anchor_left = 1.0
	_toggle.anchor_right = 1.0
	_toggle.anchor_top = 1.0
	_toggle.anchor_bottom = 1.0
	_toggle.offset_left = -140.0
	_toggle.offset_right = -16.0
	_toggle.offset_top = -62.0
	_toggle.offset_bottom = -16.0
	_toggle.mouse_filter = Control.MOUSE_FILTER_STOP
	_toggle.pressed.connect(_toggle_panel)
	add_child(_toggle)

	_panel = PanelContainer.new()
	_panel.anchor_left = 1.0
	_panel.anchor_right = 1.0
	_panel.anchor_top = 1.0
	_panel.anchor_bottom = 1.0
	_panel.offset_left = -370.0
	_panel.offset_right = -12.0
	_panel.offset_top = -430.0
	_panel.offset_bottom = -72.0
	_panel.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_panel)

	var stack := VBoxContainer.new()
	stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_panel.add_child(stack)

	var heading := Label.new()
	heading.text = "NEARBY CHAT"
	heading.add_theme_font_size_override("font_size", 17)
	stack.add_child(heading)

	_messages = RichTextLabel.new()
	_messages.bbcode_enabled = true
	_messages.fit_content = false
	_messages.scroll_following = true
	_messages.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_messages.custom_minimum_size = Vector2(0.0, 170.0)
	stack.add_child(_messages)

	_entry = LineEdit.new()
	_entry.placeholder_text = "Message nearby players (max 180)"
	_entry.max_length = 180
	_entry.custom_minimum_size.y = 42.0
	stack.add_child(_entry)

	var send_button := Button.new()
	send_button.text = "SEND MESSAGE"
	send_button.custom_minimum_size.y = 44.0
	send_button.pressed.connect(_send_chat)
	stack.add_child(send_button)

	_mute_button = Button.new()
	_mute_button.text = "MUTE LAST SENDER"
	_mute_button.custom_minimum_size.y = 42.0
	_mute_button.pressed.connect(_toggle_mute_last)
	stack.add_child(_mute_button)

	_report_category = OptionButton.new()
	_report_category.add_item("Harassment", 0)
	_report_category.add_item("Privacy", 1)
	_report_category.add_item("Spam", 2)
	_report_category.add_item("Other", 3)
	stack.add_child(_report_category)

	var report_button := Button.new()
	report_button.text = "REPORT LAST SENDER"
	report_button.custom_minimum_size.y = 42.0
	report_button.pressed.connect(_report_last)
	stack.add_child(report_button)

	_status = Label.new()
	_status.text = "Only nearby players in the same game area receive messages."
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	stack.add_child(_status)
	_panel.visible = false
	_refresh_mute_button()


func _toggle_panel() -> void:
	_panel.visible = not _panel.visible


func _send_chat() -> void:
	var message := _entry.text.strip_edges()
	if message.is_empty():
		_status.text = "Enter a message first."
		return
	if not GameClient.send_chat(message):
		_status.text = "Message not sent. Check connection or chat rate limit."
		return
	_entry.clear()
	_status.text = "Message sent to nearby players."


func _on_server_message(message: Dictionary) -> void:
	if str(message.get("type", "")) != "chatMessage":
		return
	var sender_id := str(message.get("playerId", ""))
	var sender_name := str(message.get("displayName", "Player"))
	var chat_text := str(message.get("chatText", ""))
	if sender_id.is_empty() or _muted_ids.has(sender_id):
		return
	_last_sender_id = sender_id
	_messages.append_text("[b]" + _bbcode_safe(sender_name) + ":[/b] " + _bbcode_safe(chat_text) + "\n")
	_refresh_mute_button()


func _load_mutes() -> void:
	if _config.load("user://chat-mutes.cfg") == OK:
		var stored = _config.get_value("chat", "muted_player_ids", [])
		if stored is Array:
			for value in stored:
				var player_id := str(value)
				if not player_id.is_empty() and not _muted_ids.has(player_id):
					_muted_ids.append(player_id)


func _save_mutes() -> void:
	_config.set_value("chat", "muted_player_ids", _muted_ids)
	_config.save("user://chat-mutes.cfg")


func _toggle_mute_last() -> void:
	if _last_sender_id.is_empty() or _last_sender_id == GameClient.local_player_id:
		_status.text = "A nearby other player must send a message first."
		return
	if _muted_ids.has(_last_sender_id):
		_muted_ids.erase(_last_sender_id)
		_status.text = "Messages from this player are visible again."
	else:
		_muted_ids.append(_last_sender_id)
		_status.text = "Messages from this player are hidden on this device."
	_save_mutes()
	_refresh_mute_button()


func _report_last() -> void:
	if _last_sender_id.is_empty() or _last_sender_id == GameClient.local_player_id:
		_status.text = "A nearby other player must send a message first."
		return
	var categories := ["harassment", "privacy", "spam", "other"]
	var category: String = categories[_report_category.selected]
	var response: Dictionary = await GameClient.report_player(_last_sender_id, category, "chat")
	if response.has("error"):
		_status.text = "Report not submitted: " + str(response["error"])
	else:
		_status.text = "Report submitted. No chat or audio content was attached."


func _refresh_mute_button() -> void:
	if _mute_button == null:
		return
	var is_muted := _muted_ids.has(_last_sender_id)
	_mute_button.text = "UNMUTE LAST SENDER" if is_muted else "MUTE LAST SENDER"
	_mute_button.disabled = _last_sender_id.is_empty() or _last_sender_id == GameClient.local_player_id


func _bbcode_safe(value: String) -> String:
	return value.replace("[", "[lb]").replace("]", "[rb]")
