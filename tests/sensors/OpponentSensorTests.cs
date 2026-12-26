using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class OpponentSensorTests
{
    private static readonly Vector3 Ahead = new(0, 0, -3);
    private static readonly Vector3 FacingSameWay = new(0, 0, -1);

    [TestCase]
    public void Encode_Position_MatchesTheGoalBearingConvention()
    {
        float[] ahead = OpponentSensor.Encode(Ahead, Vector3.Zero, FacingSameWay, 1.0f);
        float[] right = OpponentSensor.Encode(new Vector3(2, 0, 0), Vector3.Zero, FacingSameWay, 1.0f);

        AssertThat(ahead.Length).IsEqual(10);
        AssertThat(ahead[0]).IsEqualApprox(1.0f, 1e-5f);
        AssertThat(ahead[1]).IsEqualApprox(0.0f, 1e-5f);
        AssertThat(ahead[2]).IsEqualApprox(Mathf.Log(4.0f), 1e-5f);
        AssertThat(right[1]).IsEqualApprox(1.0f, 1e-5f);
    }

    [TestCase]
    public void Encode_Velocity_IsForwardThenRight()
    {
        float[] closing = OpponentSensor.Encode(Ahead, new Vector3(0, 0, 5), FacingSameWay, 1.0f);
        float[] crossing = OpponentSensor.Encode(Ahead, new Vector3(5, 0, 0), FacingSameWay, 1.0f);

        AssertThat(closing[3]).IsEqualApprox(-1.0f, 1e-5f);
        AssertThat(closing[4]).IsEqualApprox(0.0f, 1e-5f);
        AssertThat(crossing[3]).IsEqualApprox(0.0f, 1e-5f);
        AssertThat(crossing[4]).IsEqualApprox(1.0f, 1e-5f);
    }

    [TestCase]
    public void Encode_FacingHealthAndStatus()
    {
        float[] facingObserver = OpponentSensor.Encode(Ahead, Vector3.Zero, new Vector3(0, 0, 1), 0.4f);

        AssertThat(facingObserver[5]).IsEqualApprox(-1.0f, 1e-5f);
        AssertThat(facingObserver[6]).IsEqualApprox(0.0f, 1e-5f);
        AssertThat(facingObserver[7]).IsEqualApprox(0.4f, 1e-5f);
        AssertThat(facingObserver[8]).IsEqual(1.0f);
        AssertThat(facingObserver[9]).IsEqual(0.0f);
    }
}
