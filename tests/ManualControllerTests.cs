using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ManualControllerTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCommand_NoInput_ReturnsNoneActionAndZeroDirection()
    {
        var controller = AutoFree(new ManualController());
        var cmd = controller.GetCommand();
        AssertThat(cmd.action).IsEqual(Action.None);
        AssertThat(cmd.direction).IsEqual(Vector3.Zero);
    }
}
