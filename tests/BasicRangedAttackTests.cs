using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class BasicRangedAttackTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_EmitsAmmoChanged_WithFullAmmo()
    {
        var attack = AutoFree(new BasicRangedAttack());
        attack.MaxAmmo = 3;

        int capturedCurrent = -1, capturedMax = -1;
        attack.AmmoChanged += (current, max) =>
        {
            capturedCurrent = current;
            capturedMax = max;
        };

        attack._Ready();

        AssertThat(attack.CurrentAmmo).IsEqual(3);
        AssertThat(capturedCurrent).IsEqual(3);
        AssertThat(capturedMax).IsEqual(3);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Run_DecrementsAmmo_AndEmitsAmmoChanged()
    {
        // Run() spawns a projectile via GetTree().CurrentScene, so the attack
        // node needs a live scene tree with CurrentScene set -- loading by
        // resource path (rather than an already-instantiated node) is what
        // makes ISceneRunner set the loaded scene as SceneTree.CurrentScene.
        using var runner = ISceneRunner.Load("res://player/attacks/BasicRangedAttack.tscn", true, false);
        var attack = (BasicRangedAttack)runner.Scene();
        attack.GetTree().CurrentScene = attack;

        int capturedCurrent = -1, capturedMax = -1;
        attack.AmmoChanged += (current, max) =>
        {
            capturedCurrent = current;
            capturedMax = max;
        };

        attack.Run();

        AssertThat(attack.CurrentAmmo).IsEqual(attack.MaxAmmo - 1);
        AssertThat(capturedCurrent).IsEqual(attack.MaxAmmo - 1);
        AssertThat(capturedMax).IsEqual(attack.MaxAmmo);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Run_WithNoAmmoRemaining_DoesNotEmitAmmoChanged()
    {
        using var runner = ISceneRunner.Load("res://player/attacks/BasicRangedAttack.tscn", true, false);
        var attack = (BasicRangedAttack)runner.Scene();
        attack.GetTree().CurrentScene = attack;

        for (int i = 0; i < attack.MaxAmmo; i++)
        {
            attack.Run();
        }

        int emitCount = 0;
        attack.AmmoChanged += (current, max) => emitCount++;

        attack.Run();

        AssertThat(attack.CurrentAmmo).IsEqual(0);
        AssertThat(emitCount).IsEqual(0);
    }
}
