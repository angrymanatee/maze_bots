using Godot;

namespace MazeBots;

public partial class GameRunner : Node3D
{
    [Export] public float TimeLimitSeconds = 60.0f;

    [Signal] public delegate void GameEndedEventHandler(GameResult result, Team winningTeam);

    public GameResult Result { get; private set; } = GameResult.InProgress;

    public float TimeRemaining => (float)countdownTimer.TimeLeft;

    private Timer countdownTimer;

    public override void _Ready()
    {
        base._Ready();
        Timer timer = GetNode<Timer>("CountdownTimer");
        Goal goal = (Goal)GetTree().GetFirstNodeInGroup("Goal");
        Initialize(timer, goal);
    }

    // Split out of _Ready so tests can wire a GameRunner to a directly-constructed
    // Timer/Goal without needing a live SceneTree for GetNode/GetFirstNodeInGroup.
    internal void Initialize(Timer timer, Goal goal)
    {
        countdownTimer = timer;
        countdownTimer.WaitTime = TimeLimitSeconds;
        countdownTimer.Timeout += OnCountdownTimeout;
        countdownTimer.Start();
        goal.Winner += OnWinner;
    }

    internal void OnWinner(Team team)
    {
        if (Result != GameResult.InProgress) return;
        Result = GameResult.Won;
        countdownTimer.Stop();
        EmitSignal(SignalName.GameEnded, Variant.From(Result), Variant.From(team));
    }

    internal void OnCountdownTimeout()
    {
        if (Result != GameResult.InProgress) return;
        Result = GameResult.TimedOut;
        EmitSignal(SignalName.GameEnded, Variant.From(Result), Variant.From(Team.NEUTRAL));
    }
}

public enum GameResult
{
    InProgress,
    Won,
    TimedOut,
}
