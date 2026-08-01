namespace MazeBots;

public interface IReward
{
    // Reward contribution for this physics step.
    float Evaluate(double delta);
}
