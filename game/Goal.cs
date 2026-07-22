using Godot;

namespace MazeBots;

public partial class Goal : Area3D
{
    [Export] public float RewardValue = 1.0f;

    [Signal] public delegate void WinnerEventHandler(Player player);

    private void OnBodyEntered(Node3D body)
    {
        if (body is not Player player) return;
        EmitSignal(SignalName.Winner, player);
    }
}
