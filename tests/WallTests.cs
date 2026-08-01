using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class WallTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Size_CanBeSetBeforeReady_NoException()
    {
        // Regression test: Size used to be applied to _collision/_mesh in the
        // setter directly, which threw when the exported property was set
        // during scene deserialization, before _Ready() resolved those nodes.
        var wall = AutoFree(new Wall());
        wall.Size = new Vector3(1, 2, 3);
        AssertThat(wall.Size).IsEqual(new Vector3(1, 2, 3));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Size_DefaultsToConfiguredDefault()
    {
        var wall = AutoFree(new Wall());
        AssertThat(wall.Size).IsEqual(new Vector3(0.5f, 3.0f, 0.5f));
    }
}
