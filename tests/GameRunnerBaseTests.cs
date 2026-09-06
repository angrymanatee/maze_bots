using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GameRunnerBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Result_InitialState_IsInProgress()
    {
        using var runner = ISceneRunner.Load("res://game/GameRunnerBase.tscn", true, false);
        var gameRunner = (GameRunnerBase)runner.Scene();

        AssertThat(gameRunner.Result).IsEqual(GameResult.InProgress);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task CountdownTimerFiring_TransitionsResultToTimedOut()
    {
        using var runner = ISceneRunner.Load("res://game/GameRunnerBase.tscn", true, false);
        var gameRunner = (GameRunnerBase)runner.Scene();

        var countdownTimer = gameRunner.GetNode<Timer>("CountdownTimer");
        countdownTimer.Stop();
        countdownTimer.WaitTime = 0.05;
        countdownTimer.Start();

        GameResult capturedResult = GameResult.InProgress;
        gameRunner.GameEnded += (result, winner) => capturedResult = result;

        await runner.SimulateFrames(10, 20);

        AssertThat(gameRunner.Result).IsEqual(GameResult.TimedOut);
        AssertThat(capturedResult).IsEqual(GameResult.TimedOut);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task CountdownTimerFiringTwice_OnlyEndsRoundOnce()
    {
        using var runner = ISceneRunner.Load("res://game/GameRunnerBase.tscn", true, false);
        var gameRunner = (GameRunnerBase)runner.Scene();

        var countdownTimer = gameRunner.GetNode<Timer>("CountdownTimer");
        countdownTimer.Stop();
        countdownTimer.WaitTime = 0.05;
        countdownTimer.OneShot = false;
        countdownTimer.Start();

        int emitCount = 0;
        gameRunner.GameEnded += (result, winner) => emitCount++;

        await runner.SimulateFrames(20, 20);

        AssertThat(emitCount).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_WithRlSyncDisabled_HasNoSyncChild()
    {
        var gameRunner = GD.Load<PackedScene>("res://game/GameRunnerBase.tscn").Instantiate<GameRunnerBase>();

        // EnableRlSync defaults false; ISceneRunner.Load adds the node to the tree, triggering _Ready().
        using var runner = ISceneRunner.Load(gameRunner, true, false);

        AssertThat(gameRunner.GetNodeOrNull("Sync")).IsNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_WithRlSyncEnabled_AddsSyncChild()
    {
        var gameRunner = GD.Load<PackedScene>("res://game/GameRunnerBase.tscn").Instantiate<GameRunnerBase>();
        gameRunner.EnableRlSync = true;

        using var runner = ISceneRunner.Load(gameRunner, true, false);

        AssertThat(gameRunner.GetNodeOrNull("Sync")).IsNotNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Reset_PlacesPlayerBeforeAttachingController()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var map = (Node3D)runner.Scene();
        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        var spawn = game.GetChildren().OfType<SpawnMarker>().First();

        spawn.GlobalPosition = new Vector3(2.0f, 0.0f, -3.0f);
        game.Reset();

        // Last(), not First(): the outgoing player from the implicit _Ready() reset is
        // QueueFree()'d, which defers removal to end-of-frame, so it is still among
        // GetChildren() here. The freshly spawned player is appended after it.
        var player = game.GetChildren().OfType<Player>().Last();
        var shaping = player.GetNode<Node3D>("RLController/DistanceShaping");

        AssertThat(player.GlobalPosition.X).IsEqualApprox(2.0f, 1e-4f);
        AssertThat(player.GlobalPosition.Z).IsEqualApprox(-3.0f, 1e-4f);
        AssertThat(shaping).IsNotNull();
    }
}
