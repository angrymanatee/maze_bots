using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class PlayerTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GetCooldown_Melee_ReturnsMeleeCooldown()
    {
        var player = AutoFree(new Player());
        player.MeleeCooldown = 1.5f;
        AssertThat(player.GetCooldown(Action.Melee)).IsEqual(1.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GetCooldown_Ranged_ReturnsRangedCooldown()
    {
        var player = AutoFree(new Player());
        player.RangedCooldown = 2.0f;
        AssertThat(player.GetCooldown(Action.Ranged)).IsEqual(2.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GetCooldown_ActionNone_ReturnsZero()
    {
        var player = AutoFree(new Player());
        player.MeleeCooldown = 99f;
        player.RangedCooldown = 99f;
        AssertThat(player.GetCooldown(Action.None)).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GetCooldown_Defaults_ReturnConfiguredExportValues()
    {
        var player = AutoFree(new Player());
        AssertThat(player.GetCooldown(Action.Melee)).IsEqual(0.5f);
        AssertThat(player.GetCooldown(Action.Ranged)).IsEqual(0.5f);
    }

    [TestCase]
    public void Team_None_IsTheDefaultEnumValue()
    {
        AssertThat(default(Team)).IsEqual(Team.None);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Health_ExposesTheSameInstanceAsTheHealthChildNode()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.Health).IsEqual(player.GetNode<Health>("Health"));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RangedAttack_ExposesTheSameInstanceAsTheChildNode()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.RangedAttack).IsEqual(player.GetNode<BasicRangedAttack>("BasicRangedAttack"));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AccumulateReward_ForwardsToOwnController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = player.GetNode<ControllerBase>("Controller");

        player.AccumulateReward(3.0f);

        AssertThat(controller.reward).IsEqual(3.0f);
    }
}
