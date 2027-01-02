using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

/// Shortest paths around cover, in the XZ plane (Vector2.Y is world Z). Free of nodes so it
/// is covered by the plain unit suite.
public static class ChaseNavigator
{
    // Path corners sit just outside the grown blocks, so walking along an edge isn't blocked.
    private const float CornerMargin = 0.01f;
    private const float EdgeTolerance = 0.001f;

    /// Where to head now to reach `to` by the shortest route that keeps `clearance` from every
    /// obstacle. A start or target closer than that is treated as if on the nearest edge.
    public static Vector2 NextWaypoint(Vector2 from, Vector2 to, Rect2[] obstacles, float clearance)
    {
        Rect2[] blocks = obstacles.Select(obstacle => obstacle.Grow(clearance)).ToArray();
        Vector2 start = MoveToEdge(from, blocks);
        Vector2 target = MoveToEdge(to, blocks);

        var points = new List<Vector2> { target, start };
        foreach (Rect2 block in blocks)
        {
            Rect2 outer = block.Grow(CornerMargin);
            points.Add(outer.Position);
            points.Add(outer.End);
            points.Add(new Vector2(outer.Position.X, outer.End.Y));
            points.Add(new Vector2(outer.End.X, outer.Position.Y));
        }

        // Dijkstra outward from the target, so the start's predecessor is its next waypoint.
        const int targetIndex = 0, startIndex = 1;
        float[] distances = Enumerable.Repeat(float.PositiveInfinity, points.Count).ToArray();
        int[] towardTarget = new int[points.Count];
        var unvisited = Enumerable.Range(0, points.Count).ToHashSet();
        distances[targetIndex] = 0.0f;
        while (unvisited.Count > 0)
        {
            int nearest = unvisited.MinBy(index => distances[index]);
            if (nearest == startIndex || float.IsInfinity(distances[nearest]))
            {
                break;
            }
            unvisited.Remove(nearest);
            foreach (int other in unvisited)
            {
                float distance = distances[nearest] + points[nearest].DistanceTo(points[other]);
                if (distance < distances[other] && !IsBlocked(points[nearest], points[other], blocks))
                {
                    distances[other] = distance;
                    towardTarget[other] = nearest;
                }
            }
        }
        // Without a route the index stays 0, the target: head straight for it.
        int next = towardTarget[startIndex];
        // Rounding can leave a corner just reached as the next stop, which would mean standing
        // there for good.
        while (next != targetIndex && points[next].DistanceTo(start) < CornerMargin)
        {
            next = towardTarget[next];
        }
        return points[next];
    }

    private static Vector2 MoveToEdge(Vector2 point, Rect2[] blocks)
    {
        foreach (Rect2 block in blocks)
        {
            float left = point.X - block.Position.X, right = block.End.X - point.X;
            float top = point.Y - block.Position.Y, bottom = block.End.Y - point.Y;
            float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(top, bottom));
            if (nearest <= 0.0f)
            {
                continue;
            }
            return nearest == left ? new Vector2(block.Position.X, point.Y)
                : nearest == right ? new Vector2(block.End.X, point.Y)
                : nearest == top ? new Vector2(point.X, block.Position.Y)
                : new Vector2(point.X, block.End.Y);
        }
        return point;
    }

    /// True if the straight line between two points passes through any block.
    public static bool IsBlocked(Vector2 from, Vector2 to, Rect2[] blocks) =>
        blocks.Any(block => CrossesInterior(from, to, block.Grow(-EdgeTolerance)));

    /// Clips the segment against the block's two slabs; it crosses if any length is left.
    private static bool CrossesInterior(Vector2 from, Vector2 to, Rect2 block)
    {
        Vector2 travel = to - from;
        float enter = 0.0f, exit = 1.0f;
        for (int axis = 0; axis < 2; axis++)
        {
            if (Mathf.IsZeroApprox(travel[axis]))
            {
                if (from[axis] <= block.Position[axis] || from[axis] >= block.End[axis])
                {
                    return false;
                }
                continue;
            }
            float first = (block.Position[axis] - from[axis]) / travel[axis];
            float second = (block.End[axis] - from[axis]) / travel[axis];
            enter = Mathf.Max(enter, Mathf.Min(first, second));
            exit = Mathf.Min(exit, Mathf.Max(first, second));
        }
        return enter < exit;
    }
}
