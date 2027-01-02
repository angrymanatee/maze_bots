using System;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CryptRulesTests
{
    /// Keeps the numbers the plain tests use the same as the ones the game runs on.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ShippedFile_MatchesTheTestRules()
    {
        CryptRules rules = CryptRules.Load(new ConfigSource("res://configs/crypt.cfg", "--unused="));

        AssertThat(rules).IsEqual(CryptWorld.Rules);
    }

    [TestCase("cost", "swarmer", 0.0f)]
    [TestCase("cost", "brute", 2.5f)]
    [TestCase("rooms", "min", 1.0f)]
    [TestCase("rooms", "min", 11.0f)]
    [TestCase("cover_per_room", "max", 5.0f)]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void UnusableValue_Throws(string section, string key, float value)
    {
        const string path = "user://crypt_rules_test.cfg";
        var file = new ConfigFile();
        file.Load("res://configs/crypt.cfg");
        file.SetValue(section, key, value);
        file.Save(path);

        AssertThrown(() => CryptRules.Load(new ConfigSource(path, "--unused=")))
            .IsInstanceOf<InvalidOperationException>();
    }
}
