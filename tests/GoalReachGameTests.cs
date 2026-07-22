using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalReachGameTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void Ready_SpawnsOnePlayerAtSpawnMarkerPosition()
    {
        using var runner = ISceneRunner.Load("res://game/GoalReachGame.tscn", true, false);
        var game = (GoalReachGame)runner.Scene();

        var spawnMarker = game.GetNode<SpawnMarker>("SpawnMarker");
        var player = game.GetNode<Player>("Player");

        AssertThat(player).IsNotNull();
        AssertThat(player.GlobalPosition).IsEqual(spawnMarker.GlobalPosition);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GoalReached_TransitionsResultToWon_AndGrantsReward()
    {
        using var runner = ISceneRunner.Load("res://game/GoalReachGame.tscn", true, false);
        var game = (GoalReachGame)runner.Scene();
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
        using var runner = ISceneRunner.Load("res://game/GoalReachGame.tscn", true, false);
        var game = (GoalReachGame)runner.Scene();
        var player = game.GetNode<Player>("Player");

        player.Health.CurrentHealth = 0f;

        AssertThat(game.Result).IsEqual(GameResult.Died);
    }
}
