extends Node3D
class_name ArcadeGearVisual

var _holder: Node3D
var equipped_item_id := ""


func _ready() -> void:
	add_to_group("arcade_gear_visual")


func equip_collectible(item_id: String) -> bool:
	if item_id not in ["photon_tag_wand", "gravity_orb", "holo_boomerang"]:
		return false
	_clear_holder()
	equipped_item_id = item_id
	_holder = Node3D.new()
	_holder.name = "CosmeticCollectible"
	_holder.position = Vector3(0.34, 1.12, -0.36)
	add_child(_holder)
	match item_id:
		"photon_tag_wand":
			_make_wand()
		"gravity_orb":
			_make_orb()
		"holo_boomerang":
			_make_holo_loop()
	return true


func unequip_collectible() -> void:
	equipped_item_id = ""
	_clear_holder()


func _clear_holder() -> void:
	if _holder != null and is_instance_valid(_holder):
		_holder.queue_free()
	_holder = null


func _make_wand() -> void:
	var stem := MeshInstance3D.new()
	var mesh := CylinderMesh.new()
	mesh.top_radius = 0.025
	mesh.bottom_radius = 0.035
	mesh.height = 0.62
	stem.mesh = mesh
	stem.rotation_degrees.x = 90.0
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(0.16, 0.78, 0.95)
	material.emission_enabled = true
	material.emission = Color(0.05, 0.55, 0.9)
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	stem.material_override = material
	_holder.add_child(stem)


func _make_orb() -> void:
	var orb := MeshInstance3D.new()
	var mesh := SphereMesh.new()
	mesh.radius = 0.16
	mesh.height = 0.32
	orb.mesh = mesh
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(0.55, 0.34, 1.0, 0.78)
	material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	material.emission_enabled = true
	material.emission = Color(0.35, 0.12, 1.0)
	orb.material_override = material
	_holder.add_child(orb)


func _make_holo_loop() -> void:
	var ring := MeshInstance3D.new()
	var mesh := TorusMesh.new()
	mesh.inner_radius = 0.07
	mesh.outer_radius = 0.13
	ring.mesh = mesh
	ring.rotation_degrees = Vector3(55.0, 0.0, 35.0)
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(0.15, 0.95, 0.72, 0.75)
	material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	material.emission_enabled = true
	material.emission = Color(0.05, 0.8, 0.5)
	ring.material_override = material
	_holder.add_child(ring)
