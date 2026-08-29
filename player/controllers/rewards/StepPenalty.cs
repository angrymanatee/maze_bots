using Godot;

namespace MazeBots;

public partial class StepPenalty : RewardBase
{
    [Export] public float Penalty = 0.01f;

    public override void _Ready()
    {
        base._Ready();
        Enabled = RLConfig.GetBool("step_penalty", "enabled", Enabled);
        Penalty = RLConfig.GetFloat("step_penalty", "penalty", Penalty);
    }

    public override float Evaluate(double delta) => -Penalty;
}
