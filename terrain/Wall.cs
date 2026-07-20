using Godot;

[Tool]
public partial class Wall : Area3D
{
    private CollisionShape3D _collision;
    private MeshInstance3D _mesh;
    private Vector3 _size;

    [Export]
    public Vector3 Size
    {
        get => _size;
        set
        {
            _size = value;
            ((BoxShape3D)_collision.Shape).Size = value;
            ((BoxMesh)_mesh.Mesh).Size = value;
        }
    }

    override public void _Ready()
    {
        base._Ready();
        _size = new Vector3(0.5f, 3.0f, 0.5f);
        _mesh = GetNode<MeshInstance3D>("MeshInstance3D");
        _collision = GetNode<CollisionShape3D>("CollisionShape3D");
    }
}
