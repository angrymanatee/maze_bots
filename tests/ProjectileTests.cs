using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ProjectileTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_MovesAlongLocalNegativeZ()
    {
        var projectile = AutoFree(new Projectile());
        projectile.Speed = 10.0f;
        projectile._Ready();

        projectile._PhysicsProcess(0.1);

        AssertThat(projectile.Position).IsEqual(new Vector3(0, 0, -1.0f));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_BelowLifetime_DoesNotQueueFree()
    {
        var projectile = AutoFree(new Projectile());
        projectile.Lifetime = 0.1f;
        projectile._Ready();

        projectile._PhysicsProcess(0.05);

        AssertThat(projectile.IsQueuedForDeletion()).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_AliveTimeReachesLifetime_QueuesFree()
    {
        var projectile = AutoFree(new Projectile());
        projectile.Lifetime = 0.1f;
        projectile._Ready();

        projectile._PhysicsProcess(0.06);
        projectile._PhysicsProcess(0.06);

        AssertThat(projectile.IsQueuedForDeletion()).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_Opponent_AppliesDamage_EmitsHitConfirmed_AndQueuesFree()
    {
        var projectile = AutoFree(new Projectile());
        projectile.Damage = 4.0f;
        projectile.Team = Team.B;
        projectile._Ready();

        using var enemyRunner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var enemy = (Player)enemyRunner.Scene();
        float healthBefore = enemy.Health.CurrentHealth;

        bool hitConfirmed = false;
        projectile.HitConfirmed += () => hitConfirmed = true;

        projectile.EmitSignal(Area3D.SignalName.BodyEntered, enemy);

        AssertThat(enemy.Health.CurrentHealth).IsEqual(healthBefore - 4.0f);
        AssertThat(hitConfirmed).IsTrue();
        AssertThat(projectile.IsQueuedForDeletion()).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_Teammate_DoesNotDamageOrQueueFree()
    {
        var projectile = AutoFree(new Projectile());
        projectile.Team = Team.A;
        projectile._Ready();

        using var bystanderRunner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var bystander = (Player)bystanderRunner.Scene();
        float healthBefore = bystander.Health.CurrentHealth;

        bool hitConfirmed = false;
        projectile.HitConfirmed += () => hitConfirmed = true;

        projectile.EmitSignal(Area3D.SignalName.BodyEntered, bystander);

        AssertThat(bystander.Health.CurrentHealth).IsEqual(healthBefore);
        AssertThat(hitConfirmed).IsFalse();
        AssertThat(projectile.IsQueuedForDeletion()).IsFalse();
    }
}
