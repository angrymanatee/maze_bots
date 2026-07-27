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
}
