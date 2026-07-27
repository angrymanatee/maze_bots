using Godot;
using System.Linq;

namespace MazeBots;

public partial class GoalReachGame : GameRunnerBase
{
    private int aliveCount;

    public override void _Ready()
    {
        base._Ready();
        Reset();
    }

    public override void Reset()
    {
        base.Reset();
        aliveCount = Players.Count;
        foreach (Player player in Players)
        {
            player.Died += OnPlayerDied;
        }

        foreach (Goal goal in GetChildren().OfType<Goal>())
        {
            goal.Winner += (Player player) => OnGoalWinner(player, goal.RewardValue);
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
        aliveCount -= 1;
        if (aliveCount > 0) return;
        EndRound(GameResult.Died, null);
    }
}
