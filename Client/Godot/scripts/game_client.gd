extends Node

signal server_message(message: Dictionary)
signal game_connected
signal game_disconnected(reason: String)
signal connection_error(message: String)

var api_base_url: String = ""
var session_token: String = ""
var profile: Dictionary = {}
var local_player_id: String = ""
var current_world_id: String = "main"
var current_interior_id: String = "outdoor"
var latest_inventory: Dictionary = {}
var latest_world_snapshot: Dictionary = {}
var latest_career: Dictionary = {}
var latest_mission: Dictionary = {}
var latest_economy: Dictionary = {}
var latest_group_job: Dictionary = {}
var latest_group_invite: Dictionary = {}
var latest_phone: Dictionary = {}
var latest_license: Dictionary = {}
var latest_law: Dictionary = {}
var latest_vehicles: Array = []
var is_game_connected: bool = false

var _socket := WebSocketPeer.new()
var _joined := false
var _was_open := false


func _ready() -> void:
	_load_server_config()


func _load_server_config() -> void:
	var saved := ConfigFile.new()
	if saved.load("user://settings.cfg") == OK:
		api_base_url = str(saved.get_value("network", "api_base_url", ""))
		return
	if FileAccess.file_exists("res://config/server_config.json"):
		var parsed = JSON.parse_string(FileAccess.get_file_as_string("res://config/server_config.json"))
		if parsed is Dictionary:
			api_base_url = str(parsed.get("apiBaseUrl", "")).strip_edges()


func set_server_url(value: String) -> bool:
	var candidate := value.strip_edges().trim_suffix("/")
	var secure := candidate.begins_with("https://")
	var local_http := candidate.begins_with("http://localhost") or candidate.begins_with("http://127.0.0.1")
	if not secure and not local_http:
		connection_error.emit("Use an HTTPS game-server URL. HTTP is allowed only for localhost testing.")
		return false
	if candidate.contains("@") or candidate.contains("?") or candidate.contains("#"):
		connection_error.emit("Enter only the server address, without credentials, query, or fragment.")
		return false
	api_base_url = candidate
	var config := ConfigFile.new()
	config.set_value("network", "api_base_url", api_base_url)
	config.save("user://settings.cfg")
	return true


func login_account(user_name: String, password: String) -> Dictionary:
	if api_base_url.is_empty():
		return {"error": "Enter the HTTPS game-server address first."}
	var result := await _request_json("api/auth/login", {
		"userName": user_name.strip_edges(),
		"password": password
	}, HTTPClient.METHOD_POST, false)
	return _accept_auth_result(result)


func register_account(user_name: String, display_name: String, password: String) -> Dictionary:
	if api_base_url.is_empty():
		return {"error": "Enter the HTTPS game-server address first."}
	var result := await _request_json("api/auth/register", {
		"userName": user_name.strip_edges(),
		"displayName": display_name.strip_edges(),
		"password": password
	}, HTTPClient.METHOD_POST, false)
	return _accept_auth_result(result)


func _accept_auth_result(result: Dictionary) -> Dictionary:
	if result.has("error"):
		return result
	if not result.has("sessionToken") or not result.has("profile"):
		return {"error": "The authentication response did not contain a valid session."}
	session_token = str(result["sessionToken"])
	profile = result["profile"] if result["profile"] is Dictionary else {}
	return result


func _request_json(path: String, payload: Dictionary, method: int, authorized: bool) -> Dictionary:
	var request_node := HTTPRequest.new()
	request_node.timeout = 20.0
	add_child(request_node)
	var headers := PackedStringArray(["Content-Type: application/json"])
	if authorized and not session_token.is_empty():
		headers.append("Authorization: Bearer " + session_token)
	var body := ""
	if not payload.is_empty():
		body = JSON.stringify(payload)
	var err := request_node.request(api_base_url + "/" + path.trim_prefix("/"), headers, method, body)
	if err != OK:
		request_node.queue_free()
		return {"error": "Could not start HTTP request: " + error_string(err)}
	var response: Array = await request_node.request_completed
	request_node.queue_free()
	var status_code: int = int(response[1])
	var raw_body: PackedByteArray = response[3]
	var decoded := raw_body.get_string_from_utf8()
	var parsed = JSON.parse_string(decoded)
	var result: Dictionary = parsed if parsed is Dictionary else {}
	if int(response[0]) != HTTPRequest.RESULT_SUCCESS:
		return {"error": "Network request failed. Check the server address and connection."}
	if status_code < 200 or status_code >= 300:
		var detail := str(result.get("message", result.get("error", "HTTP " + str(status_code))))
		return {"error": detail, "status": status_code}
	return result


