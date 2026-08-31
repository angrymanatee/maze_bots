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

    // The bug this term's cadence exists to prevent, in pure arithmetic. Decomposing
    // F = gamma*Phi' - Phi with Phi = -d gives (Phi' - Phi) + (1 - gamma)*d. For a
    // stationary agent the progress part vanishes and only the (1 - gamma)*d leak
    // remains; evaluating once per physics frame pays it action_repeat times per MDP
    // transition, so the agent is rewarded for loitering far from the goal.
    [TestCase]
    public void PerPhysicsFrameEvaluation_OverpaysTheLeakByTheSubFrameCount()
    {
        const float gamma = 0.99f;
        const float distance = 16f;
        const int subFramesPerDecision = 8;
        float potential = -distance;

        float summedOverSubFrames = 0f;
        for (int frame = 0; frame < subFramesPerDecision; frame++)
        {
            summedOverSubFrames += DistanceShaping.ShapingDelta(potential, potential, gamma);
        }
        float oncePerDecision = DistanceShaping.ShapingDelta(potential, potential, gamma);

        AssertThat(oncePerDecision).IsEqualApprox((1f - gamma) * distance, 1e-3f);
        AssertThat(summedOverSubFrames)
            .IsEqualApprox(subFramesPerDecision * (1f - gamma) * distance, 1e-2f);
    }

    [TestCase]
    public void ShapingDelta_TelescopesToTotalPotentialChange_WhenGammaIsOne()
    {
        float[] potentials = { -10f, -8f, -8.5f, -3f, -0.5f };

        float sum = 0f;
        for (int step = 1; step < potentials.Length; step++)
        {
            sum += DistanceShaping.ShapingDelta(potentials[step - 1], potentials[step], gamma: 1f);
        }

        AssertThat(sum).IsEqualApprox(potentials[^1] - potentials[0], 1e-4f);
    }

    // Loads the standalone Goal scene (a bare Area3D that adds itself to the "goal" group
    // in _Ready) and parents a DistanceShaping term under it. Deliberately avoids GoStraight/
    // RLController: that scene binds a godot_rl socket and repeated loads destabilise the headless
    // test host (see the integration-harness note in project memory). This test only needs a live
    // SceneTree and a Goal in the group, both of which Goal.tscn provides cheaply.
    private static (DistanceShaping term, Goal goal) BuildGoalScene(ISceneRunner runner, float gamma, float weight)
    {
        var goal = (Goal)runner.Scene();
        var term = AutoFree(new DistanceShaping());
        goal.AddChild(term);
        // Set these after AddChild, not via an object initialiser: _Ready fires on AddChild and
        // reloads Gamma/Weight from res://configs/rl_config.cfg, silently discarding anything
        // set beforehand. Only the config's gamma being 1.0 kept this test honest before.
        term.Gamma = gamma;
        term.Weight = weight;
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

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Cadence_IsPerDecision_SoTheControllerDrivesItFromPopReward()
    {
        var term = AutoFree(new DistanceShaping());
        AssertThat(term.Cadence).IsEqual(RewardCadence.Decision);
    }

    // Builds a controller carrying a real DistanceShaping term, parented under the goal so
    // the term (at local origin) tracks whatever position the controller is moved to.
    // Gamma/Weight are set *after* AddChild because DistanceShaping._Ready overwrites them
    // from res://configs/rl_config.cfg.
    private static (ControllerBase controller, DistanceShaping term) BuildController(Goal goal, float gamma)
    {
        var controller = AutoFree(new ControllerBase());
        goal.AddChild(controller);
        var term = new DistanceShaping();
        controller.AddChild(term);
        term.Gamma = gamma;
        term.Weight = 1f;
        controller._Ready();   // partitions term children by cadence
        return (controller, term);
    }

    private static void MoveTo(ControllerBase controller, Goal goal, float distance) =>
        controller.GlobalPosition = goal.GlobalPosition + new Vector3(distance, 0, 0);

    // THE REGRESSION TEST. The shaping contribution booked into one agent decision step must
    // not depend on how many physics frames elapse inside that step. Before the cadence fix
    // the term ran in _PhysicsProcess, so a decision step of 8 frames booked 8 terms and the
    // (1 - gamma)*d leak was paid 8x per MDP transition.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ShapingPerDecisionStep_IsIndependentOfPhysicsFrameCount()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();
        const float gamma = 0.99f;

        // gamma * Phi(6) - Phi(10) = 0.99 * (-6) - (-10)
        float expected = gamma * -6f - -10f;

        foreach (int physicsFrames in new[] { 1, 2, 8, 32 })
        {
            var (controller, _) = BuildController(goal, gamma);

            MoveTo(controller, goal, 10f);
            controller.EvaluateDecisionRewards();   // primes at d = 10, contributes 0
            controller.Reinitialize();

            for (int frame = 1; frame <= physicsFrames; frame++)
            {
                MoveTo(controller, goal, 10f - 4f * frame / physicsFrames);
                controller._PhysicsProcess(1.0 / 60.0);
            }
            controller.EvaluateDecisionRewards();

            AssertThat(controller.reward).IsEqualApprox(expected, 1e-3f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void StationaryAgent_PaysTheLeakExactlyOncePerDecisionStep()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();
        const float gamma = 0.99f;
        const float distance = 16f;
        var (controller, _) = BuildController(goal, gamma);

        MoveTo(controller, goal, distance);
        controller.EvaluateDecisionRewards();
        controller.Reinitialize();

        for (int frame = 0; frame < 8; frame++)
        {
            controller._PhysicsProcess(1.0 / 60.0);
        }
        controller.EvaluateDecisionRewards();

        AssertThat(controller.reward).IsEqualApprox((1f - gamma) * distance, 1e-3f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ShapingOverManyDecisionSteps_TelescopesWhenGammaIsOne()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();
        var (controller, _) = BuildController(goal, gamma: 1f);

        float[] distances = { 12f, 9f, 10f, 4f, 1f };
        MoveTo(controller, goal, distances[0]);
        controller.EvaluateDecisionRewards();   // prime
        controller.Reinitialize();

        foreach (float distance in distances[1..])
        {
            MoveTo(controller, goal, distance);
            controller._PhysicsProcess(1.0 / 60.0);
            controller.EvaluateDecisionRewards();
        }

        // Sum F = Phi_N - Phi_0 = (-1) - (-12)
        AssertThat(controller.reward).IsEqualApprox(-distances[^1] - -distances[0], 1e-3f);
    }

    // Episode boundary, modelled on a measured socket-connected run. The reset cascade
    // (goal touch -> EndRound -> GameEnded -> MapBase.Reset -> ClearPlayer/Spawn/
    // AttachController -> Player.SetController -> ControllerBase.ResetRewards) completes
    // synchronously inside the goal-touch physics frame, which lands mid-decision-cycle: about
    // 7 physics frames then elapse before the *terminal* PopReward. So by the time the terminal
    // pop happens the player is already respawned and one tick into the new episode, and
    // previousPotential is already null.
    //
    // Required behaviour, all three parts: the terminal pop emits 0 shaping (no teleport spike
    // in either direction), it primes at the post-reset position, and the 7 intervening physics
    // frames contribute no shaping at all -- so no new-episode shaping leaks into the old
    // episode's terminal reward.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void TerminalPopAfterResetCascade_EmitsZeroAndPrimesAtThePostResetPosition()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();
        const float gamma = 0.99f;
        var (controller, _) = BuildController(goal, gamma);

        // Old episode: running in, ending at the goal.
        MoveTo(controller, goal, 4f);
        controller.EvaluateDecisionRewards();
        MoveTo(controller, goal, 0.2f);
        controller.EvaluateDecisionRewards();
        controller.Reinitialize();

        // Goal-touch frame: the reset cascade fires and the player is teleported to spawn.
        controller.ResetRewards();
        MoveTo(controller, goal, 6f);

        // The ~7 physics frames between the reset and the terminal pop, drifting 6 -> 5.42.
        for (int frame = 1; frame <= 7; frame++)
        {
            MoveTo(controller, goal, 6f - 0.58f * frame / 7f);
            controller._PhysicsProcess(1.0 / 60.0);
        }
        AssertThat(controller.reward).IsEqual(0f);   // no new-episode shaping leaks backwards

        // Terminal pop: 0 shaping, and primes at 5.42 rather than at the goal.
        controller.EvaluateDecisionRewards();
        AssertThat(controller.reward).IsEqual(0f);

        // First real decision step of the new episode measures from 5.42, not from the goal.
        MoveTo(controller, goal, 5f);
        controller.EvaluateDecisionRewards();
        AssertThat(controller.reward).IsEqualApprox(gamma * -5f - -5.42f, 1e-3f);
    }

    // The terminal decision step deliberately emits 0 rather than adopting the Phi(terminal) = 0
    // convention. That convention would emit F = gamma*0 - Phi(s_last) = +d, which is harmless at
    // the goal (d ~ 0) but at a *timeout* hands the agent +d for having stalled far away -- a
    // weaker rerun of the loitering pathology the per-decision cadence exists to remove. The code
    // cannot tell Won from TimedOut at pop time, so both emit 0.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void TerminalDecisionStepAfterTimeoutFarFromGoal_ContributesZeroNotPlusDistance()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();
        var (controller, term) = BuildController(goal, gamma: 0.99f);

        MoveTo(controller, goal, 16f);
        controller.EvaluateDecisionRewards();
        controller.Reinitialize();

        term.Reset();                            // the round ended; ResetRewards ran
        controller.EvaluateDecisionRewards();

        AssertThat(controller.reward).IsEqual(0f);
    }
}
