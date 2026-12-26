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
}
