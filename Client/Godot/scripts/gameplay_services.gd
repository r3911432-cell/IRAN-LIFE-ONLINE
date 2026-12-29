extends Control
class_name GameplayServices

var _toggle: Button
var _panel: PanelContainer
var _status: Label
var _career: Dictionary = {}
var _mission: Dictionary = {}
var _group_invite_name: LineEdit
var _transfer_name: LineEdit
var _transfer_amount: LineEdit


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	GameClient.server_message.connect(_on_server_message)
	_build_ui()


func _exit_tree() -> void:
	if GameClient.server_message.is_connected(_on_server_message):
		GameClient.server_message.disconnect(_on_server_message)


func _build_ui() -> void:
	_toggle = Button.new()
	_toggle.text = "CITY MENU"
	_toggle.custom_minimum_size = Vector2(158.0, 46.0)
	_toggle.anchor_left = 1.0
	_toggle.anchor_right = 1.0
	_toggle.offset_left = -174.0
	_toggle.offset_right = -16.0
	_toggle.offset_top = 14.0
	_toggle.offset_bottom = 60.0
	_toggle.mouse_filter = Control.MOUSE_FILTER_STOP
	_toggle.pressed.connect(_toggle_panel)
	add_child(_toggle)

	_panel = PanelContainer.new()
	_panel.anchor_left = 1.0
	_panel.anchor_right = 1.0
	_panel.offset_left = -338.0
	_panel.offset_right = -12.0
	_panel.offset_top = 68.0
	_panel.offset_bottom = 690.0
	_panel.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_panel)

	var scroll := ScrollContainer.new()
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_panel.add_child(scroll)

	var stack := VBoxContainer.new()
	stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	stack.add_theme_constant_override("separation", 6)
	scroll.add_child(stack)

	_add_section(stack, "INVENTORY")
	_add_button(stack, "Sync bag", _sync_bag)
	_add_button(stack, "Buy bottled water", func() -> void: _send(GameClient.buy_inventory_item("bottled_water", 1), "Water purchase requested."))
	_add_button(stack, "Buy snack pack", func() -> void: _send(GameClient.buy_inventory_item("snack_pack", 1), "Snack purchase requested."))
	_add_button(stack, "Buy flashlight", func() -> void: _send(GameClient.buy_inventory_item("flashlight", 1), "Flashlight purchase requested."))
	_add_button(stack, "Buy first aid kit", func() -> void: _send(GameClient.buy_inventory_item("first_aid_kit", 1), "First aid purchase requested."))
	_add_button(stack, "Use bottled water", func() -> void: _send(GameClient.use_inventory_item("bottled_water"), "Water use requested."))
	_add_button(stack, "Use snack pack", func() -> void: _send(GameClient.use_inventory_item("snack_pack"), "Snack use requested."))
	_add_button(stack, "Toggle flashlight", func() -> void: _send(GameClient.use_inventory_item("flashlight"), "Flashlight toggle requested."))

	_add_section(stack, "JOBS")
	_add_button(stack, "Start Courier", func() -> void: _send(GameClient.start_job("courier"), "Courier job requested."))
	_add_button(stack, "Start Taxi", func() -> void: _send(GameClient.start_job("taxi"), "Taxi job requested."))
	_add_button(stack, "Complete next job checkpoint", _complete_job_checkpoint)
	_add_button(stack, "Cancel job", func() -> void: _send(GameClient.cancel_job(), "Job cancellation requested."))

	_add_section(stack, "STORY")
	_add_button(stack, "Sync mission", func() -> void: _send(GameClient.sync_mission(), "Mission sync requested."))
	_add_button(stack, "Start City Intro", func() -> void: _send(GameClient.start_mission("city_intro"), "City Intro requested."))
	_add_button(stack, "Complete next story objective", _complete_mission_objective)
	_add_button(stack, "Cancel mission", func() -> void: _send(GameClient.cancel_mission(), "Mission cancellation requested."))

	_add_section(stack, "CITY SERVICES")
	_add_button(stack, "Request selected vehicle", func() -> void: _send(GameClient.send_economy_action("spawnVehicle"), "Vehicle request sent to server."))
	_add_button(stack, "Store vehicle at dealership", func() -> void: _send(GameClient.send_economy_action("storeVehicle"), "Vehicle storage requested."))
	_add_button(stack, "Scooter Beroz recovery", func() -> void: _send(GameClient.send_economy_action("scooterBeroz"), "Vehicle recovery requested."))
	_add_button(stack, "Buy compact sedan (900 CR)", func() -> void: _send(GameClient.send_economy_action("buyVehicle", {"vehicleId": "compact_sedan"}), "Vehicle purchase requested."))
	_add_button(stack, "Buy family sedan (1800 CR)", func() -> void: _send(GameClient.send_economy_action("buyVehicle", {"vehicleId": "family_sedan"}), "Vehicle purchase requested."))
	_add_button(stack, "Buy city taxi (3200 CR)", func() -> void: _send(GameClient.send_economy_action("buyVehicle", {"vehicleId": "city_taxi"}), "Vehicle purchase requested."))
	_add_button(stack, "Select compact sedan", func() -> void: _send(GameClient.send_economy_action("selectVehicle", {"vehicleId": "compact_sedan"}), "Vehicle selection requested."))
	_add_button(stack, "Buy studio apartment (4000 CR)", func() -> void: _send(GameClient.send_economy_action("buyProperty", {"propertyId": "studio_apartment"}), "Property purchase requested."))
	_add_button(stack, "Select studio apartment", func() -> void: _send(GameClient.send_economy_action("selectProperty", {"propertyId": "studio_apartment"}), "Home selection requested."))
	_transfer_name = LineEdit.new()
	_transfer_name.placeholder_text = "Exact nearby recipient display name"
	_transfer_name.custom_minimum_size.y = 42.0
	stack.add_child(_transfer_name)
	_transfer_amount = LineEdit.new()
	_transfer_amount.placeholder_text = "IR Credits amount (1–100000)"
	_transfer_amount.custom_minimum_size.y = 42.0
	_transfer_amount.input_type = LineEdit.INPUT_TYPE_NUMBER
	stack.add_child(_transfer_amount)
	_add_button(stack, "Transfer IR Credits", _transfer_credits)
	_add_button(stack, "Sync phone", func() -> void: _send(GameClient.send_phone_action("sync"), "Phone sync requested."))
	_add_button(stack, "Activate SIM", func() -> void: _send(GameClient.send_phone_action("buySim"), "SIM activation requested."))
	_add_button(stack, "Sync game driving license", func() -> void: _send(GameClient.send_license_action("sync"), "License sync requested."))

	_add_section(stack, "TEAM JOBS")
	_add_button(stack, "Create Courier team", func() -> void: _send(GameClient.send_group_job_action("create", {"jobId": "courier"}), "Courier team creation requested."))
	_add_button(stack, "Create Taxi team", func() -> void: _send(GameClient.send_group_job_action("create", {"jobId": "taxi"}), "Taxi team creation requested."))
	_group_invite_name = LineEdit.new()
	_group_invite_name.placeholder_text = "Nearby player's exact display name"
	_group_invite_name.custom_minimum_size.y = 42.0
	stack.add_child(_group_invite_name)
	_add_button(stack, "Invite player", _invite_group_player)
	_add_button(stack, "Accept last invite", _accept_group_invite)
	_add_button(stack, "Decline invite", func() -> void: _send(GameClient.send_group_job_action("decline"), "Team invitation declined."))
	_add_button(stack, "Start team route", func() -> void: _send(GameClient.send_group_job_action("start"), "Team route start requested."))
	_add_button(stack, "Complete team checkpoint", _complete_group_checkpoint)
	_add_button(stack, "Leave team", func() -> void: _send(GameClient.send_group_job_action("leave"), "Leaving team requested."))
	_add_button(stack, "Cancel team route (leader)", func() -> void: _send(GameClient.send_group_job_action("cancel"), "Team route cancellation requested."))

	_add_section(stack, "EMOTES")
	_add_button(stack, "Wave", func() -> void: _send(GameClient.send_emote("wave"), "Wave emote sent."))
	_add_button(stack, "Sit", func() -> void: _send(GameClient.send_emote("sit"), "Sit emote sent."))
	_add_button(stack, "Stand", func() -> void: _send(GameClient.send_emote("stand"), "Stand emote sent."))

	_status = Label.new()
	_status.text = "Connected services use server-validated actions."
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	stack.add_child(_status)
	_panel.visible = false