func connect_game() -> bool:
	if session_token.is_empty():
		connection_error.emit("Log in before connecting to the game.")
		return false
	if api_base_url.is_empty():
		connection_error.emit("Game-server address is missing.")
		return false
	if is_game_connected:
		return true
	_socket = WebSocketPeer.new()
	latest_inventory = {}
	latest_world_snapshot = {}
	latest_career = {}
	latest_mission = {}
	latest_economy = {}
	latest_group_job = {}
	latest_group_invite = {}
	latest_phone = {}
	latest_license = {}
	latest_law = {}
	latest_vehicles = []
	current_world_id = "main"
	current_interior_id = "outdoor"
	local_player_id = ""
	_joined = false
	_was_open = false
	var ws_url := api_base_url.replace("https://", "wss://").replace("http://", "ws://") + "/ws"
	var err := _socket.connect_to_url(ws_url)
	if err != OK:
		connection_error.emit("Could not start WebSocket connection: " + error_string(err))
		return false
	var deadline := Time.get_ticks_msec() + 15000
	while _socket.get_ready_state() == WebSocketPeer.STATE_CONNECTING and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	if _socket.get_ready_state() != WebSocketPeer.STATE_OPEN:
		connection_error.emit("Could not connect to the game server.")
		_socket.close()
		return false
	_was_open = true
	_socket.send_text(JSON.stringify({"type": "join", "sessionToken": session_token}))
	deadline = Time.get_ticks_msec() + 15000
	while not _joined and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	if not _joined:
		connection_error.emit("The server did not confirm the game join within 15 seconds.")
		_socket.close()
		return false
	return true


func disconnect_game() -> void:
	if _socket.get_ready_state() != WebSocketPeer.STATE_CLOSED:
		_socket.close()
	is_game_connected = false
	_joined = false
	_was_open = false


func _process(_delta: float) -> void:
	_socket.poll()
	var state := _socket.get_ready_state()
	if state == WebSocketPeer.STATE_CLOSED:
		if _was_open:
			_was_open = false
			is_game_connected = false
			_joined = false
			game_disconnected.emit("The game connection was closed.")
		return
	if state == WebSocketPeer.STATE_OPEN:
		while _socket.get_available_packet_count() > 0:
			var packet := _socket.get_packet().get_string_from_utf8()
			var parsed = JSON.parse_string(packet)
			if parsed is Dictionary:
				_handle_server_message(parsed)


func _handle_server_message(message: Dictionary) -> void:
	var message_type := str(message.get("type", ""))
	if message_type == "inventoryState":
		var inventory_data = message.get("inventory", {})
		if inventory_data is Dictionary:
			latest_inventory = inventory_data.duplicate(true)
	elif message_type == "worldSnapshot":
		latest_world_snapshot = message.duplicate(true)
	elif message_type == "careerState":
		var career_data = message.get("career", message)
		if career_data is Dictionary:
			latest_career = career_data.duplicate(true)
	elif message_type == "missionState":
		latest_mission = message.duplicate(true)
	elif message_type == "economyState":
		latest_economy = message.duplicate(true)
	elif message_type == "groupJobState":
		latest_group_job = message.duplicate(true)
	elif message_type == "groupInvite":
		latest_group_invite = message.duplicate(true)
	elif message_type == "phoneState":
		latest_phone = message.duplicate(true)
	elif message_type == "licenseState":
		var license_data = message.get("driverLicense", {})
		if license_data is Dictionary:
			latest_license = license_data.duplicate(true)
	elif message_type == "lawState":
		var law_data = message.get("law", {})
		if law_data is Dictionary:
			latest_law = law_data.duplicate(true)
	elif message_type == "vehicleSnapshot":
		var vehicle_data = message.get("vehicles", [])
		latest_vehicles = vehicle_data.duplicate(true) if vehicle_data is Array else []
	elif message_type == "vehicleSpawned" or message_type == "vehicleMoved":
		var vehicle = message.get("vehicle", {})
		if vehicle is Dictionary:
			_upsert_vehicle_snapshot(vehicle)
	elif message_type == "vehicleDespawned":
		_remove_vehicle_snapshot(str(message.get("vehicleNetworkId", "")))
	elif message_type == "propertyTransition":
		current_world_id = str(message.get("worldId", "main"))
		current_interior_id = str(message.get("interiorId", "outdoor"))
	if message_type == "welcome":
		_joined = true
		is_game_connected = true
		var player_data = message.get("player", {})
		if player_data is Dictionary:
			local_player_id = str(player_data.get("playerId", ""))
			current_world_id = str(player_data.get("worldId", "main"))
			current_interior_id = str(player_data.get("interiorId", "outdoor"))
		game_connected.emit()
	elif message_type == "error":
		var detail := str(message.get("message", message.get("code", "Server error")))
		connection_error.emit(detail)
	server_message.emit(message)


