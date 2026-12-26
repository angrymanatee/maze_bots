using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class PlayerLifecycleTests
{
    private static readonly RoleStats Runner = new(6.0f, 3.0f, Action.Ranged, 2.0f, 4, 0.5f);

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Configure_AppliesStats()
    {
        using var world = new TestWorld();
        Player player = world.AddPlayer(new Vector3(0, 0, 4), Team.A,
            controller: new StubController { Next = new Command(Vector3.Forward) });
        player.Configure(Runner);
        await world.Seconds(1.0f);

        AssertThat(player.Health.CurrentHealth).IsEqual(6.0f);
        AssertThat(player.Health.MaxHealth).IsEqual(6.0f);
        AssertThat(player.RangedAttack.Damage).IsEqual(2.0f);
        AssertThat(player.RangedAttack.CurrentAmmo).IsEqual(4);
        AssertThat(player.GlobalPosition.Z).IsEqualApprox(1.0f, 0.15f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Configure_DisallowsTheOtherAttack()
    {
        using var world = new TestWorld();
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);
        Player player = world.AddPlayer(new Vector3(0, 0, 1), Team.A,
            controller: new StubController { Next = new Command(action: Action.Melee) });
        player.Configure(Runner);
        await world.Ticks(10);

        AssertThat(target.Health.CurrentHealth).IsEqual(10.0f);
        AssertThat(player.CooldownFraction).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Fractions_ReportHealthAmmoAndCooldown()
    {
        using var world = new TestWorld();
        var controller = new StubController();
        Player player = world.AddPlayer(new Vector3(0, 0, 4), Team.A, controller: controller);
        player.Configure(Runner);
        player.Hit(1.5f);
        controller.Next = new Command(action: Action.Ranged);
        await world.Ticks(2);

        AssertThat(player.HealthFraction).IsEqualApprox(0.75f, 1e-5f);
        AssertThat(player.AmmoFraction).IsEqualApprox(0.75f, 1e-5f);
        AssertThat(player.CooldownFraction).IsBetween(0.9f, 1.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Death_EmitsDied_ButDoesNotEndTheControllersGame()
    {
        using var world = new TestWorld();
        var controller = new RecordingController();
        Player player = world.AddPlayer(Vector3.Zero, Team.B, controller: controller);
        int deaths = 0;
        player.Died += _ => deaths++;

        player.Hit(100.0f);

        AssertThat(deaths).IsEqual(1);
        AssertThat(player.Alive).IsFalse();
        AssertThat(controller.GamesEnded).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task DeadPlayer_IsInert()
    {
        using var world = new TestWorld();
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);
        var controller = new StubController { Next = new Command(Vector3.Right, Action.Melee, 1.0f) };
        Player player = world.AddPlayer(new Vector3(0, 0, 1), Team.A, controller: controller);
        await world.Ticks(1);
        float healthAtDeath = target.Health.CurrentHealth;

        player.Hit(100.0f);
        Vector3 position = player.GlobalPosition;
        await world.Seconds(0.6f);

        AssertThat(player.Visible).IsFalse();
        AssertThat(player.CollisionLayer).IsEqual(0u);
        AssertThat(player.CollisionMask).IsEqual(0u);
        AssertThat(player.GlobalPosition).IsEqual(position);
        AssertThat(player.Velocity).IsEqual(Vector3.Zero);
        AssertThat(player.Hit(1.0f)).IsFalse();
        AssertThat(target.Health.CurrentHealth).IsEqual(healthAtDeath);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Revive_RestoresEverything()
    {
        using var world = new TestWorld();
        var controller = new StubController { Next = new Command(action: Action.Ranged) };
        Player player = world.AddPlayer(new Vector3(0, 0, 4), Team.A, controller: controller);
        player.Configure(Runner);
        await world.Ticks(2);
        controller.Next = new Command();
        uint layer = player.CollisionLayer, mask = player.CollisionMask;
        int deaths = 0;
        player.Died += _ => deaths++;
        player.Hit(100.0f);

        player.Revive(new Vector3(2, 0, -3), 1.0f);

        AssertThat(player.Alive).IsTrue();
        AssertThat(player.Visible).IsTrue();
        AssertThat(player.GlobalPosition).IsEqual(new Vector3(2, 0, -3));
        AssertThat(player.GlobalRotation.Y).IsEqualApprox(1.0f, 1e-4f);
        AssertThat(player.CollisionLayer).IsEqual(layer);
        AssertThat(player.CollisionMask).IsEqual(mask);
        AssertThat(player.HealthFraction).IsEqual(1.0f);
        AssertThat(player.AmmoFraction).IsEqual(1.0f);
        AssertThat(player.CooldownFraction).IsEqual(0.0f);

        player.Hit(100.0f);
        AssertThat(deaths).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task LivingPlayers_BlockEachOther()
    {
        using var world = new TestWorld();
        Player first = world.AddPlayer(new Vector3(0, 0, 2), Team.A,
            controller: new StubController { Next = new Command(Vector3.Forward) });
        Player second = world.AddPlayer(new Vector3(0, 0, -2), Team.B,
            controller: new StubController { Next = new Command(Vector3.Back) });

        await world.Seconds(1.5f);

        AssertThat(first.GlobalPosition.DistanceTo(second.GlobalPosition)).IsGreaterEqual(0.45f);
        AssertThat(first.GlobalPosition.Z).IsGreater(second.GlobalPosition.Z);
    }
}

public partial class RecordingController : StubController
{
    public int GamesEnded;

    public override void OnGameEnded(GameResult result, Player winner) => GamesEnded++;
}
