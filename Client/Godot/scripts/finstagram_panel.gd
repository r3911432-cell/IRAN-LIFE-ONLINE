extends Control
class_name FinstagramPanel

var _toggle: Button
var _panel: PanelContainer
var _handle: LineEdit
var _bio: LineEdit
var _caption: LineEdit
var _comment: LineEdit
var _feed_text: RichTextLabel
var _comments_text: RichTextLabel
var _status: Label
var _latest_post_id := ""
var _latest_author := ""


func _ready() -> void:
	name = "FinstagramPanel"
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_build_ui()


func _build_ui() -> void:
	_toggle = Button.new()
	_toggle.text = "FINSTA"
	_toggle.custom_minimum_size = Vector2(124.0, 44.0)
	_toggle.anchor_left = 0.0
	_toggle.anchor_right = 0.0
	_toggle.anchor_top = 0.0
	_toggle.anchor_bottom = 0.0
	_toggle.offset_left = 150.0
	_toggle.offset_right = 274.0
	_toggle.offset_top = 170.0
	_toggle.offset_bottom = 214.0
	_toggle.mouse_filter = Control.MOUSE_FILTER_STOP
	_toggle.pressed.connect(_toggle_panel)
	add_child(_toggle)

	_panel = PanelContainer.new()
	_panel.anchor_left = 0.5
	_panel.anchor_right = 0.5
	_panel.anchor_top = 0.5
	_panel.anchor_bottom = 0.5
	_panel.offset_left = -210.0
	_panel.offset_right = 210.0
	_panel.offset_top = -280.0
	_panel.offset_bottom = 280.0
	_panel.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_panel)

	var scroll := ScrollContainer.new()
	_panel.add_child(scroll)
	var stack := VBoxContainer.new()
	stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(stack)

	var title := Label.new()
	title.text = "FINSTAGRAM / ISFAHAN"
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 18)
	stack.add_child(title)

	_handle = LineEdit.new()
	_handle.placeholder_text = "Profile handle (3-20 characters)"
	_handle.max_length = 20
	stack.add_child(_handle)
	_bio = LineEdit.new()
	_bio.placeholder_text = "Bio (optional, max 80 characters)"
	_bio.max_length = 80
	stack.add_child(_bio)
	_add_button(stack, "Create / save profile", _save_profile)

	_caption = LineEdit.new()
	_caption.placeholder_text = "Photo caption (max 160 characters)"
	_caption.max_length = 160
	stack.add_child(_caption)
	_add_button(stack, "Capture game screen and publish", _capture_publish)
	_add_button(stack, "Refresh feed", _refresh_feed)

	_feed_text = RichTextLabel.new()
	_feed_text.bbcode_enabled = false
	_feed_text.fit_content = true
	_feed_text.custom_minimum_size.y = 100.0
	stack.add_child(_feed_text)

	_add_button(stack, "Like latest post", _like_latest)
	_add_button(stack, "Follow latest author", _follow_latest)

	_comment = LineEdit.new()
	_comment.placeholder_text = "Write a comment (max 200)"
	_comment.max_length = 200
	stack.add_child(_comment)
	_add_button(stack, "Add comment", _add_comment)
	_comments_text = RichTextLabel.new()
	_comments_text.bbcode_enabled = false
	_comments_text.fit_content = true
	_comments_text.custom_minimum_size.y = 70.0
	stack.add_child(_comments_text)

	var note := Label.new()
	note.text = "Game viewport capture only; this does not read the device photo gallery."
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note.add_theme_color_override("font_color", Color(0.55, 0.78, 0.95))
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
		_refresh_feed()


func open_panel() -> void:
	_panel.visible = true
	_refresh_feed()


func _save_profile() -> void:
	var result: Dictionary = await GameClient.save_finstagram_profile(_handle.text, _bio.text)
	if result.has("error"):
		_status.text = "Profile not saved: " + str(result["error"])
	else:
		_status.text = "Profile saved: @" + str(result.get("handle", _handle.text))


