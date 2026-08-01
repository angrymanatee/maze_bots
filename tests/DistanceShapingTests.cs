using GdUnit4;
using Godot;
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

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Evaluate_FirstStepContributesZero_ThenTelescopes()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var root = (Node3D)runner.Scene();
        var goal = root.GetNode<GameRunnerBase>("GoalReachGame").GetNode<Goal>("Goal");

        var term = AutoFree(new DistanceShaping { Gamma = 1f, Weight = 1f });
        root.AddChild(term);

        // First step primes previous potential (Phi = -2), contributes 0.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(2, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqual(0f);

        // Move closer: Phi(s') = -1. Delta = 1*(-1) - (-2) = 1.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(1, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqualApprox(1f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Reset_RestoresFirstStepBehavior()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var root = (Node3D)runner.Scene();
        var goal = root.GetNode<GameRunnerBase>("GoalReachGame").GetNode<Goal>("Goal");

        var term = AutoFree(new DistanceShaping { Gamma = 1f, Weight = 1f });
        root.AddChild(term);

        term.GlobalPosition = goal.GlobalPosition + new Vector3(2, 0, 0);
        term.Evaluate(0.016);          // primes previous potential
        term.Reset();

        // After reset, the next step is again a priming step -> 0.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(1, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqual(0f);
    }
}