func _add_section(parent: VBoxContainer, title: String) -> void:
	var label := Label.new()
	label.text = title
	label.add_theme_font_size_override("font_size", 16)
	label.add_theme_color_override("font_color", Color(0.55, 0.78, 0.94))
	parent.add_child(label)


func _add_button(parent: VBoxContainer, caption: String, callback: Callable) -> void:
	var button := Button.new()
	button.text = caption
	button.custom_minimum_size = Vector2(0.0, 44.0)
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.mouse_filter = Control.MOUSE_FILTER_STOP
	button.pressed.connect(callback)
	parent.add_child(button)


func _toggle_panel() -> void:
	_panel.visible = not _panel.visible


func _send(accepted: bool, success_message: String) -> void:
	if _status == null:
		return
	if accepted:
		_status.text = success_message
	else:
		_status.text = "Not sent. Check connection and current game state."


func _sync_bag() -> void:
	_send(GameClient.request_inventory_sync(), "Inventory sync requested.")


func _complete_job_checkpoint() -> void:
	var objective_id := str(_career.get("nextObjectiveId", ""))
	if objective_id.is_empty():
		_status.text = "No active job checkpoint is available."
		return
	_send(GameClient.complete_job_objective(objective_id), "Checkpoint submitted: " + objective_id)


