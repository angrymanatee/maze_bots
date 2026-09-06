using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class LayoutSpecTests
{
    private static LayoutSpec Defaults() => new()
    {
        SpawnArea = new Aabb(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f)),
        GoalArea = new Aabb(new Vector3(-4.25f, 0, -9.25f), new Vector3(8.5f, 0, 18.5f)),
        TrapArea = new Aabb(new Vector3(-3.75f, 0, -8.75f), new Vector3(7.5f, 0, 17.5f)),
        MinSpawnGoalDistance = 6.0f,
        TrapHalfExtent = 1.0f,
        TrapOnPathProbability = 0.5f,
        RandomizeSpawnPosition = true,
        RandomizeSpawnFacing = true,
        RandomizeGoal = true,
        RandomizeTrap = true,
        MaxSampleAttempts = 100,
    };

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void FromConfig_MissingFile_ReturnsDefaultsUnchanged()
    {
        var config = new ConfigSource("res://configs/does_not_exist.cfg", "--nothing=");
        LayoutSpec result = LayoutSpec.FromConfig(config, Defaults());

        AssertThat(result.MinSpawnGoalDistance).IsEqualApprox(6.0f, 1e-6f);
        AssertThat(result.MaxSampleAttempts).IsEqual(100);
        AssertThat(result.RandomizeGoal).IsTrue();
        AssertThat(result.SpawnArea).IsEqual(Defaults().SpawnArea);
    }
}
