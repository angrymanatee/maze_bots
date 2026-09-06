using Godot;

namespace MazeBots;

public partial class StepPenalty : RewardBase
{
    [Export] public float Penalty = 0.01f;

    // Decision, not PhysicsFrame: the MDP's step is the agent's decision, so a per-frame
    // penalty is really a *time* penalty. On PhysicsFrame its effective size was
    // Penalty * action_repeat, it rescaled silently with action_repeat/speedup, and every
    // frame outside a decision -- process startup, the Sync handshake, the reset cascade --
    // was billed to whichever decision came next. That charged 175 frames (-1.750) to step 0
    // of the first episode against a normal step's +0.69.
    public override RewardCadence Cadence => RewardCadence.Decision;

    public override void _Ready()
    {
        base._Ready();
        Enabled = RLConfig.GetBool("step_penalty", "enabled", Enabled);
        Penalty = RLConfig.GetFloat("step_penalty", "penalty", Penalty);
    }

    public override float Evaluate(double delta) => -Penalty;
}
