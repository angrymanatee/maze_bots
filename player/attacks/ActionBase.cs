using Godot;

namespace MazeBots;

public partial class ActionBase : Node3D
{
    private float CurrentReward;

    [Export] public float ActionReward = 1.0f;

    [Signal] public delegate void RewardEventHandler(float oldReward, float newReward);

    public void AccumAndEmitReward(float addlReward)
    {
        float newReward = CurrentReward + addlReward;
        EmitSignal(SignalName.Reward, CurrentReward, newReward);
        CurrentReward = newReward;
    }

    public virtual void Run() { }

}