func send_message(payload: Dictionary) -> bool:
	if not is_game_connected or _socket.get_ready_state() != WebSocketPeer.STATE_OPEN:
		return false
	return _socket.send_text(JSON.stringify(payload)) == OK


func send_position(position: Vector3, heading_radians: float) -> bool:
	return send_message({
		"type": "move",
		"x": position.x,
		"y": position.y,
		"z": position.z,
		"heading": rad_to_deg(heading_radians),
		"worldId": current_world_id,
		"interiorId": current_interior_id
	})


func send_skin(skin_id: String) -> bool:
	if skin_id not in ["urban_blue", "urban_red", "forest", "sand", "graphite", "violet"]:
		return false
	return send_message({"type": "skin", "skinId": skin_id})


func send_emote(emote_id: String) -> bool:
	if emote_id not in ["sit", "stand", "wave", "greet", "clap", "cheer", "dance", "point"]:
		return false
	return send_message({"type": "emote", "emoteId": emote_id})


# Server-backed gameplay commands. The server remains authoritative for rewards,
# item prices, ownership, mission/job progress, and player account state.
func send_action(message_type: String, action: String, fields: Dictionary = {}) -> bool:
	var payload := fields.duplicate(true)
	payload["type"] = message_type
	payload["action"] = action
	return send_message(payload)


func send_inventory_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("inventory", action, fields)


func request_inventory_sync() -> bool:
	return send_inventory_action("sync")


func buy_inventory_item(item_id: String, quantity: int = 1) -> bool:
	if item_id.is_empty() or quantity < 1 or quantity > 20:
		return false
	return send_inventory_action("buy", {"itemId": item_id, "quantity": quantity})


func use_inventory_item(item_id: String) -> bool:
	if item_id.is_empty():
		return false
	return send_inventory_action("use", {"itemId": item_id})


func send_job_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("job", action, fields)


func start_job(job_id: String) -> bool:
	if job_id not in ["courier", "taxi", "bus_driver", "mechanic", "tour_guide", "city_cleaner", "postal_worker", "farm_worker", "warehouse_worker", "airport_ground_crew"]:
		return false
	return send_job_action("start", {"jobId": job_id})


func complete_job_objective(objective_id: String) -> bool:
	if objective_id.is_empty():
		return false
	return send_job_action("complete", {"objectiveId": objective_id})


func cancel_job() -> bool:
	return send_job_action("cancel")


func send_mission_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("mission", action, fields)


func start_mission(mission_id: String) -> bool:
	if mission_id.is_empty():
		return false
	return send_mission_action("start", {"missionId": mission_id})


func complete_mission_objective(objective_id: String) -> bool:
	if objective_id.is_empty():
		return false
	return send_mission_action("complete", {"objectiveId": objective_id})


func cancel_mission() -> bool:
	return send_mission_action("cancel")


func sync_mission() -> bool:
	return send_mission_action("sync")


func send_economy_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("economy", action, fields)


func send_group_job_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("groupjob", action, fields)


func send_phone_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("phone", action, fields)


func send_license_action(action: String, fields: Dictionary = {}) -> bool:
	return send_action("license", action, fields)


func send_law_action(action: String) -> bool:
	return send_action("law", action)


func send_arcade_shop_purchase(item_id: String) -> bool:
	if item_id not in ["photon_tag_wand", "gravity_orb", "holo_boomerang"]:
		return false
	return send_action("arcadeshop", "buy", {"itemId": item_id, "quantity": 1})


func send_vehicle_occupant_position(position: Vector3, heading_radians: float, vehicle_network_id: String) -> bool:
	if vehicle_network_id.is_empty():
		return false
	return send_message({
		"type": "move",
		"x": position.x,
		"y": position.y,
		"z": position.z,
		"heading": rad_to_deg(heading_radians),
		"worldId": "main",
		"interiorId": "outdoor",
		"vehicleNetworkId": vehicle_network_id
	})


func save_finstagram_profile(handle: String, bio: String) -> Dictionary:
	return await _request_json("api/finstagram/profile", {
		"handle": handle.strip_edges(),
		"bio": bio.strip_edges()
	}, HTTPClient.METHOD_POST, true)


func get_finstagram_feed() -> Dictionary:
	return await _request_json("api/finstagram/feed", {}, HTTPClient.METHOD_GET, true)


func toggle_finstagram_like(post_id: String) -> Dictionary:
	if post_id.is_empty():
		return {"error": "A post must be selected."}
	return await _request_json("api/finstagram/posts/" + post_id.uri_encode() + "/like", {}, HTTPClient.METHOD_POST, true)


