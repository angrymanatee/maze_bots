using Godot;
using System.Linq;

namespace MazeBots;

public partial class GoalBearingSensor : Node3D, IObservation
{
    [Export] public bool Enabled = true;

    private Goal goal;

    public override void _Ready()
    {
        base._Ready();
        Enabled = RLConfig.GetBool("goal_bearing_sensor", "enabled", Enabled);
        if (!Enabled)
        {
            return;
        }
        AddToGroup("observation");
    }

    /// Encodes a goal offset already expressed in the sensor's body frame as
    /// (cos, sin, log(1+range)). The (cos, sin) pair avoids the wrap discontinuity of a raw
    /// angle; log compresses range so the signal stays informative near and far. Height is
    /// dropped -- the task is planar.
    public static float[] Encode(Vector3 bodyFrameOffset)
    {
        var planar = new Vector2(bodyFrameOffset.X, -bodyFrameOffset.Z);
        float range = planar.Length();

        // Standing exactly on the goal leaves the bearing undefined; report straight ahead.
        Vector2 bearing = range > 0.0001f ? planar / range : new Vector2(0f, 1f);

        return new float[] { bearing.Y, bearing.X, Mathf.Log(1.0f + range) };
    }

    public Observation GetObservation()
    {
        // Mirrors DistanceShaping: the controller scene can be instantiated without a goal
        // in the tree (controller-only tests), so a missing goal is not an error.
        goal ??= GetTree().GetNodesInGroup("goal").OfType<Goal>().FirstOrDefault();
        if (goal is null)
        {
            return new Observation(ObservationKind.GoalBearing, new float[3]);
        }

        Vector3 bodyFrameOffset = GlobalTransform.Basis.Inverse() * (goal.GlobalPosition - GlobalPosition);
        return new Observation(ObservationKind.GoalBearing, Encode(bodyFrameOffset));
    }
}
