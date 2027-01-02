using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CryptConfigTests
{
    private static readonly RoleStats Brute = new(10.0f, 2.5f, Action.Melee, 4.0f, 0, 1.2f);

    private static readonly CryptConfig Config = new(
        CryptWorld.Rules, Hero: null, Swarmer: null, Shooter: null, Brute, RoundSeconds: 180.0f, HealAmount: 8.0f);

    [TestCase]
    public void Elite_IsWorthItsStrengthInBrutes()
    {
        RoleStats elite = Config.StatsOf(EnemyKind.Elite, 3.0f);

        AssertThat(elite.Health * elite.Damage).IsEqualApprox(3.0f * Brute.Health * Brute.Damage, 1e-3f);
        AssertThat(elite.Speed).IsEqual(Brute.Speed);
        AssertThat(Config.StatsOf(EnemyKind.Elite, 1.0f)).IsEqual(Brute);
    }
}
