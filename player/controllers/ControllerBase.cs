using Godot;

namespace MazeBots;

public partial class ControllerBase : Node3D
{
    [Export] public float reward;

    public override void _Ready()
    {
        base._Ready();
        Reinitialize();
    }

    public virtual Command GetCommand() => new Command();

    public void Reinitialize()
    {
        reward = 0.0f;
    }

    public void AccumulateReward(float oldReward, float newReward)
    {
        reward += newReward - oldReward;
    }

    public void AccumulateReward(float delta) => AccumulateReward(reward, reward + delta);

    public virtual void OnGameEnded(GameResult result, Player winner) { }
}

public enum Action
{
    None,
    Melee,
    Ranged,
}

public struct Command
{

    public Vector3 direction;
    public Action action = Action.None;

    public Command(Vector3? direction = null, Action action = Action.None)
    {
        this.direction = direction ?? Vector3.Zero;
        this.action = action;
    }

}
