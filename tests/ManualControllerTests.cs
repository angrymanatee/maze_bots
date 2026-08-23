using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ManualControllerTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCommand_NoInput_ReturnsNoneActionAndZeroDirection()
    {
        var controller = AutoFree(new ManualController());
        var cmd = controller.GetCommand();
        AssertThat(cmd.action).IsEqual(Action.None);
        AssertThat(cmd.direction).IsEqual(Vector3.Zero);
    }

    [TestCase]
    public void AimToTurnRate_OnTarget_ReturnsZero()
    {
        AssertThat(ManualController.AimToTurnRate(1.0f, 1.0f, 4.0f)).IsEqualApprox(0.0f, 0.0001f);
    }

    [TestCase]
    public void AimToTurnRate_SmallErrorEitherSide_HasOppositeSigns()
    {
        float positiveError = ManualController.AimToTurnRate(0.1f, 0.0f, 1.0f);
        float negativeError = ManualController.AimToTurnRate(-0.1f, 0.0f, 1.0f);

        AssertThat(positiveError).IsGreater(0.0f);
        AssertThat(negativeError).IsLess(0.0f);
        AssertThat(positiveError).IsEqualApprox(-negativeError, 0.0001f);
    }

    [TestCase]
    public void AimToTurnRate_LargeError_SaturatesAtUnitMagnitude()
    {
        AssertThat(ManualController.AimToTurnRate(Mathf.Pi * 0.9f, 0.0f, 4.0f)).IsEqualApprox(1.0f, 0.0001f);
        AssertThat(ManualController.AimToTurnRate(-Mathf.Pi * 0.9f, 0.0f, 4.0f)).IsEqualApprox(-1.0f, 0.0001f);
    }

    [TestCase]
    public void AimToTurnRate_AcrossPiWrap_TakesShortWayRound()
    {
        // Current heading just below +pi, desired just above -pi: the short path is a small
        // positive step across the wrap, not a near-full-circle negative sweep.
        float result = ManualController.AimToTurnRate(-Mathf.Pi + 0.1f, Mathf.Pi - 0.1f, 1.0f);

        AssertThat(result).IsGreater(0.0f);
        AssertThat(result).IsLess(0.5f);
    }
}
