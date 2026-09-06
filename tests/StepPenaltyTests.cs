using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class StepPenaltyTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Evaluate_ReturnsNegativePenalty()
    {
        var term = AutoFree(new StepPenalty());
        term.Penalty = 0.05f;
        AssertThat(term.Evaluate(0.016)).IsEqual(-0.05f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Cadence_IsPerDecision_SoThePenaltyIsPerAgentStepNotPerElapsedFrame()
    {
        var term = AutoFree(new StepPenalty());
        AssertThat(term.Cadence).IsEqual(RewardCadence.Decision);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EnabledByDefault()
    {
        var term = AutoFree(new StepPenalty());
        AssertThat(term.Enabled).IsTrue();
    }
}
