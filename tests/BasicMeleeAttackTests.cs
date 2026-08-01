using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class BasicMeleeAttackTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Run_StartsDurationTimer_AndShowsTheHitbox()
    {
        using var runner = ISceneRunner.Load("res://player/attacks/BasicMeleeAttack.tscn", true, false);
        var attack = (BasicMeleeAttack)runner.Scene();
        var area = attack.GetNode<Area3D>("Area3D");
        var durationTimer = attack.GetNode<Timer>("DurationTimer");

        attack.Run();

        AssertThat(area.Monitoring).IsTrue();
        AssertThat(area.Visible).IsTrue();
        AssertThat(durationTimer.IsStopped()).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Run_WhileDurationTimerRunning_IsIgnored()
    {
        using var runner = ISceneRunner.Load("res://player/attacks/BasicMeleeAttack.tscn", true, false);
        var attack = (BasicMeleeAttack)runner.Scene();
        var durationTimer = attack.GetNode<Timer>("DurationTimer");

        attack.Run();
        double timeLeftAfterFirstRun = durationTimer.TimeLeft;
        attack.Run();

        AssertThat(durationTimer.TimeLeft).IsEqual(timeLeftAfterFirstRun);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task DurationTimerTimeout_HidesTheHitbox_AndStopsMonitoring()
    {
        using var runner = ISceneRunner.Load("res://player/attacks/BasicMeleeAttack.tscn", true, false);
        var attack = (BasicMeleeAttack)runner.Scene();
        var area = attack.GetNode<Area3D>("Area3D");
        attack.Duration = 0.05f;

        attack.Run();
        await runner.SimulateFrames(10, 20);

        AssertThat(area.Monitoring).IsFalse();
        AssertThat(area.Visible).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AreaBodyEntered_EnemyBody_AppliesDamage_AndEmitsReward()
    {
        using var runner = ISceneRunner.Load("res://player/attacks/BasicMeleeAttack.tscn", true, false);
        var attack = (BasicMeleeAttack)runner.Scene();
        var area = attack.GetNode<Area3D>("Area3D");
        attack.Damage = 3.0f;

        using var enemyRunner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var enemy = (Player)enemyRunner.Scene();
        enemy.AddToGroup("Enemy");
        float healthBefore = enemy.Health.CurrentHealth;

        float capturedNewReward = -1f;
        attack.Reward += (oldReward, newReward) => capturedNewReward = newReward;

        area.EmitSignal(Area3D.SignalName.BodyEntered, enemy);

        AssertThat(enemy.Health.CurrentHealth).IsEqual(healthBefore - 3.0f);
        AssertThat(capturedNewReward).IsEqual(attack.ActionReward);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AreaBodyEntered_NonEnemyBody_DoesNotDamageOrReward()
    {
        using var runner = ISceneRunner.Load("res://player/attacks/BasicMeleeAttack.tscn", true, false);
        var attack = (BasicMeleeAttack)runner.Scene();
        var area = attack.GetNode<Area3D>("Area3D");

        using var bystanderRunner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var bystander = (Player)bystanderRunner.Scene();
        float healthBefore = bystander.Health.CurrentHealth;

        bool rewardFired = false;
        attack.Reward += (oldReward, newReward) => rewardFired = true;

        area.EmitSignal(Area3D.SignalName.BodyEntered, bystander);

        AssertThat(bystander.Health.CurrentHealth).IsEqual(healthBefore);
        AssertThat(rewardFired).IsFalse();
    }
}
