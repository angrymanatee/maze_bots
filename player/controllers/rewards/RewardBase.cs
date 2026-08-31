using Godot;

namespace MazeBots;

// How often a reward term is evaluated. One agent decision step spans `action_repeat`
// physics frames (8, see addons/godot_rl_agents/sync.gd), so the two cadences differ by
// that factor. Time-integrated costs are PhysicsFrame; potential-based shaping is
// Decision, because Ng-Harada-Russell policy invariance only holds when F is evaluated
// once per MDP transition.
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
