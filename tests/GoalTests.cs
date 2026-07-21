using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void BodyEntered_ViaSceneWiring_FiresWinner()
    {
        // Regression test: Goal.tscn's body_entered connection pointed at
        // "_on_body_entered" (the Godot editor's default GDScript-style stub
        // name) while the C# handler is named "OnBodyEntered". Godot matches
        // scene-file connections by exact method name, so the signal never
        // reached the handler and Winner never fired. Instantiating the real
        // Goal.tscn (rather than `new Goal()`) and emitting body_entered is
        // what catches this class of bug -- constructing the class directly
        // bypasses the scene's [connection] wiring entirely.
        var goal = AutoFree(GD.Load<PackedScene>("res://terrain/Goal.tscn").Instantiate<Goal>());
        var player = AutoFree(GD.Load<PackedScene>("res://player/Player.tscn").Instantiate<Player>());

        bool winnerFired = false;
        goal.Winner += (Team _) => winnerFired = true;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        AssertThat(winnerFired).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BodyEntered_NonPlayerBody_DoesNotFireWinner()
    {
        var goal = AutoFree(GD.Load<PackedScene>("res://terrain/Goal.tscn").Instantiate<Goal>());
        var notPlayer = AutoFree(new Node3D());

        bool winnerFired = false;
        goal.Winner += (Team _) => winnerFired = true;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, notPlayer);

        AssertThat(winnerFired).IsFalse();
    }
}
