using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class RewardShapingIntegrationTests
{
    // End-to-end: the DistanceShaping term baked into RLController.tscn, running inside a real
    // level, finds the level's Goal via the "observation" group and reads its own GlobalPosition
    // (which tracks the player, since the term is nested at local origin under the controller).
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void TermInRealLevel_ShapesPositivelyWhenMovingTowardGoal()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var game = ((Node3D)runner.Scene()).GetNode<GameRunnerBase>("GoalReachGame");
        var player = game.GetNode<Player>("Player");
        var goal = game.GetNode<Goal>("Goal");
        var term = player.GetChildren().OfType<ControllerBase>().First()
            .GetChildren().OfType<DistanceShaping>().First();

        term.Reset();
        term.Evaluate(0.016);   // prime previous potential at the spawn position
        player.GlobalPosition = player.GlobalPosition.MoveToward(goal.GlobalPosition, 1.0f);

        AssertThat(term.Evaluate(0.016)).IsGreater(0f);
    }

    // The RL controller scene loaded on its own has no Goal in the tree; the term's null-goal
    // guard must contribute 0 rather than dereference a missing goal.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void TermInGoallessControllerScene_ContributesZero()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var term = controller.GetChildren().OfType<DistanceShaping>().First();

        AssertThat(term.Evaluate(0.016)).IsEqual(0f);
    }
}
