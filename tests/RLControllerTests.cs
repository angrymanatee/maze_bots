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
    [TestCategory("Integration")]
    public void CollectObservations_WithNoObservationNodes_ReturnsEmpty()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();

        // Remove observation nodes to test the empty case
        foreach (var child in controller.GetChildren().OfType<Node>().ToList())
        {
            if (child.IsInGroup("observation"))
            {
                controller.RemoveChild(child);
            }
        }

        var observations = controller.CollectObservations().ToList();

        AssertThat(observations).IsEmpty();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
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
    [TestCategory("Integration")]
    public void OnGameEnded_SetsDonePoppedByPopDone()
    {
        var controller = AutoFree(new RLController());

        controller.OnGameEnded(GameResult.Won, null);

        AssertThat(controller.PopDone()).IsTrue();
        AssertThat(controller.PopDone()).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RLAgent_GetDone_ReturnsAndResetsControllerDone()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        controller.OnGameEnded(GameResult.TimedOut, null);
        var rlAgentNode = controller.GetNode("RLAgent");

        var firstResult = (bool)rlAgentNode.Call("get_done");
        var secondResult = (bool)rlAgentNode.Call("get_done");

        AssertThat(firstResult).IsTrue();
        AssertThat(secondResult).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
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
    [TestCategory("Integration")]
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
    [TestCategory("Integration")]
    public void GetCommand_ConvertsBodyFrameMovementToWorldFrame()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        controller.Rotation = new Vector3(0f, Mathf.Pi / 2f, 0f);
        var rlAgentNode = controller.GetNode("RLAgent");
        var action = new Godot.Collections.Dictionary
        {
            ["movement"] = new Godot.Collections.Array { 1.0f, 0.0f },
            ["rotation"] = new Godot.Collections.Array { 0.0f },
        };
        rlAgentNode.Call("set_action", action);

        var command = controller.GetCommand();

        // Body forward is -Z. Yawed +90 degrees about Y, that maps to world -X.
        AssertThat(command.direction.X).IsEqualApprox(-1.0f, 0.001f);
        AssertThat(command.direction.Z).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCommand_ReadsRotationIntoTurn()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var rlAgentNode = controller.GetNode("RLAgent");
        var action = new Godot.Collections.Dictionary
        {
            ["movement"] = new Godot.Collections.Array { 0.0f, 0.0f },
            ["rotation"] = new Godot.Collections.Array { -0.75f },
        };
        rlAgentNode.Call("set_action", action);

        var command = controller.GetCommand();

        AssertThat(command.turn).IsEqualApprox(-0.75f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RLAgent_GetActionSpace_DeclaresMovementAndRotation()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var rlAgentNode = controller.GetNode("RLAgent");

        var actionSpace = (Godot.Collections.Dictionary)rlAgentNode.Call("get_action_space");
        var movementSpace = (Godot.Collections.Dictionary)actionSpace["movement"];
        var rotationSpace = (Godot.Collections.Dictionary)actionSpace["rotation"];

        AssertThat((int)movementSpace["size"]).IsEqual(2);
        AssertThat((string)movementSpace["action_type"]).IsEqual("continuous");
        AssertThat((int)rotationSpace["size"]).IsEqual(1);
        AssertThat((string)rotationSpace["action_type"]).IsEqual("continuous");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RLAgent_GetObsSpace_DeclaresRaysAndGoalBearing()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var controller = AutoFree(GD.Load<PackedScene>("res://player/controllers/RLController.tscn").Instantiate<RLController>());
        game.AddChild(controller);
        var rlAgentNode = controller.GetNode("RLAgent");

        var obsSpace = (Godot.Collections.Dictionary)rlAgentNode.Call("get_obs_space");
        var raysSpace = (Godot.Collections.Dictionary)obsSpace["rays"];
        var bearingSpace = (Godot.Collections.Dictionary)obsSpace["goalbearing"];

        AssertThat((int)((Godot.Collections.Array)raysSpace["size"])[0]).IsEqual(48);
        AssertThat((int)((Godot.Collections.Array)bearingSpace["size"])[0]).IsEqual(3);
    }
}
