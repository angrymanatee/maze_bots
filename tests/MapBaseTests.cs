using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class MapBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RandomizeLayoutDisabled_KeepsSceneAuthoredPositions()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var map = (MapBase)runner.Scene();
        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        var spawn = game.GetChildren().OfType<SpawnMarker>().First();

        AssertThat(map.RandomizeLayout).IsFalse();
        AssertThat(spawn.GlobalPosition.Z).IsEqualApprox(6.0f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MismatchedLayoutConfigMap_DisablesRandomization()
    {
        // GoStraight loaded while the layout config declares GoStraightTrap: the ranges were
        // authored for different geometry, so randomization must switch itself off rather
        // than sample spawns against the wrong walls. layout_GoStraightTrap.cfg is enabled,
        // so without the mismatch guard this would come out RandomizeLayout == true.
        MapBase.LayoutConfigSourceOverride =
            new ConfigSource("res://configs/layout_GoStraightTrap.cfg", "--layout-config=");
        try
        {
            using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
            var map = (MapBase)runner.Scene();

            AssertThat(map.RandomizeLayout).IsFalse();
        }
        finally
        {
            MapBase.LayoutConfigSourceOverride = null;
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MatchedLayoutConfigMap_KeepsRandomizationEnabled()
    {
        // Same enabled config, but loaded on the map it declares: the guard must not
        // disable randomization just because a config with a `map` key is present.
        MapBase.LayoutConfigSourceOverride =
            new ConfigSource("res://configs/layout_GoStraightTrap.cfg", "--layout-config=");
        try
        {
            using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
            var map = (MapBase)runner.Scene();

            AssertThat(map.RandomizeLayout).IsTrue();
        }
        finally
        {
            MapBase.LayoutConfigSourceOverride = null;
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RandomizeLayoutEnabled_MovesSpawnAndPlayerTogether()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var map = (MapBase)runner.Scene();
        map.RandomizeLayout = true;
        map.Reset();

        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        var spawn = game.GetChildren().OfType<SpawnMarker>().First();
        // Last(), not First(): the outgoing player from the implicit _Ready() reset is
        // QueueFree()'d, which defers removal to end-of-frame, so it is still among
        // GetChildren() here. The freshly spawned player is appended after it. Same
        // reasoning as GameRunnerBaseTests.Reset_PlacesPlayerBeforeAttachingController.
        var player = game.GetChildren().OfType<Player>().Last();

        AssertThat(spawn.GlobalPosition).IsNotEqual(new Vector3(0, 0, 6));
        // The player must land on the NEW spawn, proving layout ran before Game.Reset().
        AssertThat(player.GlobalPosition.X).IsEqualApprox(spawn.GlobalPosition.X, 1e-4f);
        AssertThat(player.GlobalPosition.Z).IsEqualApprox(spawn.GlobalPosition.Z, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EveryReset_GivesTheGameANewEpisodeSeed()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var map = (MapBase)runner.Scene();
        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        int first = game.EpisodeSeed;
        map.Reset();

        // Even with randomization off, since respawn points are drawn from it.
        AssertThat(first).IsEqual(LayoutSampler.DeriveSeed(0, 0));
        AssertThat(game.EpisodeSeed).IsEqual(LayoutSampler.DeriveSeed(0, 1));
        AssertThat(game.Layout.Obstacles.Length).IsEqual(0);
    }
}
