using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

/// Shared Crypt fixtures, free of the Godot runtime.
public static class CryptWorld
{
    /// The same numbers as configs/crypt.cfg, which CryptRulesTests checks.
    public static readonly CryptRules Rules = new(
        SwarmerCost: 1,
        ShooterCost: 2,
        BruteCost: 3,
        MaxRoomPoints: 8,
        Rooms: new(4, 10),
        ExtraDoorChance: new(0.0f, 0.5f),
        CoverPerRoom: new(0, 4),
        EnemyBudget: new(1, 8),
        BudgetGrowth: new(0.0f, 1.0f),
        EnemyShare: new(0.0f, 1.0f),
        Healing: new(0, 4),
        EliteStrength: new(1.0f, 3.0f));

    public static readonly CryptKnobs Knobs = new(
        Rooms: 7,
        ExtraDoorChance: 0.25f,
        CoverPerRoom: 2,
        EnemyBudget: 4,
        BudgetGrowth: 0.5f,
        SwarmerShare: 1.0f,
        ShooterShare: 1.0f,
        BruteShare: 1.0f,
        Healing: 2,
        EliteStrength: 2.0f);

    public static CryptLevel Generate(CryptKnobs knobs, int seed) => CryptGenerator.Generate(knobs, seed, Rules);

    /// Levels with every knob drawn across its full range, plus the most crowded corner.
    public static IEnumerable<CryptLevel> VariedLevels(int count)
    {
        for (int seed = 0; seed < count; seed++)
        {
            yield return Generate(CryptKnobs.Sample(new Random(seed), Rules), seed);
            yield return Generate(
                Knobs with
                {
                    Rooms = 10, CoverPerRoom = 4, EnemyBudget = 8, BudgetGrowth = 1.0f, ExtraDoorChance = 0.5f,
                    ShooterShare = 0.0f, BruteShare = 0.0f, Healing = 4,
                },
                seed);
        }
    }

    /// Every detail of a level as text, since records compare their arrays by reference.
    public static string Describe(CryptLevel level) => string.Join("\n", level.Rooms
        .Select(room => $"{room.Index} {room.Cell} depth {room.Depth} cover {string.Join(" ", room.Cover)} "
            + $"enemies {string.Join(",", room.Enemies)} healing {string.Join(" ", room.Healing)}")
        .Concat(level.Doors.Select(door => $"door {door.RoomA}-{door.RoomB} {door.Position}"))
        .Concat(level.Walls.Select(wall => $"wall {wall}"))
        .Append($"elite {level.EliteRoom} exit {level.Exit}"));
}
