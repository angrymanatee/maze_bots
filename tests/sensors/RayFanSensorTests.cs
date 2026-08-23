using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class RayFanSensorTests
{
    [TestCase]
    public void RayDirections_ReturnsRequestedCountOfUnitVectorsInThePlane()
    {
        Vector3[] directions = RayFanSensor.RayDirections(16);

        AssertThat(directions.Length).IsEqual(16);
        foreach (Vector3 direction in directions)
        {
            AssertThat(direction.Length()).IsEqualApprox(1.0f, 0.001f);
            AssertThat(direction.Y).IsEqualApprox(0.0f, 0.001f);
        }
    }

    [TestCase]
    public void RayDirections_FirstRayPointsBodyForward()
    {
        Vector3[] directions = RayFanSensor.RayDirections(4);

        AssertThat(directions[0].Z).IsEqualApprox(-1.0f, 0.001f);
        AssertThat(directions[0].X).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    public void RayDirections_SpansAFullRing()
    {
        Vector3[] directions = RayFanSensor.RayDirections(4);

        // Quarter turn clockwise from forward is +X (to the right).
        AssertThat(directions[1].X).IsEqualApprox(1.0f, 0.001f);
        AssertThat(directions[2].Z).IsEqualApprox(1.0f, 0.001f);
        AssertThat(directions[3].X).IsEqualApprox(-1.0f, 0.001f);
    }

    [TestCase]
    public void EncodeHit_Miss_IsAllZero()
    {
        float[] encoded = RayFanSensor.EncodeHit(0f, 10f, 0, new int[] { 1, 3, 5 });

        AssertThat(encoded).IsEqual(new float[] { 0f, 0f, 0f });
    }

    [TestCase]
    public void EncodeHit_TouchingHit_IsOneInTheMatchingChannelOnly()
    {
        float[] encoded = RayFanSensor.EncodeHit(0f, 10f, 3, new int[] { 1, 3, 5 });

        AssertThat(encoded).IsEqual(new float[] { 0f, 1f, 0f });
    }

    [TestCase]
    public void EncodeHit_ProximityIsOneMinusNormalisedDistance()
    {
        float[] encoded = RayFanSensor.EncodeHit(2.5f, 10f, 1, new int[] { 1, 3, 5 });

        AssertThat(encoded[0]).IsEqualApprox(0.75f, 0.001f);
        AssertThat(encoded[1]).IsEqual(0f);
        AssertThat(encoded[2]).IsEqual(0f);
    }

    [TestCase]
    public void EncodeHit_UnlistedLayer_IsAllZero()
    {
        float[] encoded = RayFanSensor.EncodeHit(1f, 10f, 2, new int[] { 1, 3, 5 });

        AssertThat(encoded).IsEqual(new float[] { 0f, 0f, 0f });
    }

    [TestCase]
    public void EncodeHit_AlwaysReturnsOneValuePerClassLayer()
    {
        AssertThat(RayFanSensor.EncodeHit(1f, 10f, 1, new int[] { 1 }).Length).IsEqual(1);
        AssertThat(RayFanSensor.EncodeHit(1f, 10f, 1, new int[] { 1, 3, 5 }).Length).IsEqual(3);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_WidthIsRaysTimesClassLayers()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/sensors/RayFanSensor.tscn", true, false);
        var sensor = (RayFanSensor)runner.Scene();

        Observation observation = sensor.GetObservation();

        AssertThat(observation.Kind).IsEqual(ObservationKind.Rays);
        AssertThat(observation.Values.Length).IsEqual(sensor.NumRays * sensor.ClassLayers.Count);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_DetectsAWallInTheWorldChannel()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var sensor = AutoFree(new RayFanSensor());
        goStraight.AddChild(sensor);
        sensor.GlobalPosition = Vector3.Zero;

        Observation observation = sensor.GetObservation();

        // GoStraight is walled, so at the origin at least one ray must hit something on the
        // world channel (channel 0), and nothing may land in the reserved enemy/trap channels.
        int channelCount = sensor.ClassLayers.Count;
        var worldChannel = observation.Values.Where((_, index) => index % channelCount == 0);
        var reservedChannels = observation.Values.Where((_, index) => index % channelCount != 0);

        AssertThat(worldChannel.Max()).IsGreater(0.0f);
        AssertThat(reservedChannels.Max()).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_RotatingTheSensorRotatesWhichRaySeesTheWall()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var sensor = AutoFree(new RayFanSensor());
        goStraight.AddChild(sensor);
        sensor.GlobalPosition = Vector3.Zero;
        sensor.NumRays = 4;

        float[] before = sensor.GetObservation().Values;
        sensor.RotateY(Mathf.Pi / 2f);
        float[] after = sensor.GetObservation().Values;

        // Body-frame property: rays are cast through the sensor basis, so a +90 degree yaw
        // permutes the readings. RotateY(+pi/2) maps body forward (0,0,-1) to world (-1,0,0),
        // which is where ray 3 pointed before -- so after[k] must equal before[(k + 3) % 4].
        int channelCount = sensor.ClassLayers.Count;
        for (int rayIndex = 0; rayIndex < 4; rayIndex++)
        {
            int source = ((rayIndex + 3) % 4) * channelCount;
            AssertThat(after[rayIndex * channelCount]).IsEqualApprox(before[source], 0.01f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void DebugDraw_TogglingCreatesAndFreesTheMesh()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var sensor = AutoFree(new RayFanSensor());
        goStraight.AddChild(sensor);

        AssertThat(sensor.GetChildren().OfType<MeshInstance3D>().Any()).IsFalse();

        sensor.DebugDraw = true;
        sensor.GetObservation();
        AssertThat(sensor.GetChildren().OfType<MeshInstance3D>().Any()).IsTrue();

        sensor.DebugDraw = false;
        sensor.GetObservation();
        AssertThat(sensor.GetChildren().OfType<MeshInstance3D>().Any()).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void DebugDraw_DisabledByDefault()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/sensors/RayFanSensor.tscn", true, false);
        var sensor = (RayFanSensor)runner.Scene();

        AssertThat(sensor.DebugDraw).IsFalse();
    }
}
