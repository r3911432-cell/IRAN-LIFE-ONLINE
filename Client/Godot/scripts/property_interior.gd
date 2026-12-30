extends Node3D

# Temporary collision-backed interior blockout. Replace the mesh layout with
# approved authored GLB home assets before calling this final art.
var _property_id := ""


func configure(property_id: String) -> void:
	_property_id = property_id
	name = "HomeInterior_" + property_id
	_build_room()


func _build_room() -> void:
	var wall_tint := Color(0.64, 0.58, 0.48)
	var floor_tint := Color(0.34, 0.31, 0.27)
	if _property_id == "family_house":
		wall_tint = Color(0.70, 0.66, 0.56)
	elif _property_id == "garden_villa":
		wall_tint = Color(0.74, 0.70, 0.60)
	_add_box("Floor", Vector3(12.0, 0.25, 12.0), Vector3(0.0, -0.14, 0.0), floor_tint, true)
	_add_box("NorthWall", Vector3(12.0, 3.2, 0.22), Vector3(0.0, 1.55, -6.0), wall_tint, true)
	_add_box("SouthWall", Vector3(12.0, 3.2, 0.22), Vector3(0.0, 1.55, 6.0), wall_tint, true)
	_add_box("WestWall", Vector3(0.22, 3.2, 12.0), Vector3(-6.0, 1.55, 0.0), wall_tint, true)
	_add_box("EastWall", Vector3(0.22, 3.2, 12.0), Vector3(6.0, 1.55, 0.0), wall_tint, true)

	_add_box("SofaBase", Vector3(2.4, 0.45, 0.85), Vector3(-3.1, 0.32, -2.0), Color(0.22, 0.31, 0.42), false)
	_add_box("SofaBack", Vector3(2.4, 0.85, 0.22), Vector3(-3.1, 0.84, -2.36), Color(0.22, 0.31, 0.42), false)
	_add_box("TableTop", Vector3(1.9, 0.14, 1.15), Vector3(0.0, 0.72, -1.8), Color(0.39, 0.25, 0.14), false)
	_add_box("BedBase", Vector3(2.4, 0.42, 2.7), Vector3(3.2, 0.29, 2.5), Color(0.45, 0.40, 0.34), false)
	_add_box("BedMattress", Vector3(2.3, 0.18, 2.55), Vector3(3.2, 0.58, 2.5), Color(0.75, 0.72, 0.63), false)
	_add_box("KitchenCounter", Vector3(2.0, 0.88, 0.65), Vector3(-3.6, 0.48, 3.8), Color(0.36, 0.38, 0.39), false)

	var sign := Label3D.new()
	sign.text = "HOME INTERIOR / " + _property_id.to_upper() + "\nPROTOTYPE BLOCKOUT"
	sign.position = Vector3(0.0, 2.55, -5.7)
	sign.font_size = 30
	sign.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	add_child(sign)

	var lamp := OmniLight3D.new()
	lamp.position = Vector3(0.0, 2.6, 0.0)
	lamp.light_energy = 0.7
	lamp.omni_range = 10.0
	lamp.shadow_enabled = false
	add_child(lamp)


func _add_box(node_name: String, size: Vector3, position: Vector3, tint: Color, collide: bool) -> void:
	var mesh_node := MeshInstance3D.new()
	mesh_node.name = node_name + "Visual"
	var mesh := BoxMesh.new()
	mesh.size = size
	mesh_node.mesh = mesh
	mesh_node.position = position
	var material := StandardMaterial3D.new()
	material.albedo_color = tint
	material.roughness = 0.94
	mesh_node.material_override = material
	add_child(mesh_node)
	if collide:
		var body := StaticBody3D.new()
		body.name = node_name + "Collision"
		body.position = position
		var shape := CollisionShape3D.new()
		var box := BoxShape3D.new()
		box.size = size
		shape.shape = box
		body.add_child(shape)
		add_child(body)
