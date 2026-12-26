using Godot;

namespace MazeBots;

/// The rules every attack shares.
public static class Hits
{
    private const uint WorldLayer = 1;

    public static bool AreOpponents(Team attacker, Team target) =>
        IsPlaying(attacker) && IsPlaying(target) && attacker != target;

    /// True if world geometry crosses the segment. `from` only supplies the physics space.
    public static bool WallBetween(Node3D from, Vector3 start, Vector3 end)
    {
        var query = PhysicsRayQueryParameters3D.Create(start, end, WorldLayer);
        return from.GetWorld3D().DirectSpaceState.IntersectRay(query).Count > 0;
    }

    private static bool IsPlaying(Team team) => team is Team.A or Team.B or Team.C or Team.D;
}
