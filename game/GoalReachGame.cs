using System.Linq;

namespace MazeBots;

public partial class GoalReachGame : GameRunnerBase
{
    private int aliveCount;

    public override void _Ready()
    {
        base._Ready();
        foreach (Goal goal in GetChildren().OfType<Goal>())
        {
            goal.Winner += player => OnGoalWinner(player, goal.RewardValue);
        }
    }

    public override void Reset()
    {
        base.Reset();
        aliveCount = Players.Count;
        foreach (Player player in Players)
        {
            player.Died += OnPlayerDied;
        }
    }

    private void OnGoalWinner(Player player, float rewardValue)
    {
        if (Result != GameResult.InProgress) return;
        player.AccumulateReward(rewardValue);
        EndRound(GameResult.Won, player);
    }

    private void OnPlayerDied(Player player)
    {
        player.OnGameEnded(GameResult.Died, null);
        aliveCount -= 1;
        if (aliveCount > 0) return;
        EndRound(GameResult.Died, null);
    }
}
