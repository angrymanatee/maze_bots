using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CryptGeneratorTests
{
    private const int SeedCount = 300;

    [TestCase]
    public void SameKnobsAndSeed_SameLevel()
    {
        string Draw(int seed) => CryptWorld.Describe(CryptWorld.Generate(CryptWorld.Knobs, seed));

        AssertThat(Draw(5)).IsEqual(Draw(5));
        AssertThat(Draw(5)).IsNotEqual(Draw(6));
    }

    /// Fails if a level recorded under an older build would no longer come out the same.
    /// Update the expected values only when breaking old recordings is intended.
    [TestCase]
    public void Seed1_IsPinned()
    {
        CryptLevel level = CryptWorld.Generate(CryptWorld.Knobs, 1);

        AssertThat(string.Join(" ", level.Rooms.Select(room => $"{room.Cell.X},{room.Cell.Y}")))
            .IsEqual("0,0 0,-1 0,1 -1,-1 0,2 1,-1 -1,2");
        AssertThat(string.Join(" ", level.Doors.Select(door => $"{door.RoomA}-{door.RoomB}")))
            .IsEqual("0-1 0-2 1-3 2-4 1-5 4-6");
        AssertThat(string.Join(" | ", level.Rooms.Select(room => string.Join(" ", room.Enemies))))
            .IsEqual(" | Shooter Swarmer Swarmer | Brute Swarmer | Brute Shooter"
                + " | Swarmer Shooter Shooter | Brute Shooter | Elite Shooter Swarmer");
        AssertThat(level.Exit.DistanceTo(new Vector2(-14.647605f, 22.822754f))).IsLess(1e-3f);
    }

    /// Walks a body a little wider than the player over the floor, with the walls and cover the
    /// game will build. Covers doors, templates and item placement together.
    [TestCase]
    public void EverythingCanBeReachedOnFoot()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(40))
        {
            CryptPlacement placement = CryptPlacement.Sample(level, runSeed: 0);
            HashSet<Vector2I> reached = Walk(level, placement.Hero);
            IEnumerable<Vector2> targets = level.Rooms.SelectMany(room => room.Healing)
                .Concat(placement.Enemies.Select(enemy => enemy.Position))
                .Append(level.Exit);

            foreach (Vector2 target in targets)
            {
                AssertThat(IsReached(reached, target))
                    .OverrideFailureMessage($"seed {level.Seed}: nothing reaches {target}\n{level.Knobs}")
                    .IsTrue();
            }
        }
    }

    [TestCase]
    public void OuterWalls_LeaveNoWayOut()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(20))
        {
            HashSet<Vector2I> cells = level.Rooms.Select(room => room.Cell).ToHashSet();
            HashSet<Vector2I> reached = Walk(level, CryptPlacement.Sample(level, 0).Hero);

            foreach (Vector2I step in reached)
            {
                Vector2 cell = (Vector2)step * WalkStep / CryptGenerator.RoomSize;
                AssertThat(cells.Contains(new Vector2I(Mathf.RoundToInt(cell.X), Mathf.RoundToInt(cell.Y)))).IsTrue();
            }
        }
    }

    [TestCase]
    public void Rooms_MatchTheKnobAndNeverOverlap()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(SeedCount))
        {
            AssertThat(level.Rooms.Length).IsEqual(level.Knobs.Rooms);
            AssertThat(level.Rooms.Select(room => room.Cell).Distinct().Count()).IsEqual(level.Knobs.Rooms);
        }
    }

    [TestCase]
    public void Elite_IsAloneOfItsKindInTheFurthestRoom()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(SeedCount))
        {
            CryptRoom[] withElite = level.Rooms.Where(room => room.Enemies.Contains(EnemyKind.Elite)).ToArray();

            AssertThat(withElite.Length).IsEqual(1);
            AssertThat(withElite[0].Index).IsEqual(level.EliteRoom);
            AssertThat(withElite[0].Enemies.Count(kind => kind == EnemyKind.Elite)).IsEqual(1);
            AssertThat(withElite[0].Depth).IsEqual(level.Rooms.Max(room => room.Depth));
            AssertThat(withElite[0].Floor.HasPoint(level.Exit)).IsTrue();
        }
    }

    [TestCase]
    public void StartRoom_HasNoEnemiesOrHealing()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(SeedCount))
        {
            CryptRoom start = level.Rooms[CryptLevel.StartRoom];
            AssertThat(start.Enemies.Length).IsEqual(0);
            AssertThat(start.Healing.Length).IsEqual(0);
            AssertThat(level.Rooms.Sum(room => room.Healing.Length)).IsEqual(level.Knobs.Healing);
        }
    }

    [TestCase]
    public void NoRoom_GoesOverThePointCap()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(SeedCount))
        {
            foreach (CryptRoom room in level.Rooms)
            {
                AssertThat(room.Enemies.Sum(CryptWorld.Rules.CostOf)).IsLessEqual(CryptWorld.Rules.MaxRoomPoints);
            }
        }
    }

    [TestCase]
    public void BudgetGrowth_RisesToItsFullValueAtTheElite()
    {
        // One-point enemies spend every budget exactly.
        CryptKnobs knobs = OnlySwarmers with { EnemyBudget = 4, BudgetGrowth = 1.0f };
        for (int seed = 0; seed < SeedCount; seed++)
        {
            CryptLevel level = CryptWorld.Generate(knobs, seed);
            int Points(CryptRoom room) => room.Enemies.Sum(CryptWorld.Rules.CostOf);

            AssertThat(Points(level.Rooms[level.EliteRoom])).IsEqual(8);
            foreach (CryptRoom room in level.Rooms.Where(room => room.Depth == 1 && room.Index != level.EliteRoom))
            {
                AssertThat(Points(room)).IsEqual(4);
            }
        }
    }

    [TestCase]
    public void BudgetTooSmallForAnyEnemy_CarriesToLaterRooms()
    {
        CryptKnobs knobs = CryptWorld.Knobs with
        {
            Rooms = 10, EnemyBudget = 1, BudgetGrowth = 0.0f, SwarmerShare = 0.0f, ShooterShare = 0.0f,
        };
        CryptLevel level = CryptWorld.Generate(knobs, 3);

        // Eight rooms of one point each, before the elite's.
        AssertThat(level.Rooms.Sum(room => room.Enemies.Count(kind => kind == EnemyKind.Brute))).IsEqual(2);
    }

    [TestCase]
    public void Shares_SetTheMix()
    {
        CryptKnobs knobs = CryptWorld.Knobs with { SwarmerShare = 0.25f, ShooterShare = 0.75f, BruteShare = 0.0f };
        EnemyKind[] kinds = Enumerable.Range(0, SeedCount)
            .SelectMany(seed => CryptWorld.Generate(knobs, seed).Rooms)
            .SelectMany(room => room.Enemies)
            .Where(kind => kind != EnemyKind.Elite)
            .ToArray();
        float shooters = kinds.Count(kind => kind == EnemyKind.Shooter) / (float)kinds.Length;

        AssertThat(kinds.Contains(EnemyKind.Brute)).IsFalse();
        // Below 0.75, because a last odd point can only buy a swarmer.
        AssertThat(shooters).IsBetween(0.5f, 0.75f);
    }

    [TestCase]
    public void ExtraDoorChance_OnlyAddsDoors()
    {
        int added = 0;
        for (int seed = 0; seed < SeedCount; seed++)
        {
            (int, int)[] Doors(float chance) => CryptWorld
                .Generate(CryptWorld.Knobs with { ExtraDoorChance = chance }, seed)
                .Doors.Select(door => (door.RoomA, door.RoomB)).ToArray();
            (int, int)[] none = Doors(0.0f), some = Doors(0.25f), many = Doors(0.5f);

            AssertThat(none.Length).IsEqual(CryptWorld.Knobs.Rooms - 1);
            AssertThat(none.Except(some).Any()).IsFalse();
            AssertThat(some.Except(many).Any()).IsFalse();
            added += many.Length - none.Length;
        }
        AssertThat(added).IsGreater(0);
    }

    /// The tuner compares settings on the same seeds, so one knob mustn't reshuffle the rest.
    [TestCase]
    public void ChangingCover_LeavesRoomsDoorsAndEnemiesAlone()
    {
        string Rest(int cover)
        {
            CryptLevel level = CryptWorld.Generate(CryptWorld.Knobs with { CoverPerRoom = cover }, 11);
            return string.Join("\n", level.Rooms.Select(room => $"{room.Cell} {string.Join(",", room.Enemies)}"))
                + string.Join("\n", level.Doors.Select(door => door.ToString()));
        }

        AssertThat(Rest(0)).IsEqual(Rest(4));
    }

    [TestCase]
    public void Cover_MatchesTheKnob()
    {
        for (int blocks = 0; blocks <= CryptTemplates.BlocksPerTemplate; blocks++)
        {
            CryptLevel level = CryptWorld.Generate(CryptWorld.Knobs with { CoverPerRoom = blocks }, 2);
            AssertThat(level.Rooms.All(room => room.Cover.Length == blocks)).IsTrue();
        }
    }

    [TestCase]
    public void Templates_KeepTheLanesClear()
    {
        var middle = new Rect2(-3.5f, -3.5f, 7.0f, 7.0f);
        for (int template = 0; template < CryptTemplates.Count; template++)
        {
            for (int turns = 0; turns < 4; turns++)
            {
                Rect2[] blocks = CryptTemplates.Place(
                    template, turns, CryptTemplates.BlocksPerTemplate, Vector2.Zero);
                AssertThat(blocks.Length).IsEqual(CryptTemplates.BlocksPerTemplate);
                for (int i = 0; i < blocks.Length; i++)
                {
                    AssertThat(middle.Encloses(blocks[i])).IsTrue();
                    for (int j = i + 1; j < blocks.Length; j++)
                    {
                        // Grown by just under half the promised 1 m gap each.
                        bool touching = blocks[i].Grow(0.49f).Intersects(blocks[j].Grow(0.49f));
                        bool diagonal = CornerGap(blocks[i], blocks[j]) >= 1.0f;
                        AssertThat(!touching || diagonal).IsTrue();
                    }
                }
            }
        }
    }

    [TestCase]
    public void RoomAt_ChangesOnlyOnAnotherRoomsFloor()
    {
        CryptLevel level = CryptWorld.Generate(CryptWorld.Knobs, 1);
        CryptDoor door = level.Doors[0];
        Vector2 inA = level.Rooms[door.RoomA].Floor.GetCenter(), inB = level.Rooms[door.RoomB].Floor.GetCenter();

        AssertThat(level.RoomAt(inB, previous: door.RoomA)).IsEqual(door.RoomB);
        AssertThat(level.RoomAt(door.Position, previous: door.RoomA)).IsEqual(door.RoomA);
        AssertThat(level.RoomAt(door.Position, previous: door.RoomB)).IsEqual(door.RoomB);
        AssertThat(level.RoomAt(inA, previous: door.RoomB)).IsEqual(door.RoomA);
    }

    [TestCase]
    public void NextDoor_IsAlwaysOneRoomCloser()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(50))
        {
            // Depth is the distance from the start room, so walk from everywhere to there.
            foreach (CryptRoom room in level.Rooms.Skip(1))
            {
                CryptDoor door = level.NextDoor(room.Index, CryptLevel.StartRoom);
                int next = door.RoomA == room.Index ? door.RoomB : door.RoomA;

                AssertThat(door.Joins(room.Index)).IsTrue();
                AssertThat(level.Rooms[next].Depth).IsEqual(room.Depth - 1);
            }
        }
    }

    [TestCase]
    public void KnobOutOfRange_ThrowsNamingIt()
    {
        AssertThrown(() => CryptWorld.Generate(CryptWorld.Knobs with { Rooms = 11 }, 0))
            .IsInstanceOf<ArgumentException>()
            .HasMessage("Rooms is 11, outside 4 to 10");
        AssertThrown(() => CryptWorld.Generate(CryptWorld.Knobs with { BudgetGrowth = float.NaN }, 0))
            .IsInstanceOf<ArgumentException>();
    }

    [TestCase]
    public void AllSharesZero_Throws()
    {
        CryptKnobs knobs = OnlySwarmers with { SwarmerShare = 0.0f };

        AssertThrown(() => CryptWorld.Generate(knobs, 0))
            .IsInstanceOf<ArgumentException>()
            .HasMessage("At least one enemy share must be above 0");
    }

    private static CryptKnobs OnlySwarmers => CryptWorld.Knobs with { ShooterShare = 0.0f, BruteShare = 0.0f };

    private const float WalkStep = 0.25f;

    private static HashSet<Vector2I> Walk(CryptLevel level, Vector2 from)
    {
        // The player's radius is 0.25 m.
        const float bodyRadius = 0.3f;
        Rect2[] solid = level.Walls.Concat(level.Rooms.SelectMany(room => room.Cover))
            .Select(block => block.Grow(bodyRadius)).ToArray();
        var start = (Vector2I)(from / WalkStep).Round();
        var reached = new HashSet<Vector2I> { start };
        var queue = new Queue<Vector2I>(reached);
        while (queue.TryDequeue(out Vector2I step))
        {
            foreach (var move in new Vector2I[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) })
            {
                Vector2I next = step + move;
                if (next.X is > -600 and < 600 && next.Y is > -600 and < 600
                    && !reached.Contains(next)
                    && !solid.Any(block => block.HasPoint((Vector2)next * WalkStep)))
                {
                    reached.Add(next);
                    queue.Enqueue(next);
                }
            }
        }
        return reached;
    }

    private static bool IsReached(HashSet<Vector2I> reached, Vector2 target) =>
        reached.Contains((Vector2I)(target / WalkStep).Round());

    private static float CornerGap(Rect2 a, Rect2 b) => new Vector2(
        Mathf.Max(0.0f, Mathf.Max(a.Position.X - b.End.X, b.Position.X - a.End.X)),
        Mathf.Max(0.0f, Mathf.Max(a.Position.Y - b.End.Y, b.Position.Y - a.End.Y))).Length();
}
