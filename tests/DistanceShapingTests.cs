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

    // Loads the standalone Goal scene (a bare Area3D that adds itself to the "observation" group
    // in _Ready) and parents a DistanceShaping term under it. Deliberately avoids GoStraight/
    // RLController: that scene binds a godot_rl socket and repeated loads destabilise the headless
    // test host (see the integration-harness note in project memory). This test only needs a live
    // SceneTree and a Goal in the group, both of which Goal.tscn provides cheaply.
    private static (DistanceShaping term, Goal goal) BuildGoalScene(ISceneRunner runner, float gamma, float weight)
    {
        var goal = (Goal)runner.Scene();
        var term = AutoFree(new DistanceShaping { Gamma = gamma, Weight = weight });
        goal.AddChild(term);
        return (term, goal);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Evaluate_FirstStepContributesZero_ThenTelescopes()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var (term, goal) = BuildGoalScene(runner, gamma: 1f, weight: 1f);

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
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var (term, goal) = BuildGoalScene(runner, gamma: 1f, weight: 1f);

        term.GlobalPosition = goal.GlobalPosition + new Vector3(2, 0, 0);
        term.Evaluate(0.016);          // primes previous potential
        term.Reset();

        // After reset, the next step is again a priming step -> 0.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(1, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqual(0f);
    }
}
