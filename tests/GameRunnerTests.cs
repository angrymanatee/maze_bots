using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GameRunnerTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task RealSceneWiring_CountdownTimerFiring_TransitionsResultToTimedOut()
    {
        // CreateInitializedRunner()-based tests below exercise the handler logic
        // directly; they never touch GameRunner.tscn's actual CountdownTimer node or
        // _Ready()'s wiring of it. Loading the real scene and letting its real Timer
        // fire is what catches a wiring mistake there -- the same class of bug
        // GoalTests.cs was written to catch for Goal.tscn's body_entered connection.
        using var runner = ISceneRunner.Load("res://game/GameRunner.tscn", true, false);
        var gameRunner = (GameRunner)runner.Scene();

        var countdownTimer = gameRunner.GetNode<Timer>("CountdownTimer");
        countdownTimer.Stop();
        countdownTimer.WaitTime = 0.05;
        countdownTimer.Start();

        GameResult capturedResult = GameResult.InProgress;
        gameRunner.GameEnded += (result, team) => capturedResult = result;

        await runner.SimulateFrames(10, 20);

        AssertThat(gameRunner.Result).IsEqual(GameResult.TimedOut);
        AssertThat(capturedResult).IsEqual(GameResult.TimedOut);
    }

    private static GameRunner CreateInitializedRunner(out Goal goal)
    {
        var runner = AutoFree(new GameRunner());
        var timer = AutoFree(new Timer());
        goal = AutoFree(new Goal());
        runner.Initialize(timer, goal);
        return runner;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Result_InitialState_IsInProgress()
    {
        var runner = AutoFree(new GameRunner());
        AssertThat(runner.Result).IsEqual(GameResult.InProgress);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Winner_TransitionsResultToWon_AndEmitsGameEnded()
    {
        var runner = CreateInitializedRunner(out Goal goal);

        GameResult capturedResult = GameResult.InProgress;
        Team capturedTeam = Team.NEUTRAL;
        int emitCount = 0;
        runner.GameEnded += (result, team) =>
        {
            capturedResult = result;
            capturedTeam = team;
            emitCount++;
        };

        goal.EmitSignal(Goal.SignalName.Winner, Variant.From(Team.B));

        AssertThat(runner.Result).IsEqual(GameResult.Won);
        AssertThat(capturedResult).IsEqual(GameResult.Won);
        AssertThat(capturedTeam).IsEqual(Team.B);
        AssertThat(emitCount).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CountdownTimeout_TransitionsResultToTimedOut_AndEmitsGameEnded()
    {
        var runner = CreateInitializedRunner(out _);

        GameResult capturedResult = GameResult.InProgress;
        Team capturedTeam = Team.A;
        runner.GameEnded += (result, team) =>
        {
            capturedResult = result;
            capturedTeam = team;
        };

        runner.OnCountdownTimeout();

        AssertThat(runner.Result).IsEqual(GameResult.TimedOut);
        AssertThat(capturedResult).IsEqual(GameResult.TimedOut);
        AssertThat(capturedTeam).IsEqual(Team.NEUTRAL);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Winner_AfterResultAlreadyDecided_DoesNotChangeResultOrRefire()
    {
        var runner = CreateInitializedRunner(out Goal goal);

        int emitCount = 0;
        runner.GameEnded += (result, team) => emitCount++;

        goal.EmitSignal(Goal.SignalName.Winner, Variant.From(Team.A));
        goal.EmitSignal(Goal.SignalName.Winner, Variant.From(Team.B));

        AssertThat(runner.Result).IsEqual(GameResult.Won);
        AssertThat(emitCount).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CountdownTimeout_AfterWinner_DoesNotChangeResultOrRefire()
    {
        var runner = CreateInitializedRunner(out Goal goal);

        int emitCount = 0;
        runner.GameEnded += (result, team) => emitCount++;

        goal.EmitSignal(Goal.SignalName.Winner, Variant.From(Team.A));
        runner.OnCountdownTimeout();

        AssertThat(runner.Result).IsEqual(GameResult.Won);
        AssertThat(emitCount).IsEqual(1);
    }
}
