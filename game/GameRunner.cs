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
        Goal goal = GetTree().GetFirstNodeInGroup("Goal") as Goal;
        Initialize(timer, goal);
        GetNode<HUD>("HUD").Bind(this);
    }

    // Split out of _Ready so tests can wire a GameRunner to a directly-constructed
    // Timer/Goal without needing a live SceneTree for GetNode/GetFirstNodeInGroup.
    // goal may be null (e.g. a map authored without one) -- the countdown still runs
    // so the game can time out, it just can never be won.
    internal void Initialize(Timer timer, Goal goal)
    {
        countdownTimer = timer;
        countdownTimer.WaitTime = TimeLimitSeconds;
        countdownTimer.Timeout += OnCountdownTimeout;
        countdownTimer.Start();

        if (goal == null)
        {
            GD.PushError("GameRunner found no node in the \"Goal\" group; the game can only end via timeout.");
            return;
        }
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
