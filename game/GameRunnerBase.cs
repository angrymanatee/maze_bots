using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class GameRunnerBase : Node3D, IResettable
{
    [Export] public float TimeLimitSeconds = 60.0f;

    [Signal] public delegate void GameEndedEventHandler(GameResult result, Player winner);

    public GameResult Result { get; private set; } = GameResult.InProgress;

    public float TimeRemaining => (float)countdownTimer.TimeLeft;

    /// Set by the map before every Reset(). Anything random during a round must derive from it.
    public int EpisodeSeed { get; set; }

    /// The map's areas and cover. Null until the map is ready.
    public LayoutSpec Layout { get; set; }

    protected List<Player> Players { get; } = new();

    private Timer countdownTimer;

    public override void _Ready()
    {
        base._Ready();

        countdownTimer = GetNode<Timer>("CountdownTimer");
        countdownTimer.Timeout += OnCountdownTimeout;

        Reset();

        // Whether Sync belongs in the tree is a property of how the process was launched,
        // not of the scene: it pauses the tree and then blocks on a handshake with no
        // timeout, so creating it without a client hangs anything that merely loads an RL
        // map — a test, an editor run, a tool.
        bool clientAttached = RlSyncLaunch.PythonClientAttached(OS.GetCmdlineArgs());
        string mismatch = RlSyncLaunch.DescribeMismatch(
            clientAttached,
            GetChildren().OfType<SpawnMarker>().Any(spawn => spawn.Controller is RLController));
        if (mismatch is not null)
        {
            GD.PushWarning($"GameRunnerBase: {mismatch}");
        }

        if (clientAttached)
        {
            var sync = GD.Load<PackedScene>("res://game/Sync.tscn").Instantiate();
            sync.Name = "Sync";
            AddChild(sync);
            // Sync samples observations and pops rewards from its own _PhysicsProcess, so tree
            // order decides whether that happens before or after the player integrates the
            // frame's motion. Order is not stable: Reset() re-appends the player *after* this
            // node, so the relative order flips after episode 1 and every later episode sees a
            // one-frame-older observation than episode 1 did. Priority sorts the physics
            // callbacks globally (higher runs later), pinning Sync last whatever the tree does.
            sync.ProcessPhysicsPriority = 100;
        }
    }

    public virtual void Reset()
    {
        Result = GameResult.InProgress;
        Players.Clear();
        foreach (SpawnMarker spawn in GetChildren().OfType<SpawnMarker>())
        {
            spawn.ClearPlayer();
            Player player = spawn.Spawn();
            // Position BEFORE AddChild. A node enters the tree at its current transform and
            // the physics server resolves its first overlap flush there, so a player added
            // at identity briefly occupies the world origin -- exactly where
            // GoStraightTrap's SpikeTrap sits -- and is charged a damage tick from a place
            // it is never actually at. Local transform rather than GlobalTransform because
            // the node has no parent yet. This also keeps the player positioned before
            // AttachController, which resets every RewardBase term: DistanceShaping's
            // potential baseline is only meaningful once the player stands at the spawn.
            player.Transform = GlobalTransform.AffineInverse() * spawn.GlobalTransform;
            AddChild(player);
            ConfigurePlayer(spawn, player);
            spawn.AttachController();
            Players.Add(player);
        }

        if (Players.Count == 0)
        {
            GD.PushError("GameRunnerBase found no SpawnMarker children; no Player was spawned.");
        }

        GetNode<HUD>("HUD").Bind(this, Players.Count > 0 ? Players[0] : null);
        countdownTimer.WaitTime = TimeLimitSeconds;
        countdownTimer.Start();
    }

    /// Called for each new player once it is in the tree and before it has a controller.
    protected virtual void ConfigurePlayer(SpawnMarker spawn, Player player) { }

    protected void EndRound(GameResult result, Player winner)
    {
        if (Result != GameResult.InProgress) return;
        Result = result;
        foreach (Player player in Players)
        {
            player.OnGameEnded(result, winner);
        }
        // After the players, whose final observation may include the time left, and before
        // the signal, whose handler starts the next round.
        countdownTimer.Stop();
        EmitSignal(SignalName.GameEnded, Variant.From(result), winner);
    }

    protected virtual void OnCountdownTimeout()
    {
        EndRound(GameResult.TimedOut, null);
    }

}

public enum GameResult
{
    InProgress,
    Won,
    TimedOut,
    Died,

    /// The chase ran out of time. Unlike TimedOut this is a real ending: the defender wins,
    /// and both sides can see the clock.
    Defended,
}
