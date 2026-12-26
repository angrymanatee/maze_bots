using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalReachGameTests
{
    // game/GoalReachGame.tscn is now a bare, reusable mode template (CountdownTimer + HUD only) --
    // Goal/SpawnMarker are added to it by a level composition instead of being baked in, so a fully
    // wired instance only exists inside a real level scene. maps/GoStraight.tscn is that scene.
    private static GoalReachGame LoadGoStraight(ISceneRunner runner)
    {
        var goStraight = (Node3D)runner.Scene();
        return goStraight.GetNode<GoalReachGame>("GoalReachGame");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_SpawnsOnePlayerAtSpawnMarkerPosition()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);

        var spawnMarker = game.GetNode<SpawnMarker>("SpawnMarker");
        var player = game.GetNode<Player>("Player");

        AssertThat(player).IsNotNull();
        AssertThat(player.GlobalPosition).IsEqual(spawnMarker.GlobalPosition);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GoalReached_TransitionsResultToWon_AndGrantsReward()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);
        var goal = game.GetNode<Goal>("Goal");
        var player = game.GetNode<Player>("Player");
        var controller = player.GetChildren().OfType<ControllerBase>().First();

        float rewardBefore = controller.reward;
        GameResult capturedResult = GameResult.InProgress;
        game.GameEnded += (result, winner) => capturedResult = result;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        // MapBase resets the game back to InProgress synchronously as soon as GameEnded
        // fires (see GoalReached_AutomaticallyResetsForNextRound below), so the Won
        // result is only observable via the signal, not by reading game.Result after.
        AssertThat(capturedResult).IsEqual(GameResult.Won);
        AssertThat(controller.reward).IsEqual(rewardBefore + goal.RewardValue);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AllPlayersDead_TransitionsResultToDied()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);
        var player = game.GetNode<Player>("Player");

        GameResult capturedResult = GameResult.InProgress;
        game.GameEnded += (result, winner) => capturedResult = result;

        player.Health.CurrentHealth = 0f;

        AssertThat(capturedResult).IsEqual(GameResult.Died);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GoalReached_AutomaticallyResetsForNextRound()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);
        var goal = game.GetNode<Goal>("Goal");
        var player = game.GetNode<Player>("Player");

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        AssertThat(game.Result).IsEqual(GameResult.InProgress);
        AssertThat(player.IsQueuedForDeletion()).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PlayerDeath_InTheRoundAfterAnAutomaticReset_StillEndsTheRound()
    {
        // Regression test: GameRunnerBase.Reset() used to leave stale Player references in
        // Players across resets, so aliveCount (computed from Players.Count) accumulated
        // across rounds and a second round's death no longer brought it to zero -- the
        // round would silently never end. See GameRunnerBase.Reset()'s Players.Clear().
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);
        var goal = game.GetNode<Goal>("Goal");
        var round1Player = game.GetNode<Player>("Player");

        goal.EmitSignal(Area3D.SignalName.BodyEntered, round1Player);
        var round2Player = game.GetChildren().OfType<Player>().First(p => !p.IsQueuedForDeletion());

        GameResult capturedResult = GameResult.InProgress;
        game.GameEnded += (result, winner) => capturedResult = result;

        round2Player.Health.CurrentHealth = 0f;

        AssertThat(capturedResult).IsEqual(GameResult.Died);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Death_StillReportsDiedToTheController()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = ((Node3D)runner.Scene()).GetNode<GoalReachGame>("GoalReachGame");
        var controller = (RLController)game.GetChildren().OfType<SpawnMarker>().First().Controller;

        controller.GetParent<Player>().Hit(100.0f);

        AssertThat((string)controller.GetInfo()["outcome"]).IsEqual("Died");
        AssertThat(controller.PopDone()).IsTrue();
    }
}
