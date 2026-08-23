using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalBearingSensorTests
{
    [TestCase]
    public void Encode_GoalDirectlyAhead_ReturnsZeroBearing()
    {
        // Body forward is -Z, so a goal straight ahead sits at negative Z.
        float[] encoded = GoalBearingSensor.Encode(new Vector3(0f, 0f, -5f));

        AssertThat(encoded.Length).IsEqual(3);
        AssertThat(encoded[0]).IsEqualApprox(1.0f, 0.001f);
        AssertThat(encoded[1]).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    public void Encode_BearingIsUnitLength()
    {
        float[] encoded = GoalBearingSensor.Encode(new Vector3(3f, 0f, -4f));

        AssertThat(encoded[0] * encoded[0] + encoded[1] * encoded[1]).IsEqualApprox(1.0f, 0.001f);
    }

    [TestCase]
    public void Encode_LeftAndRightGoalsHaveOppositeSinSign()
    {
        float[] left = GoalBearingSensor.Encode(new Vector3(-5f, 0f, 0f));
        float[] right = GoalBearingSensor.Encode(new Vector3(5f, 0f, 0f));

        AssertThat(left[1]).IsEqualApprox(-right[1], 0.001f);
        AssertThat(Mathf.Abs(left[1])).IsGreater(0.9f);
    }

    [TestCase]
    public void Encode_RangeIsLogCompressedAndIgnoresHeight()
    {
        float[] near = GoalBearingSensor.Encode(new Vector3(0f, 0f, -1f));
        float[] far = GoalBearingSensor.Encode(new Vector3(0f, 0f, -100f));
        float[] elevated = GoalBearingSensor.Encode(new Vector3(0f, 50f, -1f));

        AssertThat(near[2]).IsEqualApprox(Mathf.Log(2.0f), 0.001f);
        AssertThat(far[2]).IsGreater(near[2]);
        AssertThat(elevated[2]).IsEqualApprox(near[2], 0.001f);
    }

    [TestCase]
    public void Encode_AtGoal_ReturnsFiniteValues()
    {
        // Degenerate case: the sensor sits exactly on the goal, so the bearing is undefined.
        float[] encoded = GoalBearingSensor.Encode(Vector3.Zero);

        AssertThat(float.IsFinite(encoded[0])).IsTrue();
        AssertThat(float.IsFinite(encoded[1])).IsTrue();
        AssertThat(encoded[2]).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_WithNoGoalInTree_ReturnsZeros()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/sensors/GoalBearingSensor.tscn", true, false);
        var sensor = (GoalBearingSensor)runner.Scene();

        Observation observation = sensor.GetObservation();

        AssertThat(observation.Kind).IsEqual(ObservationKind.GoalBearing);
        AssertThat(observation.Values).IsEqual(new float[] { 0f, 0f, 0f });
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_IsRelativeToSensorHeading()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var goal = game.GetNode<Goal>("Goal");
        var sensor = AutoFree(new GoalBearingSensor());
        game.AddChild(sensor);
        sensor.GlobalPosition = goal.GlobalPosition + new Vector3(0f, 0f, 10f);
        sensor.LookAt(goal.GlobalPosition, Vector3.Up);

        Observation facingGoal = sensor.GetObservation();
        sensor.RotateY(Mathf.Pi);
        Observation facingAway = sensor.GetObservation();

        AssertThat(facingGoal.Values[0]).IsEqualApprox(1.0f, 0.01f);
        AssertThat(facingAway.Values[0]).IsEqualApprox(-1.0f, 0.01f);
        AssertThat(facingGoal.Values[2]).IsEqualApprox(facingAway.Values[2], 0.001f);
    }
}
