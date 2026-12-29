using System;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ChaseConfigTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ShippedFile_HasTheDesignNumbers()
    {
        ChaseConfig config = ChaseConfig.Load(new ConfigSource("res://configs/chase.cfg", "--unused="));

        AssertThat(config.Runner).IsEqual(new RoleStats(10.0f, 5.0f, Action.Ranged, 2.0f, 8, 0.5f));
        AssertThat(config.Defender).IsEqual(new RoleStats(10.0f, 5.0f, Action.Melee, 4.0f, 0, 0.5f));
        AssertThat(config.RoundSeconds).IsEqual(30.0f);
        AssertThat(config.RespawnSeconds).IsEqual(3.0f);
        AssertThat(config.RespawnMinGoalDistance).IsEqual(4.0f);
        AssertThat(config.RespawnMinRunnerDistance).IsEqual(5.0f);
        AssertThat(config.WinReward).IsEqual(10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MissingKey_ThrowsNamingIt()
    {
        // A real file with none of the chase sections.
        var source = new ConfigSource("res://configs/layout_default.cfg", "--unused=");

        AssertThrown(() => ChaseConfig.Load(source))
            .IsInstanceOf<InvalidOperationException>()
            .HasMessage("res://configs/layout_default.cfg has no [runner] health");
    }

    // Godot's timers ignore a zero wait and keep their previous one, so 0 would play as 1 s.
    [TestCase("respawn", "seconds")]
    [TestCase("round", "seconds")]
    [TestCase("runner", "health")]
    [TestCase("runner", "speed")]
    [TestCase("defender", "cooldown")]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ZeroOrLess_Throws(string section, string key)
    {
        const string path = "user://chase_config_test.cfg";
        var file = new ConfigFile();
        file.Load("res://configs/chase.cfg");
        file.SetValue(section, key, 0.0f);
        file.Save(path);

        AssertThrown(() => ChaseConfig.Load(new ConfigSource(path, "--unused=")))
            .IsInstanceOf<InvalidOperationException>()
            .HasMessage($"{path}: [{section}] {key} must be more than 0");
        DirAccess.RemoveAbsolute(path);
    }
}
