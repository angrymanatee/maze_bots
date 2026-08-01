using Godot;

namespace MazeBots;

public partial class DistanceShaping : RewardBase
{
    public static float ShapingDelta(float previousPotential, float currentPotential, float gamma)
        => gamma * currentPotential - previousPotential;
}