func toggle_finstagram_follow(handle: String) -> Dictionary:
	if handle.is_empty():
		return {"error": "A profile handle is required."}
	return await _request_json("api/finstagram/follow/" + handle.uri_encode(), {}, HTTPClient.METHOD_POST, true)


func get_finstagram_comments(post_id: String) -> Dictionary:
	if post_id.is_empty():
		return {"error": "A post must be selected."}
	return await _request_json("api/finstagram/posts/" + post_id.uri_encode() + "/comments", {}, HTTPClient.METHOD_GET, true)


func add_finstagram_comment(post_id: String, comment_text: String) -> Dictionary:
	if post_id.is_empty() or comment_text.strip_edges().is_empty():
		return {"error": "Choose a post and enter a comment."}
	return await _request_json("api/finstagram/posts/" + post_id.uri_encode() + "/comments", {
		"text": comment_text.strip_edges()
	}, HTTPClient.METHOD_POST, true)


func upload_finstagram_photo(caption: String, jpeg_data: PackedByteArray) -> Dictionary:
	if api_base_url.is_empty() or session_token.is_empty():
		return {"error": "Log in before publishing a photo."}
	if jpeg_data.is_empty() or jpeg_data.size() > 512 * 1024:
		return {"error": "The in-game JPEG must be between 1 byte and 512 KiB."}
	var request_node := HTTPRequest.new()
	request_node.timeout = 30.0
	add_child(request_node)
	var headers := PackedStringArray([
		"Content-Type: image/jpeg",
		"Authorization: Bearer " + session_token
	])
	var url := api_base_url + "/api/finstagram/posts?caption=" + caption.uri_encode()
	var err := request_node.request(url, headers, HTTPClient.METHOD_POST, jpeg_data)
	if err != OK:
		request_node.queue_free()
		return {"error": "Could not start photo upload: " + error_string(err)}
	var response: Array = await request_node.request_completed
	request_node.queue_free()
	var raw_body: PackedByteArray = response[3]
	var parsed = JSON.parse_string(raw_body.get_string_from_utf8())
	var result: Dictionary = parsed if parsed is Dictionary else {}
	var status_code := int(response[1])
	if int(response[0]) != HTTPRequest.RESULT_SUCCESS:
		return {"error": "Photo upload network error."}
	if status_code < 200 or status_code >= 300:
		return {"error": str(result.get("detail", result.get("title", "Photo upload rejected."))), "status": status_code}
	return result


func _upsert_vehicle_snapshot(vehicle: Dictionary) -> void:
	var network_id := str(vehicle.get("vehicleNetworkId", ""))
	if network_id.is_empty():
		return
	for index in range(latest_vehicles.size()):
		var existing = latest_vehicles[index]
		if existing is Dictionary and str(existing.get("vehicleNetworkId", "")) == network_id:
			latest_vehicles[index] = vehicle.duplicate(true)
			return
	latest_vehicles.append(vehicle.duplicate(true))


func _remove_vehicle_snapshot(network_id: String) -> void:
	for index in range(latest_vehicles.size() - 1, -1, -1):
		var existing = latest_vehicles[index]
		if existing is Dictionary and str(existing.get("vehicleNetworkId", "")) == network_id:
			latest_vehicles.remove_at(index)


func send_vehicle_move(network_id: String, position: Vector3, heading_radians: float) -> bool:
	if network_id.is_empty():
		return false
	return send_message({
		"type": "vehiclemove",
		"vehicleNetworkId": network_id,
		"x": position.x,
		"y": position.y,
		"z": position.z,
		"heading": rad_to_deg(heading_radians)
	})


func report_player(target_player_id: String, category: String, source: String = "chat") -> Dictionary:
	if target_player_id.is_empty():
		return {"error": "A nearby player must be selected."}
	if category not in ["harassment", "privacy", "spam", "other"]:
		return {"error": "Invalid report category."}
	if source not in ["chat", "voice"]:
		return {"error": "Invalid report source."}
	return await _request_json("api/moderation/report", {
		"targetPlayerId": target_player_id,
		"category": category,
		"source": source
	}, HTTPClient.METHOD_POST, true)


func get_voice_session() -> Dictionary:
	if not is_game_connected:
		return {"error": "Join the game before requesting a voice session."}
	return await _request_json("api/voice/session", {}, HTTPClient.METHOD_GET, true)


func send_chat(text: String) -> bool:
	var clean := text.strip_edges()
	if clean.is_empty() or clean.length() > 180:
		return false
	return send_message({"type": "chat", "text": clean})
