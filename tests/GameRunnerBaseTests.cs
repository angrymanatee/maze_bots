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

    // GoStraight spawns an RLController, so this is the case the old EnableRlSync flag got
    // wrong: the scene wants RL, but no Python client is driving this process, and creating
    // Sync anyway pauses the tree and blocks on a handshake that will never arrive. The
    // matching positive case can only be proven end-to-end against a real client
    // (rl_godot.constant_action_check), not from here.
    //
    // This also fails loudly if the gdUnit4 runner ever starts passing --port= itself, which
    // would silently invalidate the signal RlSyncLaunch reads.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_OnAnRlMapWithNoPythonClient_HasNoSyncChild()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var map = (Node3D)runner.Scene();
        var game = map.GetChildren().OfType<GameRunnerBase>().First();

        AssertThat(game.GetNodeOrNull("Sync")).IsNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Reset_SpawnedPlayerNeverTouchesTheWorldOrigin()
    {
        // GoStraightTrap's SpikeTrap sits at the origin. A player added to the tree before
        // being positioned registers with the physics server there, so the first physics
        // flush sees it overlapping the trap and charges a damage tick from a place the
        // player is never actually at. Needs real frames: the overlap is resolved by the
        // physics server, not synchronously by AddChild.
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var map = (Node3D)runner.Scene();
        var game = map.GetChildren().OfType<GameRunnerBase>().First();

        await runner.SimulateFrames(5, 20);

        var player = game.GetChildren().OfType<Player>().Last();

        AssertThat(player.Health.CurrentHealth).IsEqualApprox(player.Health.MaxHealth, 1e-4f);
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

    // Idle-callback timers fire at most once per rendered frame, so they run slow whenever
    // training packs several physics ticks into one frame.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void CountdownTimer_UsesPhysicsCallback()
    {
        foreach (string scene in new[] { "res://game/GameRunnerBase.tscn", "res://game/GoalReachGame.tscn" })
        {
            using var runner = ISceneRunner.Load(scene, true, false);
            var timer = runner.Scene().GetNode<Timer>("CountdownTimer");
            AssertThat(timer.ProcessCallback == Timer.TimerProcessCallback.Physics).IsTrue();
        }
    }

    // The outgoing player's body stays in the physics world until the end of the frame.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Reset_NewPlayerIsNotPushedByTheOutgoingOne()
    {
        using var world = new TestWorld("res://maps/GoStraight.tscn");
        var game = world.Root.GetChildren().OfType<GameRunnerBase>().First();
        await world.Ticks(5);
        var outgoing = game.GetChildren().OfType<Player>().Last();
        var spawn = game.GetChildren().OfType<SpawnMarker>().First();
        outgoing.GlobalPosition = spawn.GlobalPosition + new Vector3(0.2f, 0, 0);

        game.Reset();
        var incoming = game.GetChildren().OfType<Player>().Last();
        AssertThat(incoming.GetInstanceId()).IsNotEqual(outgoing.GetInstanceId());
        await world.Ticks(3);

        AssertThat(incoming.GlobalPosition.X).IsEqualApprox(spawn.GlobalPosition.X, 1e-6f);
        AssertThat(incoming.GlobalPosition.Z).IsEqualApprox(spawn.GlobalPosition.Z, 1e-6f);
    }
}
