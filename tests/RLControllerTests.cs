using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class RLControllerTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void CollectObservations_IncludesGoalObservation()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var goal = game.GetNode<Goal>("Goal");
        var controller = AutoFree(new RLController());
        game.AddChild(controller);

        var observations = controller.CollectObservations().ToList();

        AssertThat(observations).Contains(new Observation(ObservationKind.Goal, goal.GlobalPosition));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CollectObservations_WithNoObservationNodes_ReturnsEmpty()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();

        var observations = controller.CollectObservations().ToList();

        AssertThat(observations).IsEmpty();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GetObservationVector_FlattensGoalPosition()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var goal = game.GetNode<Goal>("Goal");
        var controller = AutoFree(new RLController());
        game.AddChild(controller);

        var obs = controller.GetObservationVector();

        AssertThat(obs).IsEqual(new float[]
        {
            goal.GlobalPosition.X, goal.GlobalPosition.Y, goal.GlobalPosition.Z,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PopReward_ReturnsAccumulatedRewardAndResetsToZero()
    {
        var controller = AutoFree(new RLController());
        controller.AccumulateReward(0f, 4.5f);

        var popped = controller.PopReward();

        AssertThat(popped).IsEqual(4.5f);
        AssertThat(controller.reward).IsEqual(0.0f);
    }
}
