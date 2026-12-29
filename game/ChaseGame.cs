using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

/// Runner (Team.A) against defender (Team.B). The runner wins by reaching the goal. The
/// defender wins if the runner dies or time runs out, and comes back a few seconds after
/// being killed.
public partial class ChaseGame : GameRunnerBase
{
    // Test-only seam, like MapBase.LayoutConfigSourceOverride: the process's real arguments
    // can't be changed while it runs.
    internal static string[] UserArgsOverride;

    private static readonly StandardMaterial3D DefenderMaterial = new() { AlbedoColor = Colors.Crimson };

    private Timer respawnTimer;
    private Goal goal;
    private int respawnCount;

    /// Null only while the game is quitting because its settings were invalid.
    public ChaseConfig Config { get; internal set; }

    public Player Runner { get; private set; }
    public Player Defender { get; private set; }

    /// Share of the round still to play.
    public float TimeFraction => Mathf.Clamp(TimeRemaining / TimeLimitSeconds, 0.0f, 1.0f);

    /// 1 when the defender has just died, falling to 0 as it returns; 0 while it is alive.
    public float RespawnFraction =>
        respawnTimer.IsStopped() ? 0.0f : (float)(respawnTimer.TimeLeft / respawnTimer.WaitTime);

    /// RespawnFraction for the defender; always 0 for the runner, which never respawns.
    public float RespawnFractionOf(Player player) => player == Defender ? RespawnFraction : 0.0f;

    // Before the spawn markers are ready, since that is when they create their controllers.
    public override void _EnterTree()
    {
        base._EnterTree();
        List<SpawnMarker> spawns = GetChildren().OfType<SpawnMarker>().ToList();
        try
        {
            string[] args = UserArgsOverride ?? OS.GetCmdlineUserArgs();
            ControllerSelection.RequireValues(args);
            bool clientAttached = RlSyncLaunch.PythonClientAttached(OS.GetCmdlineArgs());
            foreach (SpawnMarker spawn in spawns)
            {
                string role = spawn.Team == Team.A
                    ? ControllerSelection.Runner
                    : ControllerSelection.Defender;
                spawn.ControllerScene =
                    GD.Load<PackedScene>(ControllerSelection.Resolve(args, role, clientAttached));
            }
            Config = ChaseConfig.Load(new ConfigSource("res://configs/chase.cfg", "--chase-config="));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            GD.PrintErr($"Chase: {error.Message}");
            foreach (SpawnMarker spawn in spawns)
            {
                spawn.ControllerScene = GD.Load<PackedScene>(ControllerSelection.IdleScene);
            }
            GetTree().Quit(1);
        }
    }

    public override void _Ready()
    {
        if (Config is null)
        {
            return;
        }
        respawnTimer = GetNode<Timer>("RespawnTimer");
        respawnTimer.Timeout += OnRespawnTimeout;
        goal = GetChildren().OfType<Goal>().First();
        goal.Winner += OnGoalEntered;
        base._Ready();
    }

    public override void Reset()
    {
        if (Config is null)
        {
            return;
        }
        respawnTimer.Stop();
        respawnCount = 0;
        foreach (Projectile projectile in GetTree().GetNodesInGroup(Projectile.Group).OfType<Projectile>())
        {
            projectile.Cancel();
        }
        TimeLimitSeconds = Config.RoundSeconds;
        base.Reset();
        Runner.Died += OnRunnerDied;
        Defender.Died += OnDefenderDied;
        foreach (SpawnMarker spawn in GetChildren().OfType<SpawnMarker>())
        {
            bool isRunner = spawn.Team == Team.A;
            foreach (IRoundBound part in spawn.Controller.GetChildren()
                .Prepend(spawn.Controller).OfType<IRoundBound>())
            {
                part.BindRound(this, isRunner ? Runner : Defender, isRunner ? Defender : Runner);
            }
        }
    }

    protected override void ConfigurePlayer(SpawnMarker spawn, Player player)
    {
        // Rewards come only from winning, so nobody learns to hunt instead of playing the goal.
        player.MeleeAttack.ActionReward = 0.0f;
        player.RangedAttack.ActionReward = 0.0f;
        if (spawn.Team == Team.A)
        {
            Runner = player;
            player.Configure(Config.Runner);
        }
        else
        {
            Defender = player;
            player.Configure(Config.Defender);
            player.GetNode<MeshInstance3D>("Body").MaterialOverride = DefenderMaterial;
        }
    }

    protected override void OnCountdownTimeout() => FinishRound(GameResult.Defended, Defender);

    private void OnGoalEntered(Player player)
    {
        if (player == Runner)
        {
            FinishRound(GameResult.Won, Runner);
        }
    }

    // Each death handler ignores players from an earlier round: when both die together, the
    // runner's death has already started the next round before the defender's arrives.
    private void OnRunnerDied(Player player)
    {
        if (player == Runner)
        {
            FinishRound(GameResult.Died, Defender);
        }
    }

    private void OnDefenderDied(Player player)
    {
        if (player == Defender && Result == GameResult.InProgress)
        {
            respawnTimer.Start(Config.RespawnSeconds);
        }
    }

    private void OnRespawnTimeout()
    {
        respawnCount++;
        var rng = new Random(LayoutSampler.DeriveSeed(EpisodeSeed, respawnCount));
        Vector3 position = LayoutSampler.SampleRespawn(
            rng, Layout, goal.GlobalPosition, Runner.GlobalPosition,
            Config.RespawnMinGoalDistance, Config.RespawnMinRunnerDistance);
        Defender.Revive(position, (float)(rng.NextDouble() * Mathf.Tau));
    }

    private void FinishRound(GameResult result, Player winner)
    {
        if (Result != GameResult.InProgress)
        {
            return;
        }
        foreach (Player player in Players)
        {
            player.AccumulateReward(player == winner ? Config.WinReward : -Config.WinReward);
        }
        EndRound(result, winner);
    }
}
