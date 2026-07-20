using Godot;

namespace MazeBots;

[Tool]
public partial class Wall : StaticBody3D
{
    private CollisionShape3D _collision;
    private MeshInstance3D _mesh;
    private Vector3 _size = new Vector3(0.5f, 3.0f, 0.5f);

    [Export]
    public Vector3 Size
    {
        get => _size;
        set
        {
            _size = value;
            ApplySize();
        }
    }

    override public void _Ready()
    {
        base._Ready();
        _mesh = GetNode<MeshInstance3D>("MeshInstance3D");
        _collision = GetNode<CollisionShape3D>("CollisionShape3D");
        ApplySize();
    }

    private void ApplySize()
    {
        if (!IsNodeReady())
        {
            return;
        }
        ((BoxShape3D)_collision.Shape).Size = _size;
        ((BoxMesh)_mesh.Mesh).Size = _size;
    }
}
