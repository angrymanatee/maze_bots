namespace MazeBots;

public interface IReward
{
    // Reward contribution for one step at this term's cadence (see RewardCadence).
    float Evaluate(double delta);
}
