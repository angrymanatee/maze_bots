using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class ControllerBase : Node3D
{
    [Export] public float reward;

    private List<RewardBase> rewardTerms = new();

    public override void _Ready()
    {
        base._Ready();
        Reinitialize();
        rewardTerms = GetChildren().OfType<RewardBase>().ToList();
    }

    public override void _PhysicsProcess(double delta)
    {
        float total = 0f;
        foreach (RewardBase term in rewardTerms)
        {
            if (term.Enabled)
            {
                total += term.Evaluate(delta);
            }
        }
        if (total != 0f)
        {
            AccumulateReward(total);
        }
    }

    public void ResetRewards()
    {
        foreach (RewardBase term in rewardTerms)
        {
            term.Reset();
        }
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

    // Normalised turn rate in [-1, 1], scaled by Player.MaxTurnRate. Heading is a
    // separate actuator from movement: deriving it from the movement direction makes
    // it an integrator of the action's own bearing under body-frame actions.
    public float turn = 0.0f;

    public Command(Vector3? direction = null, Action action = Action.None, float turn = 0.0f)
    {
        this.direction = direction ?? Vector3.Zero;
        this.action = action;
        this.turn = turn;
    }
}
