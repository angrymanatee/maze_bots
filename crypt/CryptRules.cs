using System;

namespace MazeBots;

/// The values a knob may take, both ends included.
public record KnobRange(float Min, float Max)
{
    public bool Contains(float value) => value >= Min && value <= Max;
}

/// The limits a Crypt level is generated within, read from configs/crypt.cfg. Costs and
/// MaxRoomPoints are in enemy-budget points.
public record CryptRules(
    int SwarmerCost,
    int ShooterCost,
    int BruteCost,
    int MaxRoomPoints,
    KnobRange Rooms,
    KnobRange ExtraDoorChance,
    KnobRange CoverPerRoom,
    KnobRange EnemyBudget,
    KnobRange BudgetGrowth,
    KnobRange EnemyShare,
    KnobRange Healing,
    KnobRange EliteStrength)
{
    /// Throws InvalidOperationException if a key is missing or its value can't work.
    public static CryptRules Load(ConfigSource source) => new(
        SwarmerCost: RequireCost(source, "cost", "swarmer"),
        ShooterCost: RequireCost(source, "cost", "shooter"),
        BruteCost: RequireCost(source, "cost", "brute"),
        MaxRoomPoints: RequireCost(source, "room", "max_points"),
        Rooms: LoadRange(source, "rooms", lowest: 2),
        ExtraDoorChance: LoadRange(source, "extra_door_chance"),
        CoverPerRoom: LoadRange(source, "cover_per_room", lowest: 0, highest: CryptTemplates.BlocksPerTemplate),
        EnemyBudget: LoadRange(source, "enemy_budget"),
        BudgetGrowth: LoadRange(source, "budget_growth"),
        EnemyShare: LoadRange(source, "enemy_share"),
        Healing: LoadRange(source, "healing"),
        EliteStrength: LoadRange(source, "elite_strength"));

    public int CostOf(EnemyKind kind) => kind switch
    {
        EnemyKind.Swarmer => SwarmerCost,
        EnemyKind.Shooter => ShooterCost,
        EnemyKind.Brute or EnemyKind.Elite => BruteCost,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    // A free enemy would let a room's budget buy them forever.
    private static int RequireCost(ConfigSource source, string section, string key)
    {
        float value = source.RequireFloat(section, key);
        return value >= 1.0f && value == MathF.Floor(value)
            ? (int)value
            : throw new InvalidOperationException(
                $"{source.ResolvedPath}: [{section}] {key} must be a whole number of at least 1");
    }

    /// `lowest` and `highest` are what the generator can build at all.
    private static KnobRange LoadRange(
        ConfigSource source, string knob, float lowest = 0.0f, float highest = float.PositiveInfinity)
    {
        var range = new KnobRange(source.RequireFloat(knob, "min"), source.RequireFloat(knob, "max"));
        return lowest <= range.Min && range.Min <= range.Max && range.Max <= highest
            ? range
            : throw new InvalidOperationException(
                $"{source.ResolvedPath}: [{knob}] must have {lowest} <= min <= max <= {highest}");
    }
}
