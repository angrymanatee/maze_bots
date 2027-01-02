using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CryptRunStatsTests
{
    private static CryptRunStats TwoRooms() => new(roomCount: 2, heroHealth: 20.0f, secondsPerTick: 1.0f / 60.0f);

    [TestCase]
    public void Damage_GoesToTheRoomItHappenedIn()
    {
        CryptRunStats stats = TwoRooms();
        stats.HealthChanged(0, 17.0f);
        stats.HealthChanged(1, 12.0f);

        AssertThat(stats.Rooms[0].DamageTaken).IsEqual(3.0f);
        AssertThat(stats.Rooms[1].DamageTaken).IsEqual(5.0f);
        AssertThat(stats.DamageTaken).IsEqual(8.0f);
    }

    [TestCase]
    public void Healing_IsNotNegativeDamage()
    {
        CryptRunStats stats = TwoRooms();
        stats.HealthChanged(0, 10.0f);
        stats.HealthChanged(0, 18.0f);
        stats.HealthChanged(0, 16.0f);

        AssertThat(stats.DamageTaken).IsEqual(12.0f);
        AssertThat(stats.LowestHealth).IsEqual(10.0f);
    }

    [TestCase]
    public void Overkill_IsNotCounted()
    {
        CryptRunStats stats = TwoRooms();
        stats.HealthChanged(0, -5.0f);

        AssertThat(stats.DamageTaken).IsEqual(20.0f);
        AssertThat(stats.LowestHealth).IsEqual(0.0f);
    }

    [TestCase]
    public void Seconds_AreSplitByRoom()
    {
        CryptRunStats stats = TwoRooms();
        for (int tick = 0; tick < 90; tick++)
        {
            stats.Tick(tick < 60 ? 0 : 1);
        }

        AssertThat(stats.Rooms[0].Seconds).IsEqualApprox(1.0f, 1e-5f);
        AssertThat(stats.Rooms[1].Seconds).IsEqualApprox(0.5f, 1e-5f);
        AssertThat(stats.Seconds).IsEqualApprox(1.5f, 1e-5f);
    }
}
