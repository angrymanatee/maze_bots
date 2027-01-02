using System;

namespace MazeBots;

/// The settings that shape a Crypt level, and the only thing the world tuner changes.
/// BudgetGrowth is the extra enemy budget in the furthest room, as a fraction of EnemyBudget.
/// Only the ratio between the three shares matters. EliteStrength is a multiple of a brute's.
public record CryptKnobs(
    int Rooms,
    float ExtraDoorChance,
    int CoverPerRoom,
    int EnemyBudget,
    float BudgetGrowth,
    float SwarmerShare,
    float ShooterShare,
    float BruteShare,
    int Healing,
    float EliteStrength)
{
    /// Throws ArgumentException naming the first knob that is out of range. Nothing is clamped,
    /// so a tuner can't be scored on a level other than the one it asked for.
    public void Validate(CryptRules rules)
    {
        Check(nameof(Rooms), Rooms, rules.Rooms);
        Check(nameof(ExtraDoorChance), ExtraDoorChance, rules.ExtraDoorChance);
        Check(nameof(CoverPerRoom), CoverPerRoom, rules.CoverPerRoom);
        Check(nameof(EnemyBudget), EnemyBudget, rules.EnemyBudget);
        Check(nameof(BudgetGrowth), BudgetGrowth, rules.BudgetGrowth);
        Check(nameof(SwarmerShare), SwarmerShare, rules.EnemyShare);
        Check(nameof(ShooterShare), ShooterShare, rules.EnemyShare);
        Check(nameof(BruteShare), BruteShare, rules.EnemyShare);
        Check(nameof(Healing), Healing, rules.Healing);
        Check(nameof(EliteStrength), EliteStrength, rules.EliteStrength);
        if (SwarmerShare + ShooterShare + BruteShare <= 0.0f)
        {
            throw new ArgumentException("At least one enemy share must be above 0");
        }
    }

    /// Draws every knob evenly across its full range.
    public static CryptKnobs Sample(Random rng, CryptRules rules) => new(
        Rooms: DrawInt(rng, rules.Rooms),
        ExtraDoorChance: Draw(rng, rules.ExtraDoorChance),
        CoverPerRoom: DrawInt(rng, rules.CoverPerRoom),
        EnemyBudget: DrawInt(rng, rules.EnemyBudget),
        BudgetGrowth: Draw(rng, rules.BudgetGrowth),
        SwarmerShare: Draw(rng, rules.EnemyShare),
        ShooterShare: Draw(rng, rules.EnemyShare),
        BruteShare: Draw(rng, rules.EnemyShare),
        Healing: DrawInt(rng, rules.Healing),
        EliteStrength: Draw(rng, rules.EliteStrength));

    private static void Check(string knob, float value, KnobRange range)
    {
        if (!range.Contains(value))
        {
            throw new ArgumentException($"{knob} is {value}, outside {range.Min} to {range.Max}");
        }
    }

    private static float Draw(Random rng, KnobRange range) =>
        range.Min + (float)rng.NextDouble() * (range.Max - range.Min);

    private static int DrawInt(Random rng, KnobRange range) => rng.Next((int)range.Min, (int)range.Max + 1);
}