func _refresh_feed() -> void:
	var result: Dictionary = await GameClient.get_finstagram_feed()
	if result.has("error"):
		_status.text = "Feed unavailable: " + str(result["error"])
		return
	var profile = result.get("profile", {})
	if profile is Dictionary and not profile.is_empty():
		_handle.text = str(profile.get("handle", _handle.text))
		_bio.text = str(profile.get("bio", _bio.text))
	var posts = result.get("posts", [])
	_feed_text.clear()
	_latest_post_id = ""
	_latest_author = ""
	if not (posts is Array) or posts.is_empty():
		_feed_text.append_text("No posts yet. Publish the first in-game photo.")
		_status.text = "Feed refreshed."
		return
	for index in range(posts.size()):
		var post = posts[index]
		if not post is Dictionary:
			continue
		if index == 0:
			_latest_post_id = str(post.get("postId", ""))
			_latest_author = str(post.get("handle", ""))
		_feed_text.append_text("@" + str(post.get("handle", "player")) + "\n")
		_feed_text.append_text(str(post.get("caption", "")) + "\n")
		_feed_text.append_text("Likes: " + str(post.get("likeCount", 0)) + " · Comments: " + str(post.get("commentCount", 0)) + "\n\n")
	_status.text = "Feed refreshed. Latest post: @" + _latest_author
	_refresh_comments()


func _capture_publish() -> void:
	var caption := _caption.text.strip_edges()
	if caption.length() > 160:
		_status.text = "Caption is too long."
		return
	var was_visible := _panel.visible
	_panel.visible = false
	_toggle.visible = false
	await get_tree().process_frame
	var image := get_viewport().get_texture().get_image()
	if image == null or image.is_empty():
		_panel.visible = was_visible
		_toggle.visible = true
		_status.text = "Could not capture the game viewport."
		return
	image.resize(640, 360, Image.INTERPOLATE_LANCZOS)
	var jpeg := image.save_jpg_to_buffer(0.58)
	if jpeg.size() > 512 * 1024:
		jpeg = image.save_jpg_to_buffer(0.38)
	_panel.visible = was_visible
	_toggle.visible = true
	if jpeg.size() > 512 * 1024:
		_status.text = "Captured image is larger than the server's 512 KiB limit."
		return
	_status.text = "Uploading in-game photo..."
	var result: Dictionary = await GameClient.upload_finstagram_photo(caption, jpeg)
	if result.has("error"):
		_status.text = "Photo not published: " + str(result["error"])
	else:
		_status.text = "In-game photo published."
		_caption.clear()
		_refresh_feed()


func _like_latest() -> void:
	if _latest_post_id.is_empty():
		_status.text = "Refresh the feed and select a post first."
		return
	var result: Dictionary = await GameClient.toggle_finstagram_like(_latest_post_id)
	_status.text = "Like updated." if not result.has("error") else "Like failed: " + str(result["error"])
	_refresh_feed()


func _follow_latest() -> void:
	if _latest_author.is_empty():
		_status.text = "Refresh the feed and select a post first."
		return
	var result: Dictionary = await GameClient.toggle_finstagram_follow(_latest_author)
	_status.text = "Follow state updated." if not result.has("error") else "Follow failed: " + str(result["error"])
	_refresh_feed()


func _add_comment() -> void:
	if _latest_post_id.is_empty() or _comment.text.strip_edges().is_empty():
		_status.text = "Choose a post and enter a comment."
		return
	var result: Dictionary = await GameClient.add_finstagram_comment(_latest_post_id, _comment.text)
	if result.has("error"):
		_status.text = "Comment failed: " + str(result["error"])
	else:
		_status.text = "Comment added."
		_comment.clear()
	_refresh_comments()


func _refresh_comments() -> void:
	if _latest_post_id.is_empty():
		return
	var result: Dictionary = await GameClient.get_finstagram_comments(_latest_post_id)
	if result.has("error"):
		_comments_text.text = "Comments unavailable: " + str(result["error"])
		return
	var comments = result.get("comments", [])
	_comments_text.clear()
	if comments is Array:
		for comment in comments:
			if comment is Dictionary:
				_comments_text.append_text("@" + str(comment.get("handle", "player")) + ": " + str(comment.get("text", "")) + "\n")
