using Godot;

namespace MazeBots;

// How often a reward term is evaluated. One agent decision step spans `action_repeat`
// physics frames (8, see addons/godot_rl_agents/sync.gd), so the two cadences differ by
// that factor.
//
// Anything time-dependent belongs on Decision. PhysicsFrame makes a term's effective size
// depend on action_repeat and the frame rate, and bills frames that belong to no decision
// (startup, the Sync handshake, the reset cascade) to whichever decision comes next. Both
// existing terms were caught by this: potential-based shaping additionally requires it,
// since Ng-Harada-Russell policy invariance only holds when F is evaluated once per MDP
// transition. PhysicsFrame remains only for genuinely per-frame physical quantities.
public enum RewardCadence
{
    PhysicsFrame,
    Decision,
}

public partial class RewardBase : Node3D, IReward, IResettable
{
    [Export] public bool Enabled = true;

    public virtual RewardCadence Cadence => RewardCadence.PhysicsFrame;

    public virtual float Evaluate(double delta) => 0f;

    public virtual void Reset() { }
}
