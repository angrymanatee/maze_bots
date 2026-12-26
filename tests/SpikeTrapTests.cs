using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class SpikeTrapTests
{
    private const string TrapScene = "res://terrain/traps/SpikeTrap.tscn";
    private const string PlayerScene = "res://player/Player.tscn";

    private static (Player, ControllerBase) SpawnPlayer(out ISceneRunner runner)
    {
        runner = ISceneRunner.Load(PlayerScene, true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new ControllerBase());
        player.SetController(controller);
        return (player, controller);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Size_CanBeSetBeforeReady_NoException()
    {
        // Same hazard as Wall: the exported property is set during scene deserialization,
        // before _Ready() has resolved the child nodes ApplySize() writes to.
        var trap = AutoFree(new SpikeTrap());
        trap.Size = new Vector3(4, 1, 2);
        AssertThat(trap.Size).IsEqual(new Vector3(4, 1, 2));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Size_DefaultsToConfiguredDefault()
    {
        var trap = AutoFree(new SpikeTrap());
        AssertThat(trap.Size).IsEqual(new Vector3(2.0f, 0.5f, 2.0f));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Size_PropagatesToDamageVolumeMeshAndSensorBody()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();

        trap.Size = new Vector3(6.0f, 1.0f, 3.0f);

        var collision = trap.GetNode<CollisionShape3D>("CollisionShape3D");
        var mesh = trap.GetNode<MeshInstance3D>("MeshInstance3D");
        var sensorShape = trap.GetNode<CollisionShape3D>("SensorBody/CollisionShape3D");

        AssertThat(((BoxShape3D)collision.Shape).Size).IsEqual(new Vector3(6.0f, 1.0f, 3.0f));
        AssertThat(((BoxMesh)mesh.Mesh).Size).IsEqual(new Vector3(6.0f, 1.0f, 3.0f));
        AssertThat(((BoxShape3D)sensorShape.Shape).Size).IsEqual(new Vector3(6.0f, 1.0f, 3.0f));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Size_LiftsChildrenSoTheOriginStaysOnTheFloor()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();

        trap.Size = new Vector3(2.0f, 3.0f, 2.0f);

        AssertThat(trap.GetNode<CollisionShape3D>("CollisionShape3D").Position)
            .IsEqual(new Vector3(0.0f, 1.5f, 0.0f));
        AssertThat(trap.GetNode<MeshInstance3D>("MeshInstance3D").Position)
            .IsEqual(new Vector3(0.0f, 1.5f, 0.0f));
        AssertThat(trap.GetNode<StaticBody3D>("SensorBody").Position)
            .IsEqual(new Vector3(0.0f, 1.5f, 0.0f));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void SensorBody_IsOnTheTrapLayerAndMasksNothing()
    {
        // Layer 5 ("trap") is what RayFanSensor's third class channel looks for, and
        // IntersectRay skips Area3D -- so this body is the trap's only sensor footprint.
        // Mask 0, and absent from Player's own mask (5 = world|enemy), keeps it non-blocking.
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        var sensorBody = trap.GetNode<StaticBody3D>("SensorBody");

        AssertThat(sensorBody.CollisionLayer).IsEqual(1u << 4);
        AssertThat(sensorBody.CollisionMask).IsEqual(0u);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_DamagesImmediately_AndPenalisesReward()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        trap.Damage = 3.0f;
        trap.DamageReward = -2.0f;

        (Player player, ControllerBase controller) = SpawnPlayer(out ISceneRunner playerRunner);
        using (playerRunner)
        {
            float healthBefore = player.Health.CurrentHealth;

            trap.EmitSignal(Area3D.SignalName.BodyEntered, player);

            AssertThat(player.Health.CurrentHealth).IsEqual(healthBefore - 3.0f);
            AssertThat(controller.reward).IsEqual(-2.0f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_NonPlayerBody_DoesNothing()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        var notPlayer = AutoFree(new Node3D());
        var damageTimer = trap.GetNode<Timer>("DamageTimer");

        trap.EmitSignal(Area3D.SignalName.BodyEntered, notPlayer);

        AssertThat(damageTimer.IsStopped()).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_StartsTheDamageTimerAtTheConfiguredInterval()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        trap.DamageInterval = 0.25f;
        var damageTimer = trap.GetNode<Timer>("DamageTimer");

        (Player player, _) = SpawnPlayer(out ISceneRunner playerRunner);
        using (playerRunner)
        {
            trap.EmitSignal(Area3D.SignalName.BodyEntered, player);

            AssertThat(damageTimer.IsStopped()).IsFalse();
            AssertThat(damageTimer.WaitTime).IsEqual(0.25);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void OccupantStaysInside_TakesRepeatedTicks()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        trap.Damage = 1.0f;
        var damageTimer = trap.GetNode<Timer>("DamageTimer");

        (Player player, _) = SpawnPlayer(out ISceneRunner playerRunner);
        using (playerRunner)
        {
            player.Health.MaxHealth = 100.0f;
            player.Health.CurrentHealth = 100.0f;

            trap.EmitSignal(Area3D.SignalName.BodyEntered, player);
            float healthAfterEntry = player.Health.CurrentHealth;

            // Same reason as BodyExited_StopsTheTimer_AndEndsDamage: simulated frames run
            // real physics, and trap and player both sit at the origin on matching layers,
            // so the tick count would come from wall-clock timing rather than from the trap.
            const int tickCount = 3;
            for (int tick = 0; tick < tickCount; tick++)
            {
                damageTimer.EmitSignal(Timer.SignalName.Timeout);
            }

            AssertThat(healthAfterEntry).IsEqual(99.0f);
            AssertThat(player.Health.CurrentHealth).IsEqual(healthAfterEntry - tickCount);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyExited_StopsTheTimer_AndEndsDamage()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        trap.Damage = 1.0f;
        var damageTimer = trap.GetNode<Timer>("DamageTimer");

        (Player player, _) = SpawnPlayer(out ISceneRunner playerRunner);
        using (playerRunner)
        {
            player.Health.MaxHealth = 100.0f;
            player.Health.CurrentHealth = 100.0f;

            trap.EmitSignal(Area3D.SignalName.BodyEntered, player);
            trap.EmitSignal(Area3D.SignalName.BodyExited, player);
            float healthAfterExit = player.Health.CurrentHealth;

            // Fire the tick by hand rather than simulating frames. The trap and the player
            // both sit at the origin on matching layers, so any simulated physics frame
            // re-fires a *real* BodyEntered and re-arms the timer -- which made this test
            // depend on however much wall-clock time earlier tests had advanced.
            damageTimer.EmitSignal(Timer.SignalName.Timeout);

            AssertThat(damageTimer.IsStopped()).IsTrue();
            AssertThat(player.Health.CurrentHealth).IsEqual(healthAfterExit);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyExited_WithASecondOccupantInside_KeepsTheTimerRunning()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var trap = (SpikeTrap)runner.Scene();
        var damageTimer = trap.GetNode<Timer>("DamageTimer");

        (Player firstPlayer, _) = SpawnPlayer(out ISceneRunner firstRunner);
        (Player secondPlayer, _) = SpawnPlayer(out ISceneRunner secondRunner);
        using (firstRunner)
        using (secondRunner)
        {
            trap.EmitSignal(Area3D.SignalName.BodyEntered, firstPlayer);
            trap.EmitSignal(Area3D.SignalName.BodyEntered, secondPlayer);
            trap.EmitSignal(Area3D.SignalName.BodyExited, firstPlayer);

            AssertThat(damageTimer.IsStopped()).IsFalse();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Reset_ClearsOccupantsAndStopsDamageTimer()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var map = (Node3D)runner.Scene();
        var trap = map.GetNode<SpikeTrap>("Simple/SpikeTrap");
        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        var player = game.GetChildren().OfType<Player>().First();
        var timer = trap.GetNode<Timer>("DamageTimer");

        // Drive the signal directly, as the rest of this suite does, rather than moving the
        // player and waiting on physics overlap timing: BodyEntered populates occupants.
        trap.EmitSignal(Area3D.SignalName.BodyEntered, player);
        AssertThat(timer.IsStopped()).IsFalse();

        trap.Reset();

        AssertThat(timer.IsStopped()).IsTrue();
        // A second Reset on an already-clear trap must not throw.
        trap.Reset();
    }

    // On the idle callback, damage per second would fall as training speed rises.
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void DamageTimer_UsesPhysicsCallback()
    {
        using var runner = ISceneRunner.Load(TrapScene, true, false);
        var timer = runner.Scene().GetNode<Timer>("DamageTimer");
        AssertThat(timer.ProcessCallback == Timer.TimerProcessCallback.Physics).IsTrue();
    }
}
