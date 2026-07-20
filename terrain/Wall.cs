using Godot;

namespace MazeBots;

[Tool]
public partial class Wall : StaticBody3D
{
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
        ApplySize();
    }

    private void ApplySize()
    {
        // Resolved on demand rather than cached in _Ready(): on a C# hot-reload,
        // Godot recreates this script instance and restores Size on an
        // already-ready node without calling _Ready() again, so cached fields
        // would still be null here even though the child nodes exist.
        var collision = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        var mesh = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
        if (collision == null || mesh == null)
        {
            return;
        }
        ((BoxShape3D)collision.Shape).Size = _size;
        ((BoxMesh)mesh.Mesh).Size = _size;
    }
}
