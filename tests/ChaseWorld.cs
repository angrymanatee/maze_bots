using System;
using System.Linq;
using Godot;

namespace MazeBots;

/// The real Chase map. Both sides stand still unless told otherwise.
public sealed class ChaseWorld : IDisposable
{
    public TestWorld World { get; }
    public ChaseGame Game { get; }
    public Goal Goal { get; }

    public ChaseWorld(string runner = "idle", string defender = "idle")
    {
        ChaseGame.UserArgsOverride = new[] { $"--runner={runner}", $"--defender={defender}" };
        World = new TestWorld("res://maps/Chase.tscn");
        Game = World.Root.GetNode<ChaseGame>("ChaseGame");
        Goal = Game.GetNode<Goal>("Goal");
    }

    /// Runner first, then defender.
    public ControllerBase[] Controllers =>
        Game.GetChildren().OfType<SpawnMarker>().Select(spawn => spawn.Controller).ToArray();

    public void Reset() => ((MapBase)World.Root).Reset();

    public void Dispose()
    {
        ChaseGame.UserArgsOverride = null;
        World.Dispose();
    }
}
