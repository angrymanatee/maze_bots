using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;

namespace MazeBots;

/// A walled arena for tests that need real physics. Simulated time runs faster than the
/// clock, with the physics step unchanged.
public sealed class TestWorld : IDisposable
{
    private const int SpeedFactor = 10;

    private readonly ISceneRunner runner;
    private readonly int originalTicksPerSecond = Engine.PhysicsTicksPerSecond;
    private readonly double originalTimeScale = Engine.TimeScale;

    public Node3D Root { get; }

    public TestWorld(string scenePath = "res://terrain/Simple.tscn")
    {
        runner = ISceneRunner.Load(scenePath, true, false);
        Root = (Node3D)runner.Scene();
        Root.GetTree().CurrentScene = Root;
        Engine.PhysicsTicksPerSecond = originalTicksPerSecond * SpeedFactor;
        Engine.TimeScale = originalTimeScale * SpeedFactor;
    }

    public async Task Ticks(int count)
    {
        SceneTree tree = Root.GetTree();
        for (int tick = 0; tick < count; tick++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        }
    }

    public Task Seconds(float seconds) => Ticks(Mathf.RoundToInt(seconds * originalTicksPerSecond));

    /// Yaw 0 faces -Z.
    public Player AddPlayer(Vector3 position, Team team, float yaw = 0.0f, StubController controller = null)
    {
        var player = GD.Load<PackedScene>("res://player/Player.tscn").Instantiate<Player>();
        player.Team = team;
        player.Transform = new Transform3D(new Basis(Vector3.Up, yaw), position);
        Root.AddChild(player);
        player.SetController(controller ?? new StubController());
        return player;
    }

    public Wall AddWall(Vector3 position, Vector3 size)
    {
        var wall = GD.Load<PackedScene>("res://terrain/components/Wall.tscn").Instantiate<Wall>();
        wall.Size = size;
        wall.Position = position;
        Root.AddChild(wall);
        return wall;
    }

    public void Dispose()
    {
        Engine.PhysicsTicksPerSecond = originalTicksPerSecond;
        Engine.TimeScale = originalTimeScale;
        runner.Dispose();
    }
}

/// Repeats whatever command the test sets.
public partial class StubController : ControllerBase
{
    public Command Next = new();

    public override Command GetCommand() => Next;
}
