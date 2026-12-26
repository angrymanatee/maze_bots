using Godot;
using System.Linq;

namespace MazeBots;

public partial class DistanceShaping : RewardBase, IRoundBound
{
    // INVARIANT: this must equal the PPO trainer's discount factor (model.gamma). Ng-Harada-
    // Russell policy invariance only holds when F = gamma*Phi' - Phi is evaluated once per MDP
    // transition using the MDP's own gamma; matching gammas is only meaningful because Cadence
    // below puts this term on the agent's decision step rather than the physics frame. Evaluated
    // per physics frame it would leak (1 - gamma)*d once per frame instead of once per decision,
    // paying an action_repeat-times-oversized bonus for sitting far from the goal.
    [Export] public float Gamma = 0.99f;
    [Export] public float Weight = 1.0f;

    /// Pays the exact negative, for the side that wants the runner kept away from the goal.
    [Export] public bool Opposed = false;

    /// Whose distance to the goal counts. Null means this node's own.
    public Node3D Subject { get; private set; }

    public override RewardCadence Cadence => RewardCadence.Decision;

    private Goal goal;
    private float? previousPotential;

    public override void _Ready()
    {
        base._Ready();
        Enabled = RLConfig.GetBool("distance_shaping", "enabled", Enabled);
        Gamma = RLConfig.GetFloat("distance_shaping", "gamma", Gamma);
        Weight = RLConfig.GetFloat("distance_shaping", "weight", Weight);
    }

    // Both sides measure the runner, so with Opposed on one of them their rewards sum to zero.
    public void BindRound(ChaseGame game, Player self, Player opponent) => Subject = game.Runner;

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

        float currentPotential = -(Subject ?? this).GlobalPosition.DistanceTo(goal.GlobalPosition);

        if (previousPotential is null)
        {
            // Priming step: no previous potential to difference against. This is also the
            // terminal/first-post-reset step, since the round-end cascade calls ResetRewards.
            // Emitting 0 there is deliberate, not a missing feature: the Phi(terminal) = 0
            // convention would emit F = gamma*0 - Phi(s_last) = +d, harmless at the goal
            // (d ~ 0) but a large free bonus on a *timeout* far from the goal -- reintroducing
            // the loitering incentive this term's cadence exists to remove. PopReward cannot
            // distinguish GameResult.Won from TimedOut, so both emit 0.
            previousPotential = currentPotential;
            return 0f;
        }

        float contribution = Weight * ShapingDelta(previousPotential.Value, currentPotential, Gamma);
        previousPotential = currentPotential;
        return Opposed ? -contribution : contribution;
    }

    public override void Reset() => previousPotential = null;
}
