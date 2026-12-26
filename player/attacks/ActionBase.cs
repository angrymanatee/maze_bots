using Godot;

namespace MazeBots;

public partial class ActionBase : Node3D
{
    private float CurrentReward;

    [Export] public float ActionReward = 1.0f;

    /// Whose side this attack is on. Player sets it before every Run().
    public Team Team = Team.None;

    [Signal] public delegate void RewardEventHandler(float oldReward, float newReward);

    public void AccumAndEmitReward(float addlReward)
    {
        float newReward = CurrentReward + addlReward;
        EmitSignal(SignalName.Reward, CurrentReward, newReward);
        CurrentReward = newReward;
    }

    public virtual void Run() { }

    /// The node's position at this attack's height, for wall checks between two bodies.
    protected Vector3 AtAttackHeight(Node3D node) =>
        new(node.GlobalPosition.X, GlobalPosition.Y, node.GlobalPosition.Z);

}
