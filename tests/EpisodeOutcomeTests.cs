using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class EpisodeOutcomeTests
{
    [TestCase]
    public void TimedOut_IsATimeLimit()
    {
        AssertThat(EpisodeOutcome.IsTimeLimit(GameResult.TimedOut)).IsTrue();
    }

    [TestCase]
    public void WonAndDied_AreNotTimeLimits()
    {
        AssertThat(EpisodeOutcome.IsTimeLimit(GameResult.Won)).IsFalse();
        AssertThat(EpisodeOutcome.IsTimeLimit(GameResult.Died)).IsFalse();
    }

    [TestCase]
    public void IsTimeLimit_ChaseTimeoutIsARealEnding()
    {
        AssertThat(EpisodeOutcome.IsTimeLimit(GameResult.Defended)).IsFalse();
    }
}
