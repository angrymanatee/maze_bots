using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class HitsTests
{
    [TestCase(Team.A, Team.B, true)]
    [TestCase(Team.B, Team.A, true)]
    [TestCase(Team.A, Team.A, false)]
    [TestCase(Team.A, Team.NEUTRAL, false)]
    [TestCase(Team.None, Team.B, false)]
    public void AreOpponents_OnlyAcrossPlayingTeams(Team attacker, Team target, bool expected)
    {
        AssertThat(Hits.AreOpponents(attacker, target)).IsEqual(expected);
    }
}
