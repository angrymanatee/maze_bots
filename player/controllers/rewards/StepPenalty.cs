using Godot;

namespace MazeBots;

public partial class StepPenalty : RewardBase
{
    [Export] public float Penalty = 0.01f;

    public override float Evaluate(double delta) => -Penalty;
}
