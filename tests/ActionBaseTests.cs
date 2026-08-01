using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ActionBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumAndEmitReward_EmitsFromZero()
    {
        var action = AutoFree(new ActionBase());
        float capturedOld = -1f, capturedNew = -1f;
        action.Reward += (old, next) => { capturedOld = old; capturedNew = next; };

        action.AccumAndEmitReward(2.0f);

        AssertThat(capturedOld).IsEqual(0.0f);
        AssertThat(capturedNew).IsEqual(2.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumAndEmitReward_SecondCall_CarriesForward()
    {
        var action = AutoFree(new ActionBase());
        float capturedOld = -1f, capturedNew = -1f;
        action.Reward += (old, next) => { capturedOld = old; capturedNew = next; };

        action.AccumAndEmitReward(2.0f);
        action.AccumAndEmitReward(3.0f);

        AssertThat(capturedOld).IsEqual(2.0f);
        AssertThat(capturedNew).IsEqual(5.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumAndEmitReward_NegativeReward_Decrements()
    {
        var action = AutoFree(new ActionBase());
        float capturedNew = -1f;
        action.Reward += (old, next) => { capturedNew = next; };

        action.AccumAndEmitReward(5.0f);
        action.AccumAndEmitReward(-2.0f);

        AssertThat(capturedNew).IsEqual(3.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ActionReward_DefaultIsOne()
    {
        var action = AutoFree(new ActionBase());
        AssertThat(action.ActionReward).IsEqual(1.0f);
    }
}
