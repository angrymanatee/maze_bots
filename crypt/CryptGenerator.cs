using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

/// Builds a Crypt level from knobs and a seed. Free of nodes, so the whole seed-to-level
/// contract is covered by the plain unit suite.
///
/// Each part draws from its own random stream. Turning one knob therefore leaves unrelated
/// parts alone, and a tuner comparing two settings on one seed sees that knob's effect
/// rather than a reshuffled level. Changing the streams or the order of draws within one
/// silently changes every recorded level.
public static class CryptGenerator
{
    /// Distance between neighbouring room centres.
    public const float RoomSize = 12.0f;
    public const float WallThickness = 0.5f;
    public const float DoorWidth = 2.5f;

    /// How far pickups and the exit keep from walls and cover.
    public const float ItemClearance = 0.75f;
    private const float ItemSpacing = 1.5f;

    private static readonly Vector2I[] Directions = { new(1, 0), new(0, 1), new(-1, 0), new(0, -1) };

    public enum Stream
    {
        Rooms,
        Doors,
        Cover,
        Enemies,
        Items,
        /// Used by CryptPlacement, which mixes in the run seed.
        Placement,
        /// Used by the map when it makes up the knobs itself.
        Knobs,
    }

    /// Throws ArgumentException if a knob is out of range.
    public static CryptLevel Generate(CryptKnobs knobs, int seed, CryptRules rules)
    {
        knobs.Validate(rules);
        (List<Vector2I> cells, List<(int A, int B)> links) = GrowRooms(StreamOf(seed, Stream.Rooms), knobs.Rooms);
        AddLoops(StreamOf(seed, Stream.Doors), cells, links, knobs.ExtraDoorChance);

        int[] depths = DepthsFromStart(cells.Count, links);
        int eliteRoom = Array.IndexOf(depths, depths.Max());
        Rect2[][] cover = PlaceCover(StreamOf(seed, Stream.Cover), cells, knobs.CoverPerRoom);
        EnemyKind[][] enemies = BuyEnemies(StreamOf(seed, Stream.Enemies), knobs, rules, depths, eliteRoom);
        (Vector2 exit, List<Vector2>[] healing) =
            PlaceItems(StreamOf(seed, Stream.Items), cells, cover, eliteRoom, knobs.Healing);

        CryptRoom[] rooms = cells.Select((cell, index) => new CryptRoom(
            index, cell, depths[index], FloorOf(cell), cover[index], enemies[index], healing[index].ToArray()))
            .ToArray();
        CryptDoor[] doors = links
            .Select(link => new CryptDoor(link.A, link.B, (CentreOf(cells[link.A]) + CentreOf(cells[link.B])) / 2.0f))
            .ToArray();
        return new CryptLevel(knobs, seed, rooms, doors, BuildWalls(cells, links), eliteRoom, exit);
    }

