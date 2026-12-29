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
    /// Throws InvalidOperationException if a key is missing or can't be zero, so a typo can't quietly
    /// change the balance.
    public static ChaseConfig Load(ConfigSource source) => new(
        Runner: LoadRole(source, "runner"),
        Defender: LoadRole(source, "defender"),
        RoundSeconds: RequirePositive(source, "round", "seconds"),
        RespawnSeconds: RequirePositive(source, "respawn", "seconds"),
        RespawnMinGoalDistance: source.RequireFloat("respawn", "min_goal_distance"),
        RespawnMinRunnerDistance: source.RequireFloat("respawn", "min_runner_distance"),
        WinReward: source.RequireFloat("round", "win_reward"));

    // Godot's timers ignore a zero wait and keep their previous one.
    private static float RequirePositive(ConfigSource source, string section, string key)
    {
        float value = source.RequireFloat(section, key);
        return value > 0.0f
            ? value
            : throw new InvalidOperationException($"{source.ResolvedPath}: [{section}] {key} must be more than 0");
    }

    private static RoleStats LoadRole(ConfigSource source, string role) => new(
        Health: RequirePositive(source, role, "health"),
        Speed: RequirePositive(source, role, "speed"),
        Attack: ParseAttack(source.RequireString(role, "attack"), role),
        Damage: source.RequireFloat(role, "damage"),
        Ammo: (int)source.RequireFloat(role, "ammo"),
        Cooldown: RequirePositive(source, role, "cooldown"));

    private static Action ParseAttack(string name, string role) => name switch
    {
        "ranged" => Action.Ranged,
        "melee" => Action.Melee,
        _ => throw new InvalidOperationException(
            $"[{role}] attack must be \"ranged\" or \"melee\", not \"{name}\""),
    };
}
