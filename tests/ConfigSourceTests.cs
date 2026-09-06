using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ConfigSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MissingFile_ReturnsDefaults()
    {
        var config = new ConfigSource("res://configs/does_not_exist.cfg", "--nothing=");

        AssertThat(config.GetBool("a", "b", true)).IsTrue();
        AssertThat(config.GetInt("a", "b", 7)).IsEqual(7);
        AssertThat(config.GetFloat("a", "b", 1.5f)).IsEqualApprox(1.5f, 1e-6f);
        AssertThat(config.HasSection("a")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ExistingFile_ReadsValuesAndAabb()
    {
        var config = new ConfigSource("res://configs/rl_config.cfg", "--rl-config=");

        AssertThat(config.HasSection("ray_fan_sensor")).IsTrue();
        AssertThat(config.GetInt("ray_fan_sensor", "num_rays", 0)).IsEqual(16);
        // Absent key of a present section still falls back.
        var fallback = new Aabb(new Vector3(-1, 0, -1), new Vector3(2, 0, 2));
        AssertThat(config.GetAabb("ray_fan_sensor", "no_such_area", fallback)).IsEqual(fallback);
    }
}
