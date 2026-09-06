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

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_SumsOnlyEnabledTerms()
    {
        var controller = AutoFree(new ControllerBase());
        // RecordingTerm rather than StepPenalty: this test is about ControllerBase summing
        // enabled terms, and pinning it to a concrete term made it fail when StepPenalty
        // moved to Decision cadence -- a change that has nothing to do with what it asserts.
        var enabled = new RecordingTerm(RewardCadence.PhysicsFrame, contribution: -0.1f);
        var disabled = new RecordingTerm(RewardCadence.PhysicsFrame, contribution: -0.5f)
        {
            Enabled = false,
        };
        controller.AddChild(enabled);
        controller.AddChild(disabled);
        controller._Ready();   // caches term children

        controller._PhysicsProcess(0.016);

        AssertThat(controller.reward).IsEqualApprox(-0.1f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ResetRewards_CascadesResetToTerms()
    {
        var controller = AutoFree(new ControllerBase());
        var term = new RecordingResetTerm();
        controller.AddChild(term);
        controller._Ready();

        controller.ResetRewards();

        AssertThat(term.ResetCount).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_DoesNotEvaluateDecisionCadenceTerms()
    {
        var controller = AutoFree(new ControllerBase());
        var perFrame = new RecordingTerm(RewardCadence.PhysicsFrame, contribution: 1f);
        var perDecision = new RecordingTerm(RewardCadence.Decision, contribution: 10f);
        controller.AddChild(perFrame);
        controller.AddChild(perDecision);
        controller._Ready();

        controller._PhysicsProcess(0.016);

        AssertThat(perFrame.EvaluateCount).IsEqual(1);
        AssertThat(perDecision.EvaluateCount).IsEqual(0);
        AssertThat(controller.reward).IsEqualApprox(1f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EvaluateDecisionRewards_DoesNotEvaluatePhysicsFrameTerms()
    {
        var controller = AutoFree(new ControllerBase());
        var perFrame = new RecordingTerm(RewardCadence.PhysicsFrame, contribution: 1f);
        var perDecision = new RecordingTerm(RewardCadence.Decision, contribution: 10f);
        controller.AddChild(perFrame);
        controller.AddChild(perDecision);
        controller._Ready();

        controller.EvaluateDecisionRewards();

        AssertThat(perFrame.EvaluateCount).IsEqual(0);
        AssertThat(perDecision.EvaluateCount).IsEqual(1);
        AssertThat(controller.reward).IsEqualApprox(10f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EvaluateDecisionRewards_SkipsDisabledTerms()
    {
        var controller = AutoFree(new ControllerBase());
        var disabled = new RecordingTerm(RewardCadence.Decision, contribution: 10f) { Enabled = false };
        controller.AddChild(disabled);
        controller._Ready();

        controller.EvaluateDecisionRewards();

        AssertThat(disabled.EvaluateCount).IsEqual(0);
        AssertThat(controller.reward).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ResetRewards_CascadesToBothCadences()
    {
        var controller = AutoFree(new ControllerBase());
        var perFrame = new RecordingResetTerm();
        var perDecision = new RecordingDecisionResetTerm();
        controller.AddChild(perFrame);
        controller.AddChild(perDecision);
        controller._Ready();

        controller.ResetRewards();

        AssertThat(perFrame.ResetCount).IsEqual(1);
        AssertThat(perDecision.ResetCount).IsEqual(1);
    }
}

public partial class RecordingResetTerm : RewardBase
{
    public int ResetCount;
    public override void Reset() => ResetCount++;
}

public partial class RecordingDecisionResetTerm : RecordingResetTerm
{
    public override RewardCadence Cadence => RewardCadence.Decision;
}

public partial class RecordingTerm : RewardBase
{
    private readonly RewardCadence cadence;
    private readonly float contribution;

    public int EvaluateCount;

    public RecordingTerm() : this(RewardCadence.PhysicsFrame, 0f) { }

    public RecordingTerm(RewardCadence cadence, float contribution)
    {
        this.cadence = cadence;
        this.contribution = contribution;
    }

    public override RewardCadence Cadence => cadence;

    public override float Evaluate(double delta)
    {
        EvaluateCount++;
        return contribution;
    }
}
