using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class ControllerBase : Node3D
{
    [Export] public float reward;

    private List<RewardBase> physicsFrameTerms = new();
    private List<RewardBase> decisionTerms = new();

    public override void _Ready()
    {
        base._Ready();
        Reinitialize();
        List<RewardBase> terms = GetChildren().OfType<RewardBase>().ToList();
        physicsFrameTerms = terms.Where(term => term.Cadence == RewardCadence.PhysicsFrame).ToList();
        decisionTerms = terms.Where(term => term.Cadence == RewardCadence.Decision).ToList();
    }

    public override void _PhysicsProcess(double delta) => Evaluate(physicsFrameTerms, delta);

    // Driven by RLController.PopReward, which sync.gd reaches exactly once per agent decision
    // step. Keeping these terms off _PhysicsProcess is what makes potential-based shaping
    // policy-invariant: F = gamma*Phi' - Phi has to be evaluated once per MDP transition with
    // the MDP's own gamma, and one transition is action_repeat physics frames.
    public void EvaluateDecisionRewards() => Evaluate(decisionTerms, 0.0);

    public void ResetRewards()
    {
        foreach (RewardBase term in physicsFrameTerms.Concat(decisionTerms))
        {
            term.Reset();
        }
    }

    private void Evaluate(List<RewardBase> terms, double delta)
    {
        float total = 0f;
        foreach (RewardBase term in terms)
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
