using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

/// Runs the real Crypt map. Nobody touches the keyboard, so the manual hero stands still.
[TestSuite]
public class CryptGameTests
{
    private static CryptGame StartLevel(TestWorld world, int seed = 1)
    {
        var game = world.Root.GetNode<CryptGame>("CryptGame");
        CryptLevel level = CryptWorld.Generate(CryptWorld.Knobs, seed);
        game.Begin(level, CryptPlacement.Sample(level, 0));
        return game;
    }

    private static void MoveHero(CryptGame game, Vector2 position) =>
        game.Hero.GlobalPosition = new Vector3(position.X, 0.0f, position.Y);

    private static Player Elite(CryptGame game) =>
        game.Enemies.Last(enemy => enemy.Health.MaxHealth > game.Config.Brute.Health);

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task OnlyTheHerosRoomIsAwake()
    {
        using var world = new TestWorld("res://maps/Crypt.tscn");
        CryptGame game = StartLevel(world);
        AssertThat(game.Enemies.All(enemy => enemy.Asleep)).IsTrue();

        CryptRoom room = game.Level.Rooms[game.Level.EliteRoom];
        MoveHero(game, game.Level.Exit);
        await world.Ticks(2);

        AssertThat(game.Enemies.Count(enemy => !enemy.Asleep)).IsEqual(room.Enemies.Length);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task LeavingARoom_SendsItsEnemiesHomeAtFullHealth()
    {
        using var world = new TestWorld("res://maps/Crypt.tscn");
        CryptGame game = StartLevel(world);
        Player elite = Elite(game);
        Vector3 home = elite.GlobalPosition;
        MoveHero(game, game.Level.Exit);
        await world.Ticks(30);
        elite.Hit(1.0f);

        MoveHero(game, game.Level.Rooms[CryptLevel.StartRoom].Floor.GetCenter());
        await world.Ticks(2);

        AssertThat(elite.Asleep).IsTrue();
        AssertThat(elite.Hit(1.0f)).IsFalse();
        AssertThat(elite.HealthFraction).IsEqual(1.0f);
        AssertThat(elite.GlobalPosition.DistanceTo(home)).IsLess(0.1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Exit_WinsOnlyOnceTheEliteIsDead()
    {
        using var world = new TestWorld("res://maps/Crypt.tscn");
        CryptGame game = StartLevel(world);
        GameResult? result = null;
        game.GameEnded += (ended, _) => result ??= ended;
        MoveHero(game, game.Level.Exit);
        await world.Ticks(2);
        AssertThat(result.HasValue).IsFalse();

        Elite(game).Hit(1000.0f);
        await world.Ticks(2);

        AssertThat(result).IsEqual(GameResult.Won);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Healing_IsLeftAloneAtFullHealth()
    {
        using var world = new TestWorld("res://maps/Crypt.tscn");
        CryptGame game = StartLevel(world);
        foreach (Player enemy in game.Enemies)
        {
            enemy.Asleep = false;
            if (enemy != Elite(game))
            {
                enemy.Hit(1000.0f);
            }
        }
        MoveHero(game, game.Level.Rooms.First(room => room.Healing.Length > 0).Healing[0]);
        await world.Ticks(2);

        game.Hero.Hit(9.0f);
        await world.Ticks(2);

        AssertThat(game.Hero.Health.CurrentHealth).IsEqual(game.Config.Hero.Health - 9.0f + game.Config.HealAmount);
    }
}
