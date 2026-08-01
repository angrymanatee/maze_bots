using Godot;

namespace MazeBots;

public partial class Goal : Area3D, IObservation
{
    [Export] public float RewardValue = 1.0f;

    [Signal] public delegate void WinnerEventHandler(Player player);

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("observation");
    }

    public Observation GetObservation() => new Observation(ObservationKind.Goal, GlobalPosition, Vector3.Zero);

    private void OnBodyEntered(Node3D body)
    {
        if (body is not Player player) return;
        EmitSignal(SignalName.Winner, player);
    }
}
