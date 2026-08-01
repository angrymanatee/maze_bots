using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ControllerBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCommand_ReturnsDefaultCommand()
    {
        var controller = AutoFree(new ControllerBase());
        var cmd = controller.GetCommand();
        AssertThat(cmd.action).IsEqual(Action.None);
        AssertThat(cmd.direction).IsEqual(Godot.Vector3.Zero);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Reinitialize_SetsRewardToZero()
    {
        var controller = AutoFree(new ControllerBase());
        controller.reward = 5.0f;
        controller.Reinitialize();
        AssertThat(controller.reward).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumulateReward_AddsDifference()
    {
        var controller = AutoFree(new ControllerBase());
        controller.AccumulateReward(oldReward: 2f, newReward: 5f);
        AssertThat(controller.reward).IsEqual(3.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumulateReward_IsAdditive()
    {
        var controller = AutoFree(new ControllerBase());
        controller.AccumulateReward(0f, 3f);
        controller.AccumulateReward(1f, 4f);
        AssertThat(controller.reward).IsEqual(6.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumulateReward_CanDecrease()
    {
        var controller = AutoFree(new ControllerBase());
        controller.AccumulateReward(0f, 5f);
        controller.AccumulateReward(5f, 2f);
        AssertThat(controller.reward).IsEqual(2.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumulateReward_SingleArg_AddsDeltaToReward()
    {
        var controller = AutoFree(new ControllerBase());
        controller.reward = 5.0f;

        controller.AccumulateReward(2.5f);

        AssertThat(controller.reward).IsEqual(7.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void OnGameEnded_DefaultImplementation_DoesNotThrow()
    {
        var controller = AutoFree(new ControllerBase());
        var player = AutoFree(GD.Load<PackedScene>("res://player/Player.tscn").Instantiate<Player>());

        controller.OnGameEnded(GameResult.Won, player);
    }
}
