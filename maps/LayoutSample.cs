using Godot;

namespace MazeBots;

/// One episode's layout. A null TrapPosition means the map has no trap to place.
public record LayoutSample
{
    public Vector3 SpawnPosition { get; init; }
    public float SpawnYaw { get; init; }
    public Vector3 GoalPosition { get; init; }
    public Vector3? TrapPosition { get; init; }

    /// Null on maps without a defender.
    public Vector3? DefenderPosition { get; init; }
    public float DefenderYaw { get; init; }
}
