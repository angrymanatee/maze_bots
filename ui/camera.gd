extends Node3D

@export var movement_speed: float = 10.0

# Called every frame. 'delta' is the elapsed time since the previous frame.
func _physics_process(_delta: float) -> void:
    var dir2d = Input.get_vector("camera_left", "camera_right", "camera_up", "camera_down")
    var dir3d_local = Vector3(dir2d.x, 0, dir2d.y)
    var dir3d_global = dir3d_local.rotated(Vector3.UP, rotation.y)
    position += dir3d_global * movement_speed * _delta
