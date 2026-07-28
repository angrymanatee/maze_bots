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
        var controller = AutoFree(GD.Load<PackedScene>("res://player/controllers/RLController.tscn").Instantiate<RLController>());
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

    [TestCase]
    [RequireGodotRuntime]
    public void RLAgent_GetObs_ReturnsObservationVectorFromController()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var goal = game.GetNode<Goal>("Goal");
        var controller = AutoFree(GD.Load<PackedScene>("res://player/controllers/RLController.tscn").Instantiate<RLController>());
        game.AddChild(controller);
        var rlAgentNode = controller.GetNode("RLAgent");

        var result = (Godot.Collections.Dictionary)rlAgentNode.Call("get_obs");
        var obs = (float[])result["obs"];

        AssertThat(obs).IsEqual(new float[]
        {
            goal.GlobalPosition.X, goal.GlobalPosition.Y, goal.GlobalPosition.Z,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RLAgent_GetReward_ReturnsAndResetsControllerReward()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        controller.AccumulateReward(0f, 2.0f);
        var rlAgentNode = controller.GetNode("RLAgent");

        var result = (float)rlAgentNode.Call("get_reward");

        AssertThat(result).IsEqual(2.0f);
        AssertThat(controller.reward).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GetCommand_WithNoActionSet_ReturnsDefaultCommand()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();

        var command = controller.GetCommand();

        AssertThat(command.direction).IsEqual(Godot.Vector3.Zero);
        AssertThat(command.action).IsEqual(Action.None);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GetCommand_ReadsDirectionFromRLAgentAction()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var rlAgentNode = controller.GetNode("RLAgent");
        var action = new Godot.Collections.Dictionary
        {
            ["direction"] = new Godot.Collections.Array { 0.5f, -0.25f },
        };
        rlAgentNode.Call("set_action", action);

        var command = controller.GetCommand();

        AssertThat(command.direction).IsEqual(new Godot.Vector3(0.5f, 0f, -0.25f));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RLAgent_GetActionSpace_ReturnsDirectionContinuousSpace()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var rlAgentNode = controller.GetNode("RLAgent");

        var actionSpace = (Godot.Collections.Dictionary)rlAgentNode.Call("get_action_space");
        var directionSpace = (Godot.Collections.Dictionary)actionSpace["direction"];

        AssertThat((int)directionSpace["size"]).IsEqual(2);
        AssertThat((string)directionSpace["action_type"]).IsEqual("continuous");
    }
}
