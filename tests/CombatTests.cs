using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

/// Attacks against real bodies and walls, in a running physics world.
[TestSuite]
public class CombatTests
{
    private static readonly Vector3 WallSize = new(4.0f, 3.0f, 0.5f);

    private static StubController Holding(Action action) => new() { Next = new Command(action: action) };

    private static void Fire(Player shooter)
    {
        shooter.RangedAttack.Team = shooter.Team;
        shooter.RangedAttack.Run();
    }

    private static int ShotsInFlight(TestWorld world) =>
        world.Root.GetTree().GetNodesInGroup("projectile").Count(node => !node.IsQueuedForDeletion());

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Projectile_HitsOpponent_ThenIsFreed()
    {
        using var world = new TestWorld();
        Player shooter = world.AddPlayer(new Vector3(0, 0, 4), Team.A);
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);

        Fire(shooter);
        AssertThat(ShotsInFlight(world)).IsEqual(1);
        await world.Seconds(1.0f);

        AssertThat(target.Health.CurrentHealth).IsEqual(9.0f);
        AssertThat(ShotsInFlight(world)).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Projectile_PassesThroughTeammate()
    {
        using var world = new TestWorld();
        Player shooter = world.AddPlayer(new Vector3(0, 0, 4), Team.A);
        Player teammate = world.AddPlayer(new Vector3(0, 0, 2), Team.A);
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);

        Fire(shooter);
        await world.Seconds(1.0f);

        AssertThat(teammate.Health.CurrentHealth).IsEqual(10.0f);
        AssertThat(target.Health.CurrentHealth).IsEqual(9.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Projectile_IsStoppedByWall()
    {
        using var world = new TestWorld();
        world.AddWall(new Vector3(0, 0, 2), WallSize);
        Player shooter = world.AddPlayer(new Vector3(0, 0, 4), Team.A);
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);

        Fire(shooter);
        await world.Seconds(1.0f);

        AssertThat(target.Health.CurrentHealth).IsEqual(10.0f);
        AssertThat(ShotsInFlight(world)).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Shot_FromAgainstAWall_DoesNotAppearBeyondIt()
    {
        using var world = new TestWorld();
        world.AddWall(new Vector3(0, 0, 2), WallSize);
        // Touching the near face at z = 2.25, so the muzzle lies on the far face.
        Player shooter = world.AddPlayer(new Vector3(0, 0, 2.51f), Team.A);
        Player target = world.AddPlayer(new Vector3(0, 0, 0.75f), Team.B);
        await world.Ticks(2);

        Fire(shooter);
        await world.Seconds(1.0f);

        AssertThat(target.Health.CurrentHealth).IsEqual(10.0f);
        AssertThat(shooter.RangedAttack.CurrentAmmo).IsEqual(shooter.RangedAttack.MaxAmmo - 1);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Projectile_EntersTheTreeAtTheMuzzle()
    {
        using var world = new TestWorld();
        Player shooter = world.AddPlayer(new Vector3(3, 0, 4), Team.A);
        Vector3? entered = null;
        world.Root.GetTree().NodeAdded += OnNodeAdded;

        Fire(shooter);
        world.Root.GetTree().NodeAdded -= OnNodeAdded;

        AssertThat(entered.HasValue).IsTrue();
        AssertThat(entered.Value.DistanceTo(shooter.RangedAttack.GlobalPosition)).IsLess(1e-4f);

        void OnNodeAdded(Node node)
        {
            if (node is Projectile projectile)
            {
                entered = projectile.GlobalPosition;
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task CancelledProjectile_DoesNoDamage()
    {
        using var world = new TestWorld();
        Player shooter = world.AddPlayer(new Vector3(0, 0, 4), Team.A);
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);
        Fire(shooter);

        world.Root.GetTree().GetNodesInGroup("projectile").OfType<Projectile>().Single().Cancel();
        await world.Seconds(1.0f);

        AssertThat(target.Health.CurrentHealth).IsEqual(10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Melee_HeldAgainstAStationaryTarget_HitsOncePerSwing()
    {
        using var world = new TestWorld();
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);
        world.AddPlayer(new Vector3(0, 0, 1), Team.A, controller: Holding(Action.Melee));

        // Swings start at 0, 0.5, 1.0 and 1.5 s, give or take a tick each.
        await world.Seconds(1.9f);

        AssertThat(target.Health.CurrentHealth).IsEqual(6.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Melee_TargetLeavingAndReturningInOneSwing_IsHitOnce()
    {
        using var world = new TestWorld();
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);
        Player attacker = world.AddPlayer(new Vector3(0, 0, 1), Team.A);

        var melee = attacker.GetNode<BasicMeleeAttack>("BasicMeleeAttack");
        melee.Team = Team.A;
        int rewards = 0;
        melee.Reward += (_, _) => rewards++;
        melee.Run();
        await world.Ticks(5);
        target.GlobalPosition = new Vector3(3, 0, 0);
        await world.Ticks(5);
        target.GlobalPosition = Vector3.Zero;
        await world.Ticks(5);

        AssertThat(target.Health.CurrentHealth).IsEqual(9.0f);
        AssertThat(rewards).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Melee_IgnoresTeammates()
    {
        using var world = new TestWorld();
        Player teammate = world.AddPlayer(new Vector3(0, 0, 0), Team.A);
        world.AddPlayer(new Vector3(0, 0, 1), Team.A, controller: Holding(Action.Melee));

        await world.Seconds(0.4f);

        AssertThat(teammate.Health.CurrentHealth).IsEqual(10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Melee_ThroughAWall_DoesNothing()
    {
        using var world = new TestWorld();
        world.AddWall(new Vector3(0, 0, 0.5f), new Vector3(4.0f, 3.0f, 0.3f));
        Player target = world.AddPlayer(new Vector3(0, 0, 0), Team.B);
        world.AddPlayer(new Vector3(0, 0, 1), Team.A, controller: Holding(Action.Melee));

        await world.Seconds(0.4f);

        AssertThat(target.Health.CurrentHealth).IsEqual(10.0f);
    }
}
