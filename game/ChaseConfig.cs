using System;

namespace MazeBots;

/// Rules and balance numbers for the chase, read from configs/chase.cfg.
public record ChaseConfig(
    RoleStats Runner,
    RoleStats Defender,
    float RoundSeconds,
    float RespawnSeconds,
    float RespawnMinGoalDistance,
    float RespawnMinRunnerDistance,
    float WinReward)
{
    /// Throws InvalidOperationException if any key is missing, so a typo can't quietly
    /// change the balance.
    public static ChaseConfig Load(ConfigSource source) => new(
        Runner: LoadRole(source, "runner"),
        Defender: LoadRole(source, "defender"),
        RoundSeconds: source.RequireFloat("round", "seconds"),
        RespawnSeconds: source.RequireFloat("respawn", "seconds"),
        RespawnMinGoalDistance: source.RequireFloat("respawn", "min_goal_distance"),
        RespawnMinRunnerDistance: source.RequireFloat("respawn", "min_runner_distance"),
        WinReward: source.RequireFloat("round", "win_reward"));

    private static RoleStats LoadRole(ConfigSource source, string role) => new(
        Health: source.RequireFloat(role, "health"),
        Speed: source.RequireFloat(role, "speed"),
        Attack: ParseAttack(source.RequireString(role, "attack"), role),
        Damage: source.RequireFloat(role, "damage"),
        Ammo: (int)source.RequireFloat(role, "ammo"),
        Cooldown: source.RequireFloat(role, "cooldown"));

    private static Action ParseAttack(string name, string role) => name switch
    {
        "ranged" => Action.Ranged,
        "melee" => Action.Melee,
        _ => throw new InvalidOperationException(
            $"[{role}] attack must be \"ranged\" or \"melee\", not \"{name}\""),
    };
}
