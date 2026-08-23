using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public partial class PlayerTests
{
    private partial class FixedCommandController : ControllerBase
    {
        public Command Next;

        public override Command GetCommand() => Next;
    }
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_JoinsObservationGroup()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.IsInGroup("observation")).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_ReturnsPlayerKindPositionAndForwardOrientation()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        player.GlobalPosition = new Vector3(1, 2, 3);
        player.LookAt(player.GlobalPosition + Vector3.Right, Vector3.Up);
        Vector3 expectedForward = -player.GlobalTransform.Basis.Z;

        Observation observation = player.GetObservation();

        AssertThat(observation.Kind).IsEqual(ObservationKind.Player);
        AssertThat(observation.Position).IsEqual(new Vector3(1, 2, 3));
        AssertThat(observation.Orientation).IsEqual(expectedForward);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCooldown_Melee_ReturnsMeleeCooldown()
    {
        var player = AutoFree(new Player());
        player.MeleeCooldown = 1.5f;
        AssertThat(player.GetCooldown(Action.Melee)).IsEqual(1.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCooldown_Ranged_ReturnsRangedCooldown()
    {
        var player = AutoFree(new Player());
        player.RangedCooldown = 2.0f;
        AssertThat(player.GetCooldown(Action.Ranged)).IsEqual(2.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCooldown_ActionNone_ReturnsZero()
    {
        var player = AutoFree(new Player());
        player.MeleeCooldown = 99f;
        player.RangedCooldown = 99f;
        AssertThat(player.GetCooldown(Action.None)).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCooldown_Defaults_ReturnConfiguredExportValues()
    {
        var player = AutoFree(new Player());
        AssertThat(player.GetCooldown(Action.Melee)).IsEqual(0.5f);
        AssertThat(player.GetCooldown(Action.Ranged)).IsEqual(0.5f);
    }

    [TestCase]
    public void Team_None_IsTheDefaultEnumValue()
    {
        AssertThat(default(Team)).IsEqual(Team.None);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Health_ExposesTheSameInstanceAsTheHealthChildNode()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.Health).IsEqual(player.GetNode<Health>("Health"));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RangedAttack_ExposesTheSameInstanceAsTheChildNode()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.RangedAttack).IsEqual(player.GetNode<BasicRangedAttack>("BasicRangedAttack"));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void AccumulateReward_ForwardsToOwnController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new ControllerBase());
        player.SetController(controller);

        player.AccumulateReward(3.0f);

        AssertThat(controller.reward).IsEqual(3.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void HealthReachesZero_EmitsDied()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        player.SetController(AutoFree(new ControllerBase()));

        Player capturedPlayer = null;
        player.Died += (Player p) => capturedPlayer = p;

        player.Health.CurrentHealth = 0f;

        AssertThat(capturedPlayer).IsEqual(player);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void HealthReachesZero_OnlyEmitsDiedOnce()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        player.SetController(AutoFree(new ControllerBase()));

        int emitCount = 0;
        player.Died += (Player p) => emitCount++;

        player.Health.CurrentHealth = 0f;
        player.Health.CurrentHealth = 0f;

        AssertThat(emitCount).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void HealthAboveZero_DoesNotEmitDied()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        bool diedFired = false;
        player.Died += (Player p) => diedFired = true;

        player.Health.CurrentHealth = 5f;

        AssertThat(diedFired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void OnGameEnded_ForwardsToOwnController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        player.SetController(AutoFree(new ControllerBase()));

        // Confirms this doesn't throw and is callable -- the default ControllerBase
        // implementation is a no-op, so there's no further observable state to assert
        // beyond "calling it doesn't crash" (see ControllerBaseTests for the no-op itself).
        player.OnGameEnded(GameResult.TimedOut, null);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_WithoutController_DoesNotThrow()
    {
        // Regression test: controller used to be auto-wired from a "Controller" child
        // baked into Player.tscn; now it's only set via SetController(), so _PhysicsProcess
        // must tolerate running a frame before a controller has been assigned.
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        player._PhysicsProcess(0.016);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void SetController_AddsControllerAsChildOfPlayer()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new ControllerBase());

        player.SetController(controller);

        AssertThat(controller.GetParent()).IsEqual(player);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void SetController_WiresMeleeAttackRewardToController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new ControllerBase());
        player.SetController(controller);
        var meleeAttack = player.GetNode<BasicMeleeAttack>("BasicMeleeAttack");

        meleeAttack.AccumAndEmitReward(2.5f);

        AssertThat(controller.reward).IsEqual(2.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void SetController_WiresRangedAttackRewardToController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new ControllerBase());
        player.SetController(controller);

        player.RangedAttack.AccumAndEmitReward(1.5f);

        AssertThat(controller.reward).IsEqual(1.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_WithTurnCommand_RotatesAtMaxTurnRate()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        player.MaxTurnRate = 2.0f;
        var controller = AutoFree(new FixedCommandController());
        player.SetController(controller);
        controller.Next = new Command(turn: 1.0f);
        float startingYaw = player.Rotation.Y;

        player._PhysicsProcess(0.5);

        AssertThat(player.Rotation.Y - startingYaw).IsEqualApprox(1.0f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_WithPureMovementCommand_LeavesHeadingUnchanged()
    {
        // Regression test for the integrator failure mode: heading used to be set by
        // LookAt(movement direction), which under body-frame actions makes theta a running
        // sum of the action's own bearing. Movement must not touch heading.
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new FixedCommandController());
        player.SetController(controller);
        controller.Next = new Command(direction: Vector3.Right, turn: 0.0f);
        float startingYaw = player.Rotation.Y;

        player._PhysicsProcess(0.016);
        player._PhysicsProcess(0.016);

        AssertThat(player.Rotation.Y).IsEqualApprox(startingYaw, 0.0001f);
    }
}
