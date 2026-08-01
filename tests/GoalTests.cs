using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_ViaSceneWiring_FiresWinnerWithPlayer()
    {
        var goal = AutoFree(GD.Load<PackedScene>("res://game/Goal.tscn").Instantiate<Goal>());
        var player = AutoFree(GD.Load<PackedScene>("res://player/Player.tscn").Instantiate<Player>());

        Player capturedPlayer = null;
        goal.Winner += (Player p) => capturedPlayer = p;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        AssertThat(capturedPlayer).IsEqual(player);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BodyEntered_NonPlayerBody_DoesNotFireWinner()
    {
        var goal = AutoFree(GD.Load<PackedScene>("res://game/Goal.tscn").Instantiate<Goal>());
        var notPlayer = AutoFree(new Node3D());

        bool winnerFired = false;
        goal.Winner += (Player p) => winnerFired = true;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, notPlayer);

        AssertThat(winnerFired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RewardValue_DefaultsToOne()
    {
        var goal = AutoFree(new Goal());
        AssertThat(goal.RewardValue).IsEqual(1.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_JoinsObservationGroup()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();

        AssertThat(goal.IsInGroup("observation")).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_ReturnsGoalKindAndPosition()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();
        goal.GlobalPosition = new Vector3(1, 2, 3);

        Observation observation = goal.GetObservation();

        AssertThat(observation.Kind).IsEqual(ObservationKind.Goal);
        AssertThat(observation.Position).IsEqual(new Vector3(1, 2, 3));
        AssertThat(observation.Orientation).IsEqual(Vector3.Zero);
    }
}
