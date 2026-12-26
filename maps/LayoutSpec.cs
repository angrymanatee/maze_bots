using Godot;

namespace MazeBots;

/// The layout randomisation schema. Config keys under [layout] map one-to-one onto these
/// properties, and MapBase's exports populate the same record as defaults -- one definition
/// rather than a config schema, a set of exports, and a function signature drifting apart.
public record LayoutSpec
{
    public const string Section = "layout";

    public Aabb SpawnArea { get; init; }
    public Aabb GoalArea { get; init; }
    public Aabb TrapArea { get; init; }

    /// Rejection threshold: a spawn closer than this to the goal is redrawn, so no episode
    /// is won by standing still.
    public float MinSpawnGoalDistance { get; init; }

    /// The trap's XZ half-extent, used to bound the perpendicular offset of an on-path trap
    /// so it still intersects the spawn-to-goal segment.
    public float TrapHalfExtent { get; init; }

    /// Probability that the trap is placed on the direct spawn-to-goal route. Strictly
    /// between 0 and 1 in practice: at 1 an unconditional detour is optimal again, which is
    /// the failure this randomisation exists to remove.
    public float TrapOnPathProbability { get; init; }

    public bool RandomizeSpawnPosition { get; init; }
    public bool RandomizeSpawnFacing { get; init; }
    public bool RandomizeGoal { get; init; }
    public bool RandomizeTrap { get; init; }

    public int MaxSampleAttempts { get; init; }

    /// Cover as XZ rectangles. Read from the scene, not the config, so the two can't disagree.
    public Rect2[] Obstacles { get; init; } = System.Array.Empty<Rect2>();

    /// Minimum gap between a player's or the goal's centre and any obstacle.
    public float SpawnClearance { get; init; }
    public float GoalClearance { get; init; }

    public bool RandomizeDefender { get; init; }
    public Aabb DefenderArea { get; init; }
    public float MinDefenderRunnerDistance { get; init; }
    public float MinDefenderGoalDistance { get; init; }

    /// Overlays a config file onto scene-authored defaults. An absent key keeps the default
    /// rather than zeroing the field, so a partial config file is valid.
    public static LayoutSpec FromConfig(ConfigSource config, LayoutSpec defaults) => new()
    {
        SpawnArea = config.GetAabb(Section, "spawn_area", defaults.SpawnArea),
        GoalArea = config.GetAabb(Section, "goal_area", defaults.GoalArea),
        TrapArea = config.GetAabb(Section, "trap_area", defaults.TrapArea),
        MinSpawnGoalDistance =
            config.GetFloat(Section, "min_spawn_goal_distance", defaults.MinSpawnGoalDistance),
        TrapHalfExtent = config.GetFloat(Section, "trap_half_extent", defaults.TrapHalfExtent),
        TrapOnPathProbability =
            config.GetFloat(Section, "trap_on_path_probability", defaults.TrapOnPathProbability),
        RandomizeSpawnPosition =
            config.GetBool(Section, "randomize_spawn_position", defaults.RandomizeSpawnPosition),
        RandomizeSpawnFacing =
            config.GetBool(Section, "randomize_spawn_facing", defaults.RandomizeSpawnFacing),
        RandomizeGoal = config.GetBool(Section, "randomize_goal", defaults.RandomizeGoal),
        RandomizeTrap = config.GetBool(Section, "randomize_trap", defaults.RandomizeTrap),
        MaxSampleAttempts =
            config.GetInt(Section, "max_sample_attempts", defaults.MaxSampleAttempts),
        Obstacles = defaults.Obstacles,
        SpawnClearance = config.GetFloat(Section, "spawn_clearance", defaults.SpawnClearance),
        GoalClearance = config.GetFloat(Section, "goal_clearance", defaults.GoalClearance),
        RandomizeDefender =
            config.GetBool(Section, "randomize_defender", defaults.RandomizeDefender),
        DefenderArea = config.GetAabb(Section, "defender_area", defaults.DefenderArea),
        MinDefenderRunnerDistance = config.GetFloat(
            Section, "min_defender_runner_distance", defaults.MinDefenderRunnerDistance),
        MinDefenderGoalDistance = config.GetFloat(
            Section, "min_defender_goal_distance", defaults.MinDefenderGoalDistance),
    };
}
