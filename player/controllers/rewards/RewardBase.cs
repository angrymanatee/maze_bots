using Godot;

namespace MazeBots;

public partial class RewardBase : Node3D, IReward, IResettable
{
    [Export] public bool Enabled = true;

    public virtual float Evaluate(double delta) => 0f;

    public virtual void Reset() { }
}
