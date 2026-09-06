using Godot;
using System;

namespace MazeBots;

/// Layout sampling, kept free of Godot node types so the seed-to-layout contract is covered
/// by the fast plain suite rather than the excluded integration suite.
public static class LayoutSampler
{
    public static Vector3 SampleInAabb(Random rng, Aabb area) =>
        new(
            area.Position.X + (float)rng.NextDouble() * area.Size.X,
            area.Position.Y,
            area.Position.Z + (float)rng.NextDouble() * area.Size.Z);

    /// A point fraction `t` along start->end, displaced `perpendicularOffset` along the
    /// segment's left normal in the XZ plane. Y is taken from `start`.
    public static Vector3 PointOnSegment(
        Vector3 start, Vector3 end, float t, float perpendicularOffset)
    {
        Vector3 along = end - start;
        along.Y = 0.0f;
        // Degenerate segment has no defined normal; the offset is simply dropped.
        Vector3 normal = along.LengthSquared() > 0.0f
            ? new Vector3(-along.Z, 0.0f, along.X).Normalized()
            : Vector3.Zero;
        Vector3 point = start + along * t + normal * perpendicularOffset;
        point.Y = start.Y;
        return point;
    }

    /// Deterministic per-episode seed. Explicitly NOT HashCode.Combine, which is seeded
    /// randomly per process and so returns different values across runs -- that would make
    /// every recorded layout irreproducible.
    public static int DeriveSeed(int envSeed, int episodeIndex)
    {
        unchecked
        {
            uint hash = (uint)envSeed * 2654435761u ^ (uint)episodeIndex * 2246822519u;
            hash ^= hash >> 15;
            hash *= 2246822519u;
            hash ^= hash >> 13;
            hash *= 3266489917u;
            hash ^= hash >> 16;
            return (int)hash;
        }
    }

    /// Draws one layout. The draw order -- goal, spawn, yaw, trap -- is part of the
    /// seed-to-layout contract: reordering it silently invalidates every layout recorded
    /// under an older build.
    public static LayoutSample Sample(Random rng, LayoutSpec spec, LayoutSample sceneDefaults)
    {
        Vector3 goal = spec.RandomizeGoal
            ? SampleInAabb(rng, spec.GoalArea)
            : sceneDefaults.GoalPosition;

        Vector3 spawn = sceneDefaults.SpawnPosition;
        if (spec.RandomizeSpawnPosition)
        {
            int attempt = 0;
            do
            {
                if (++attempt > spec.MaxSampleAttempts)
                {
                    throw new InvalidOperationException(
                        $"No spawn at least {spec.MinSpawnGoalDistance} from the goal after "
                        + $"{spec.MaxSampleAttempts} attempts; SpawnArea is probably too small "
                        + "for MinSpawnGoalDistance.");
                }
                spawn = SampleInAabb(rng, spec.SpawnArea);
            }
            while (spawn.DistanceTo(goal) < spec.MinSpawnGoalDistance);
        }

        float yaw = spec.RandomizeSpawnFacing
            ? (float)(rng.NextDouble() * Mathf.Tau)
            : sceneDefaults.SpawnYaw;

        Vector3? trap = sceneDefaults.TrapPosition;
        if (spec.RandomizeTrap && sceneDefaults.TrapPosition.HasValue)
        {
            trap = rng.NextDouble() < spec.TrapOnPathProbability
                ? PointOnSegment(
                    spawn,
                    goal,
                    (float)rng.NextDouble(),
                    // Strictly inside +/- half-extent, so the trap actually intersects the
                    // direct route rather than merely touching it.
                    (float)(rng.NextDouble() * 2.0 - 1.0) * spec.TrapHalfExtent * 0.99f)
                : SampleInAabb(rng, spec.TrapArea);
        }

        return new LayoutSample
        {
            SpawnPosition = spawn,
            SpawnYaw = yaw,
            GoalPosition = goal,
            TrapPosition = trap,
        };
    }
}
