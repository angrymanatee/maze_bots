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
    public void GoalReached_TransitionsResultToWon_AndGrantsReward()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);
        var goal = game.GetNode<Goal>("Goal");
        var player = game.GetNode<Player>("Player");
        var controller = player.GetNode<ControllerBase>("Controller");

        float rewardBefore = controller.reward;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        AssertThat(game.Result).IsEqual(GameResult.Won);
        AssertThat(controller.reward).IsEqual(rewardBefore + goal.RewardValue);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AllPlayersDead_TransitionsResultToDied()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = LoadGoStraight(runner);
        var player = game.GetNode<Player>("Player");

        player.Health.CurrentHealth = 0f;

        AssertThat(game.Result).IsEqual(GameResult.Died);
    }
}
