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

    /// True if `point` is at least `clearance` from every obstacle in the XZ plane.
    public static bool IsClear(Vector3 point, Rect2[] obstacles, float clearance)
    {
        foreach (Rect2 obstacle in obstacles)
        {
            float gapX = Mathf.Max(obstacle.Position.X - point.X, point.X - obstacle.End.X);
            float gapZ = Mathf.Max(obstacle.Position.Y - point.Z, point.Z - obstacle.End.Y);
            bool inside = gapX < 0.0f && gapZ < 0.0f;
            var gap = new Vector2(Mathf.Max(gapX, 0.0f), Mathf.Max(gapZ, 0.0f));
            if (inside || gap.Length() < clearance)
            {
                return false;
            }
        }
        return true;
    }

    /// Where a killed defender comes back: clear of cover and at least the given distances
    /// from the goal and the runner. If no draw manages that, returns the clear one that came
    /// closest to it, since a round in progress can't be abandoned.
    public static Vector3 SampleRespawn(
        Random rng, LayoutSpec spec, Vector3 goal, Vector3 runner,
        float minGoalDistance, float minRunnerDistance)
    {
        Vector3 best = spec.DefenderArea.GetCenter();
        float bestMargin = float.NegativeInfinity;
        for (int attempt = 0; attempt < spec.MaxSampleAttempts; attempt++)
        {
            Vector3 point = SampleInAabb(rng, spec.DefenderArea);
            if (!IsClear(point, spec.Obstacles, spec.SpawnClearance))
            {
                continue;
            }
            float margin = Mathf.Min(
                point.DistanceTo(goal) - minGoalDistance,
                point.DistanceTo(runner) - minRunnerDistance);
            if (margin >= 0.0f)
            {
                return point;
            }
            if (margin > bestMargin)
            {
                bestMargin = margin;
                best = point;
            }
        }
        return best;
    }

    private static Vector3 SampleUntil(
        Random rng, Aabb area, int maxAttempts, Predicate<Vector3> accept, string failure)
    {
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 point = SampleInAabb(rng, area);
            if (accept(point))
            {
                return point;
            }
        }
        throw new InvalidOperationException($"{failure} after {maxAttempts} attempts.");
    }

    /// Draws one layout. The draw order -- goal, spawn, yaw, trap, defender, defender yaw --
    /// is part of the seed-to-layout contract: reordering it silently invalidates every
    /// layout recorded under an older build.
    public static LayoutSample Sample(Random rng, LayoutSpec spec, LayoutSample sceneDefaults)
    {
        Vector3 goal = spec.RandomizeGoal
            ? SampleUntil(
                rng, spec.GoalArea, spec.MaxSampleAttempts,
                point => IsClear(point, spec.Obstacles, spec.GoalClearance),
                "No goal clear of cover")
            : sceneDefaults.GoalPosition;

        Vector3 spawn = sceneDefaults.SpawnPosition;
        if (spec.RandomizeSpawnPosition)
        {
            spawn = SampleUntil(
                rng, spec.SpawnArea, spec.MaxSampleAttempts,
                point => point.DistanceTo(goal) >= spec.MinSpawnGoalDistance
                    && IsClear(point, spec.Obstacles, spec.SpawnClearance),
                $"No spawn clear of cover and at least {spec.MinSpawnGoalDistance} from the goal");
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

        Vector3? defender = sceneDefaults.DefenderPosition;
        float defenderYaw = sceneDefaults.DefenderYaw;
        if (spec.RandomizeDefender && sceneDefaults.DefenderPosition.HasValue)
        {
            defender = SampleUntil(
                rng, spec.DefenderArea, spec.MaxSampleAttempts,
                point => point.DistanceTo(spawn) >= spec.MinDefenderRunnerDistance
                    && point.DistanceTo(goal) >= spec.MinDefenderGoalDistance
                    && IsClear(point, spec.Obstacles, spec.SpawnClearance),
                "No defender start clear of cover and far enough from the runner and goal");
            defenderYaw = (float)(rng.NextDouble() * Mathf.Tau);
        }

        return new LayoutSample
        {
            SpawnPosition = spawn,
            SpawnYaw = yaw,
            GoalPosition = goal,
            TrapPosition = trap,
            DefenderPosition = defender,
            DefenderYaw = defenderYaw,
        };
    }
}
