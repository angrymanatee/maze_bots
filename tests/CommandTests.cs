using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CommandTests
{
    [TestCase]
    public void Default_HasZeroDirectionAndNoneAction()
    {
        var cmd = new Command();
        AssertThat(cmd.action).IsEqual(Action.None);
        AssertThat(cmd.direction).IsEqual(Godot.Vector3.Zero);
    }

    [TestCase]
    public void NullDirection_FallsBackToZeroVector()
    {
        var cmd = new Command(direction: null, action: Action.Melee);
        AssertThat(cmd.direction).IsEqual(Godot.Vector3.Zero);
    }

    [TestCase]
    public void ExplicitDirection_IsStored()
    {
        var dir = new Godot.Vector3(1, 0, 0);
        var cmd = new Command(direction: dir, action: Action.Ranged);
        AssertThat(cmd.direction).IsEqual(dir);
        AssertThat(cmd.action).IsEqual(Action.Ranged);
    }
}
