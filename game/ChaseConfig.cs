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
        Runner: RoleStats.Load(source, "runner"),
        Defender: RoleStats.Load(source, "defender"),
        RoundSeconds: source.RequirePositive("round", "seconds"),
        RespawnSeconds: source.RequirePositive("respawn", "seconds"),
        RespawnMinGoalDistance: source.RequireFloat("respawn", "min_goal_distance"),
        RespawnMinRunnerDistance: source.RequireFloat("respawn", "min_runner_distance"),
        WinReward: source.RequireFloat("round", "win_reward"));
}
