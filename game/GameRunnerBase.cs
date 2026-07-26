using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class GameRunnerBase : Node3D
{
    [Export] public float TimeLimitSeconds = 60.0f;
    [Export] public PackedScene PlayerScene;
    [Export] public PackedScene ControllerScene;

    [Signal] public delegate void GameEndedEventHandler(GameResult result, Player winner);

    public GameResult Result { get; private set; } = GameResult.InProgress;

    public float TimeRemaining => (float)countdownTimer.TimeLeft;

    protected List<Player> Players { get; } = new();
    protected ControllerBase controller;

    private Timer countdownTimer;

    public override void _Ready()
    {
        base._Ready();

        countdownTimer = GetNode<Timer>("CountdownTimer");
        countdownTimer.WaitTime = TimeLimitSeconds;
        countdownTimer.Timeout += OnCountdownTimeout;
        countdownTimer.Start();

        controller = ControllerScene.Instantiate<ControllerBase>();

        foreach (SpawnMarker spawn in GetChildren().OfType<SpawnMarker>())
        {
            if (PlayerScene == null)
            {
                GD.PushError("GameRunnerBase has SpawnMarker children but no PlayerScene assigned.");
                break;
            }
            if (ControllerScene == null)
            {
                GD.PushError("GameRunnerBase has SpawnMarker children but no ControllerScene assigned.");
                break;
            }
            Player player = PlayerScene.Instantiate<Player>();
            AddChild(player);
            player.SetController(controller);
            player.GlobalTransform = spawn.GlobalTransform;
            Players.Add(player);
        }

        if (Players.Count == 0)
        {
            GD.PushError("GameRunnerBase found no SpawnMarker children; no Player was spawned.");
        }

        GetNode<HUD>("HUD").Bind(this, Players.Count > 0 ? Players[0] : null);
    }

    protected void EndRound(GameResult result, Player winner)
    {
        if (Result != GameResult.InProgress) return;
        Result = result;
        countdownTimer.Stop();
        foreach (Player player in Players)
        {
            player.OnGameEnded(result, winner);
        }
        EmitSignal(SignalName.GameEnded, Variant.From(result), winner);
    }

    private void OnCountdownTimeout()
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
}
