using System;

namespace MazeBots;

/// Everything about the Crypt that is the same for every level, read from configs/crypt.cfg.
public record CryptConfig(
    CryptRules Rules,
    RoleStats Hero,
    RoleStats Swarmer,
    RoleStats Shooter,
    RoleStats Brute,
    float RoundSeconds,
    float HealAmount)
{
    /// Throws InvalidOperationException if a key is missing or its value can't work.
    public static CryptConfig Load(ConfigSource source) => new(
        Rules: CryptRules.Load(source),
        Hero: RoleStats.Load(source, "hero"),
        Swarmer: RoleStats.Load(source, "swarmer"),
        Shooter: RoleStats.Load(source, "shooter"),
        Brute: RoleStats.Load(source, "brute"),
        RoundSeconds: source.RequirePositive("round", "seconds"),
        HealAmount: source.RequirePositive("round", "heal_amount"));

    /// An elite of strength S is worth S brutes. Health and damage multiply each other's
    /// effect, so each grows by the square root.
    public RoleStats StatsOf(EnemyKind kind, float eliteStrength) => kind switch
    {
        EnemyKind.Swarmer => Swarmer,
        EnemyKind.Shooter => Shooter,
        EnemyKind.Brute => Brute,
        EnemyKind.Elite => Brute with
        {
            Health = Brute.Health * MathF.Sqrt(eliteStrength),
            Damage = Brute.Damage * MathF.Sqrt(eliteStrength),
        },
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
