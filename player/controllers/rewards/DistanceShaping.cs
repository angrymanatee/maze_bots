using Godot;
using System.Linq;

namespace MazeBots;

public partial class DistanceShaping : RewardBase
{
    [Export] public float Gamma = 0.99f;
    [Export] public float Weight = 1.0f;

    private Goal goal;
    private float? previousPotential;

    public override void _Ready()
    {
        base._Ready();
        Enabled = RLConfig.GetBool("distance_shaping", "enabled", Enabled);
        Gamma = RLConfig.GetFloat("distance_shaping", "gamma", Gamma);
        Weight = RLConfig.GetFloat("distance_shaping", "weight", Weight);
    }

    public static float ShapingDelta(float previousPotential, float currentPotential, float gamma)
        => gamma * currentPotential - previousPotential;

    public override float Evaluate(double delta)
    {
        // This term lives in the shared controller scene, which can be instantiated before or
        // without a goal in the tree (e.g. controller-only tests). No goal -> no shaping.
        goal ??= GetTree().GetNodesInGroup("goal").OfType<Goal>().FirstOrDefault();
        if (goal is null)
        {
            return 0f;
        }

        float currentPotential = -GlobalPosition.DistanceTo(goal.GlobalPosition);

        if (previousPotential is null)
        {
            previousPotential = currentPotential;
            return 0f;
        }

        float contribution = Weight * ShapingDelta(previousPotential.Value, currentPotential, Gamma);
        previousPotential = currentPotential;
        return contribution;
    }

    public override void Reset() => previousPotential = null;
}
