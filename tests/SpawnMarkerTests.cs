using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class SpawnMarkerTests
{
    // SpawnMarker._Ready() instantiates ControllerScene unconditionally, so it can't be
    // loaded via its bare .tscn (PlayerScene/ControllerScene are unset there) -- construct
    // it directly and assign both exports before calling _Ready(), same as
    // BasicRangedAttackTests does for a node whose _Ready() needs configured state.
    private static SpawnMarker CreateReadySpawnMarker()
    {
        var spawnMarker = new SpawnMarker
        {
            PlayerScene = GD.Load<PackedScene>("res://player/Player.tscn"),
            ControllerScene = GD.Load<PackedScene>("res://player/controllers/ManualController.tscn"),
        };
        spawnMarker._Ready();
        return spawnMarker;
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Spawn_ReturnsPlayerWithConfiguredTeam()
    {
        var spawnMarker = AutoFree(CreateReadySpawnMarker());
        spawnMarker.Team = Team.B;

        var player = AutoFree(spawnMarker.Spawn());

        AssertThat(player).IsNotNull();
        AssertThat(player.Team).IsEqual(Team.B);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Spawn_CalledTwice_ReturnsTheSamePlayerInstance()
    {
        var spawnMarker = AutoFree(CreateReadySpawnMarker());

        var first = AutoFree(spawnMarker.Spawn());
        var second = spawnMarker.Spawn();

        AssertThat(second).IsEqual(first);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ClearPlayer_WithNoPlayerSpawned_DoesNotThrow()
    {
        var spawnMarker = AutoFree(CreateReadySpawnMarker());

        spawnMarker.ClearPlayer();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AttachController_GivesSpawnedPlayerAControllerChild()
    {
        // AttachController -> Player.SetController touches nodes Player resolves in its
        // own _Ready, so the spawned player must be added to a live tree first, matching
        // the real call order in GameRunnerBase.Reset().
        using var runner = ISceneRunner.Load("res://terrain/TerrainBase.tscn", true, false);
        var root = (Node3D)runner.Scene();
        var spawnMarker = CreateReadySpawnMarker();
        root.AddChild(spawnMarker);
        var player = spawnMarker.Spawn();
        root.AddChild(player);

        spawnMarker.AttachController();

        AssertThat(player.GetChildren().OfType<ControllerBase>().Any()).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ClearPlayer_QueuesTheSpawnedPlayerForDeletion()
    {
        using var runner = ISceneRunner.Load("res://terrain/TerrainBase.tscn", true, false);
        var root = (Node3D)runner.Scene();
        var spawnMarker = CreateReadySpawnMarker();
        root.AddChild(spawnMarker);
        var player = spawnMarker.Spawn();
        root.AddChild(player);
        spawnMarker.AttachController();

        spawnMarker.ClearPlayer();

        AssertThat(player.IsQueuedForDeletion()).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ClearPlayer_ThenSpawn_ReturnsANewPlayerInstance()
    {
        using var runner = ISceneRunner.Load("res://terrain/TerrainBase.tscn", true, false);
        var root = (Node3D)runner.Scene();
        var spawnMarker = CreateReadySpawnMarker();
        root.AddChild(spawnMarker);
        var firstPlayer = spawnMarker.Spawn();
        root.AddChild(firstPlayer);
        spawnMarker.AttachController();

        spawnMarker.ClearPlayer();
        var secondPlayer = AutoFree(spawnMarker.Spawn());

        AssertThat(secondPlayer).IsNotEqual(firstPlayer);
    }
}