    /// A random point on a room's floor that keeps `clearance` from its walls and cover and
    /// passes `accept`. Throws InvalidOperationException if it can't find one.
    public static Vector2 SampleFloor(
        Random rng, Rect2 floor, Rect2[] cover, float clearance, Predicate<Vector2> accept, string what)
    {
        const int maxAttempts = 1000;
        Rect2 inner = floor.Grow(-clearance);
        var area = new Aabb(
            new Vector3(inner.Position.X, 0.0f, inner.Position.Y), new Vector3(inner.Size.X, 0.0f, inner.Size.Y));
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 point = LayoutSampler.SampleInAabb(rng, area);
            var flat = new Vector2(point.X, point.Z);
            if (LayoutSampler.IsClear(point, cover, clearance) && accept(flat))
            {
                return flat;
            }
        }
        throw new InvalidOperationException($"No room for {what} after {maxAttempts} attempts");
    }

    public static int SeedOf(int levelSeed, Stream stream) => LayoutSampler.DeriveSeed(levelSeed, (int)stream);

    private static Random StreamOf(int levelSeed, Stream stream) => new(SeedOf(levelSeed, stream));

    private static Vector2 CentreOf(Vector2I cell) => new Vector2(cell.X, cell.Y) * RoomSize;

    private static Rect2 FloorOf(Vector2I cell)
    {
        float size = RoomSize - WallThickness;
        return new Rect2(CentreOf(cell) - Vector2.One * size / 2.0f, Vector2.One * size);
    }

    /// Adds rooms one at a time beside a random earlier one, so the links form a tree and
    /// every room is reachable. A longer list starts with the same rooms as a shorter one.
    private static (List<Vector2I>, List<(int A, int B)>) GrowRooms(Random rng, int count)
    {
        var cells = new List<Vector2I> { Vector2I.Zero };
        var links = new List<(int A, int B)>();
        while (cells.Count < count)
        {
            (int parent, Vector2I cell)[] openings = cells
                .SelectMany((cell, index) => Directions.Select(direction => (index, cell + direction)))
                .Where(opening => !cells.Contains(opening.Item2))
                .ToArray();
            (int parent, Vector2I cell) chosen = openings[rng.Next(openings.Length)];
            links.Add((chosen.parent, cells.Count));
            cells.Add(chosen.cell);
        }
        return (cells, links);
    }

    /// Opens each remaining wall between neighbours with the given chance. One draw per wall
    /// whatever the chance, so raising it only ever adds doors.
    private static void AddLoops(Random rng, List<Vector2I> cells, List<(int A, int B)> links, float chance)
    {
        for (int a = 0; a < cells.Count; a++)
        {
            for (int b = a + 1; b < cells.Count; b++)
            {
                bool neighbours = (cells[a] - cells[b]).LengthSquared() == 1;
                if (neighbours && !links.Contains((a, b)) && rng.NextDouble() < chance)
                {
                    links.Add((a, b));
                }
            }
        }
    }

    private static int[] DepthsFromStart(int roomCount, List<(int A, int B)> links)
    {
        int[] depths = Enumerable.Repeat(-1, roomCount).ToArray();
        depths[CryptLevel.StartRoom] = 0;
        var queue = new Queue<int>(new[] { CryptLevel.StartRoom });
        while (queue.TryDequeue(out int room))
        {
            foreach ((int a, int b) in links.Where(link => link.A == room || link.B == room))
            {
                int next = a == room ? b : a;
                if (depths[next] < 0)
                {
                    depths[next] = depths[room] + 1;
                    queue.Enqueue(next);
                }
            }
        }
        return depths;
    }

    private static Rect2[][] PlaceCover(Random rng, List<Vector2I> cells, int blocks) => cells
        .Select(cell => CryptTemplates.Place(rng.Next(CryptTemplates.Count), rng.Next(4), blocks, CentreOf(cell)))
        .ToArray();

    /// Spends each room's budget, nearest room first and the elite's last. Points too few for
    /// any wanted enemy carry over to the next room, so a level of brutes on a small budget
    /// has a brute every few rooms rather than none.
    private static EnemyKind[][] BuyEnemies(
        Random rng, CryptKnobs knobs, CryptRules rules, int[] depths, int eliteRoom)
    {
        EnemyKind[][] bought = Enumerable.Repeat(Array.Empty<EnemyKind>(), depths.Length).ToArray();
        int carried = 0;
        IEnumerable<int> order = Enumerable.Range(0, depths.Length)
            .Where(room => room != CryptLevel.StartRoom)
            .OrderBy(room => room == eliteRoom)
            .ThenBy(room => depths[room]);
        foreach (int room in order)
        {
            var enemies = new List<EnemyKind>();
            int points = Math.Min(
                carried + RoomBudget(knobs, depths[room], depths[eliteRoom]), rules.MaxRoomPoints);
            if (room == eliteRoom)
            {
                // Always present, even if the room can't afford it.
                enemies.Add(EnemyKind.Elite);
                points -= rules.BruteCost;
            }
            while (PickEnemy(rng, knobs, rules, points) is EnemyKind kind)
            {
                enemies.Add(kind);
                points -= rules.CostOf(kind);
            }
            carried = points;
            bought[room] = enemies.ToArray();
        }
        return bought;
    }

    /// Grows in a straight line from EnemyBudget beside the start to its full growth at the elite.
    private static int RoomBudget(CryptKnobs knobs, int depth, int maxDepth)
    {
        float progress = maxDepth > 1 ? (depth - 1.0f) / (maxDepth - 1.0f) : 1.0f;
        return Mathf.RoundToInt(knobs.EnemyBudget * (1.0f + knobs.BudgetGrowth * progress));
    }

    /// Draws by share among the kinds that `points` can buy, or null if there are none.
    private static EnemyKind? PickEnemy(Random rng, CryptKnobs knobs, CryptRules rules, int points)
    {
        (EnemyKind Kind, float Share)[] options = new[]
            {
                (EnemyKind.Swarmer, knobs.SwarmerShare),
                (EnemyKind.Shooter, knobs.ShooterShare),
                (EnemyKind.Brute, knobs.BruteShare),
            }
            .Where(option => option.Item2 > 0.0f && rules.CostOf(option.Item1) <= points)
            .ToArray();
        if (options.Length == 0)
        {
            return null;
        }
        double draw = rng.NextDouble() * options.Sum(option => option.Share);
        foreach ((EnemyKind kind, float share) in options)
        {
            draw -= share;
            if (draw < 0.0)
            {
                return kind;
            }
        }
        // Rounding can leave a sliver past the last share.
        return options[^1].Kind;
    }

    private static (Vector2 Exit, List<Vector2>[] Healing) PlaceItems(
        Random rng, List<Vector2I> cells, Rect2[][] cover, int eliteRoom, int healingCount)
    {
        Vector2 exit = SampleFloor(
            rng, FloorOf(cells[eliteRoom]), cover[eliteRoom], ItemClearance, _ => true, "the exit");
        List<Vector2>[] healing = cells.Select(_ => new List<Vector2>()).ToArray();
        for (int pickup = 0; pickup < healingCount; pickup++)
        {
            // Never the start room, where the hero is always at full health.
            int room = rng.Next(1, cells.Count);
            healing[room].Add(SampleFloor(
                rng, FloorOf(cells[room]), cover[room], ItemClearance,
                point => healing[room].All(other => other.DistanceTo(point) >= ItemSpacing)
                    && (room != eliteRoom || exit.DistanceTo(point) >= ItemSpacing),
                "a healing pickup"));
        }
        return (exit, healing);
    }

    private static Rect2[] BuildWalls(List<Vector2I> cells, List<(int A, int B)> links)
    {
        var walls = new List<Rect2>();
        for (int room = 0; room < cells.Count; room++)
        {
            foreach (Vector2I direction in Directions)
            {
                int neighbour = cells.IndexOf(cells[room] + direction);
                // Neighbours share one wall, built by the lower-numbered room.
                if (neighbour >= 0 && neighbour < room)
                {
                    continue;
                }
                var outward = new Vector2(direction.X, direction.Y);
                var along = new Vector2(Mathf.Abs(outward.Y), Mathf.Abs(outward.X));
                Vector2 middle = CentreOf(cells[room]) + outward * RoomSize / 2.0f;
                // Long enough to fill the corners where walls meet.
                float halfLength = (RoomSize + WallThickness) / 2.0f;
                if (neighbour >= 0 && links.Contains((room, neighbour)))
                {
                    float halfDoor = DoorWidth / 2.0f;
                    walls.Add(WallAlong(middle, along, -halfLength, -halfDoor));
                    walls.Add(WallAlong(middle, along, halfDoor, halfLength));
                }
                else
                {
                    walls.Add(WallAlong(middle, along, -halfLength, halfLength));
                }
            }
        }
        return walls.ToArray();
    }

    private static Rect2 WallAlong(Vector2 middle, Vector2 along, float from, float to)
    {
        Vector2 across = new Vector2(along.Y, along.X) * WallThickness;
        return new Rect2(middle + along * from - across / 2.0f, along * (to - from) + across);
    }
}