func _transfer_credits() -> void:
	var recipient := _transfer_name.text.strip_edges()
	var amount := int(_transfer_amount.text) if _transfer_amount.text.is_valid_int() else 0
	if recipient.is_empty() or amount < 1 or amount > 100000:
		_status.text = "Enter an exact nearby display name and an amount from 1 to 100000."
		return
	_send(GameClient.send_economy_action("transfer", {
		"recipientDisplayName": recipient,
		"amount": amount
	}), "Credit transfer requested; the server validates distance and balance.")


func _invite_group_player() -> void:
	var target_name := _group_invite_name.text.strip_edges()
	if target_name.is_empty():
		_status.text = "Enter the exact nearby player's display name."
		return
	_send(GameClient.send_group_job_action("invite", {"targetDisplayName": target_name}), "Team invitation requested.")


func _accept_group_invite() -> void:
	var group_id := str(GameClient.latest_group_invite.get("groupId", ""))
	if group_id.is_empty():
		_status.text = "No pending team invitation is available."
		return
	_send(GameClient.send_group_job_action("accept", {"groupId": group_id}), "Team invitation acceptance requested.")


func _complete_group_checkpoint() -> void:
	var objective_id := str(GameClient.latest_group_job.get("objectiveId", ""))
	if objective_id.is_empty():
		_status.text = "No active team checkpoint is available."
		return
	_send(GameClient.send_group_job_action("complete", {"objectiveId": objective_id}), "Team checkpoint submitted.")


func _complete_mission_objective() -> void:
	var objective_id := str(_mission.get("nextObjectiveId", ""))
	if objective_id.is_empty():
		var active = _mission.get("activeMission", {})
		if active is Dictionary:
			objective_id = str(active.get("nextObjectiveId", ""))
	if objective_id.is_empty():
		_status.text = "No active story objective is available."
		return
	_send(GameClient.complete_mission_objective(objective_id), "Story objective submitted: " + objective_id)


func _on_server_message(message: Dictionary) -> void:
	match str(message.get("type", "")):
		"careerState":
			var career_data = message.get("career", message)
			if career_data is Dictionary:
				_career = career_data.duplicate(true)
		"missionState":
			_mission = message.duplicate(true)
		"groupInvite":
			if _status != null:
				_status.text = "Team invitation from " + str(message.get("leaderDisplayName", "a nearby player")) + "."
		"groupJobState":
			if _status != null:
				_status.text = str(message.get("notice", "Team job state updated."))
		"error":
			if _status != null:
				_status.text = str(message.get("message", message.get("code", "Server rejected the action.")))
