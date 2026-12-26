namespace MazeBots;

/// Classifies how a round ended for RL. A time limit cuts an episode short without the
/// environment having reached a terminal state, so a learner must bootstrap from the last
/// observation there; winning and dying are real terminals.
public static class EpisodeOutcome
{
    public static bool IsTimeLimit(GameResult result) => result == GameResult.TimedOut;
}
