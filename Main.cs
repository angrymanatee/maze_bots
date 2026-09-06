using Godot;

namespace MazeBots;

/// Instantiates the map to play. Defaults to res://maps/GoStraight.tscn, overridable with
/// `-- --map=<name>` on the command line (everything after Godot's own `--` separator), the
/// same convention RLConfig uses. The map is not a child of Main.tscn: instantiating it from
/// script is what keeps the unselected maps — and their RL Sync nodes — from ever loading.
public partial class Main : Node3D
{
    public override void _Ready()
    {
        base._Ready();

        string path = MapSelection.ResolvePath(OS.GetCmdlineUserArgs());
        PackedScene scene = GD.Load<PackedScene>(path);
        if (scene is null)
        {
            GD.PushError($"Main: could not load map '{path}'.");
            return;
        }
        AddChild(scene.Instantiate());
    }
}
