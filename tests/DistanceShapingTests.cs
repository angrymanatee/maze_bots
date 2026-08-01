using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class DistanceShapingTests
{
    [TestCase]
    public void ShapingDelta_ComputesGammaWeightedPotentialDifference()
    {
        // Phi(s) = -2, Phi(s') = -1, gamma = 0.9  ->  0.9 * (-1) - (-2) = 1.1
        float delta = DistanceShaping.ShapingDelta(previousPotential: -2f, currentPotential: -1f, gamma: 0.9f);
        AssertThat(delta).IsEqualApprox(1.1f, 1e-4f);
    }

    [TestCase]
    public void ShapingDelta_ZeroWhenPotentialUnchangedAndGammaOne()
    {
        // Moving nowhere with gamma 1: 1 * (-3) - (-3) = 0
        float delta = DistanceShaping.ShapingDelta(previousPotential: -3f, currentPotential: -3f, gamma: 1f);
        AssertThat(delta).IsEqualApprox(0f, 1e-4f);
    }
}
