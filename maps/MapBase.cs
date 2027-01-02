using Godot;
using System;
using System.Linq;

namespace MazeBots;

public partial class MapBase : Node3D, IResettable
{
    [Export] public bool RandomizeLayout = false;

    [Export] public Aabb SpawnArea = new(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f));
    [Export] public Aabb GoalArea = new(new Vector3(-4.25f, 0, -9.25f), new Vector3(8.5f, 0, 18.5f));
    [Export] public Aabb TrapArea = new(new Vector3(-3.75f, 0, -8.75f), new Vector3(7.5f, 0, 17.5f));
    [Export] public float MinSpawnGoalDistance = 6.0f;
    [Export] public float TrapHalfExtent = 1.0f;
    [Export] public float TrapOnPathProbability = 0.5f;

    [Export] public Aabb DefenderArea = new(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f));
    [Export] public float SpawnClearance = 0.5f;
    [Export] public float GoalClearance = 0.75f;
    [Export] public float MinDefenderRunnerDistance = 5.0f;
    [Export] public float MinDefenderGoalDistance = 3.0f;

    private static readonly ConfigSource DefaultLayoutConfigSource =
        new("res://configs/layout_default.cfg", "--layout-config=");

    // Test-only seam: MapBaseTests sets this to point layout resolution at a specific config
    // file. Needed because the real path comes from OS.GetCmdlineUserArgs(), which reflects
    // the actual process argv and can't be faked mid-run to exercise the mismatch guard.
    internal static ConfigSource LayoutConfigSourceOverride;

    private static ConfigSource LayoutConfigSource => LayoutConfigSourceOverride ?? DefaultLayoutConfigSource;

    private LayoutSpec spec;
    private LayoutSample sceneDefaults;
    private SpawnMarker spawnMarker;
    private SpawnMarker defenderMarker;
    private Goal goal;
    private SpikeTrap trap;
    private int envSeed;
    private int episodeIndex;

    private GameRunnerBase Game;
    private TerrainBase Terrain;

    public override void _Ready()
    {
        base._Ready();
        foreach (var game in GetChildren().OfType<GameRunnerBase>())
        {
            Game = game;
        }
        if (Game == null)
        {
            GD.PushError("No Game gound in tree");
        }

        foreach (var terrain in GetChildren().OfType<TerrainBase>())
        {
            Terrain = terrain;
        }
        if (Terrain == null)
        {
            GD.PushError("No Game gound in tree");
        }

        Game.GameEnded += GameEndedCallback;

        spawnMarker = FindSpawn(Team.A);
        defenderMarker = FindSpawn(Team.B);
        goal = Game.GetChildren().OfType<Goal>().FirstOrDefault();
        trap = FindChildren("*", nameof(SpikeTrap), true, false).OfType<SpikeTrap>().FirstOrDefault();

        sceneDefaults = new LayoutSample
        {
            SpawnPosition = spawnMarker?.GlobalPosition ?? Vector3.Zero,
            SpawnYaw = spawnMarker?.GlobalRotation.Y ?? 0.0f,
            GoalPosition = goal?.GlobalPosition ?? Vector3.Zero,
            TrapPosition = trap?.GlobalPosition,
            DefenderPosition = defenderMarker?.GlobalPosition,
            DefenderYaw = defenderMarker?.GlobalRotation.Y ?? 0.0f,
        };

        RandomizeLayout = LayoutConfigSource.GetBool(LayoutSpec.Section, "enabled", RandomizeLayout);
        spec = LayoutSpec.FromConfig(LayoutConfigSource, new LayoutSpec
        {
            SpawnArea = SpawnArea,
            GoalArea = GoalArea,
            TrapArea = TrapArea,
            MinSpawnGoalDistance = MinSpawnGoalDistance,
            TrapHalfExtent = TrapHalfExtent,
            TrapOnPathProbability = TrapOnPathProbability,
            RandomizeSpawnPosition = true,
            RandomizeSpawnFacing = true,
            RandomizeGoal = true,
            RandomizeTrap = true,
            MaxSampleAttempts = 100,
            Obstacles = FindCover(),
            SpawnClearance = SpawnClearance,
            GoalClearance = GoalClearance,
            RandomizeDefender = true,
            DefenderArea = DefenderArea,
            MinDefenderRunnerDistance = MinDefenderRunnerDistance,
            MinDefenderGoalDistance = MinDefenderGoalDistance,
        });
        Game.Layout = spec;

        ValidateLayoutConfigMatchesMap();
        envSeed = ReadEnvSeed();

        // Children are ready before parents, so GameRunnerBase._Ready() has already spawned a
        // player at the scene-authored position. Reset once here or episode 0 would be the only
        // un-randomised episode -- exactly the off-by-one that hides for weeks.
        if (RandomizeLayout)
        {
            Reset();
        }
        else
        {
            Game.EpisodeSeed = NextEpisodeSeed();
        }
    }

    private SpawnMarker FindSpawn(Team team) =>
        Game.GetChildren().OfType<SpawnMarker>().FirstOrDefault(spawn => spawn.Team == team);

    /// Walls under the terrain's `Cover` node. They must be axis-aligned.
    private Rect2[] FindCover()
    {
        Node cover = Terrain.GetNodeOrNull("Cover");
        return cover is null
            ? Array.Empty<Rect2>()
            : cover.GetChildren().OfType<Wall>().Select(wall => new Rect2(
                wall.GlobalPosition.X - wall.Size.X / 2.0f,
                wall.GlobalPosition.Z - wall.Size.Z / 2.0f,
                wall.Size.X,
                wall.Size.Z)).ToArray();
    }

    private int NextEpisodeSeed() =>
        ReadLayoutSeed() ?? LayoutSampler.DeriveSeed(envSeed, episodeIndex++);

    /// A layout config names the map it was authored against. Loading one map's ranges
    /// against another's geometry would sample spawns inside walls, so this fails loudly at
    /// startup rather than producing subtly broken episodes.
    private void ValidateLayoutConfigMatchesMap()
    {
        string declared = LayoutConfigSource.GetString(LayoutSpec.Section, "map", "");
        if (!string.IsNullOrEmpty(declared) && declared != Name)
        {
            GD.PushError(
                $"Layout config '{LayoutConfigSource.ResolvedPath}' declares map '{declared}' "
                + $"but was loaded on '{Name}'.");
            RandomizeLayout = false;
        }
    }

    private const string EnvSeedPrefix = "--env_seed=";
    private const string LayoutSeedPrefix = "--layout-seed=";

    /// --layout-seed pins every episode to one layout, for debugging and deterministic
    /// playback; otherwise the per-episode seed is derived from --env_seed.
    internal static int ReadEnvSeed()
    {
        string value = OS.GetCmdlineArgs()
            .FirstOrDefault(arg => arg.StartsWith(EnvSeedPrefix))
            ?.Substring(EnvSeedPrefix.Length);
        return int.TryParse(value, out int parsed) ? parsed : 0;
    }

    internal static int? ReadLayoutSeed()
    {
        string value = OS.GetCmdlineUserArgs()
            .FirstOrDefault(arg => arg.StartsWith(LayoutSeedPrefix))
            ?.Substring(LayoutSeedPrefix.Length);
        return int.TryParse(value, out int parsed) ? parsed : null;
    }

    public void Reset()
    {
        int seed = NextEpisodeSeed();
        if (RandomizeLayout)
        {
            ApplyLayout(seed);
        }
        Game.EpisodeSeed = seed;
        // Before Game.Reset(), which frees the old player: QueueFree() does not fire
        // BodyExited, so the trap would keep a disposed occupant.
        trap?.Reset();
        Game.Reset();
        Terrain.Reset();
    }

    private void ApplyLayout(int seed)
    {
        LayoutSample sample = LayoutSampler.Sample(new Random(seed), spec, sceneDefaults);

        if (spawnMarker is not null)
        {
            spawnMarker.GlobalPosition = sample.SpawnPosition;
            spawnMarker.GlobalRotation = new Vector3(0.0f, sample.SpawnYaw, 0.0f);
        }
        if (goal is not null)
        {
            goal.GlobalPosition = sample.GoalPosition;
        }
        if (defenderMarker is not null && sample.DefenderPosition.HasValue)
        {
            defenderMarker.GlobalPosition = sample.DefenderPosition.Value;
            defenderMarker.GlobalRotation = new Vector3(0.0f, sample.DefenderYaw, 0.0f);
        }
        if (trap is not null && sample.TrapPosition.HasValue)
        {
            trap.GlobalPosition = sample.TrapPosition.Value;
        }
    }

    public void GameEndedCallback(GameResult _result, Player _winner)
    {
        Reset();
    }
}
