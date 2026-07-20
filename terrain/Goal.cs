using Godot;
using System;
using System.ComponentModel;

namespace MazeBots;

public partial class Goal : Area3D
{
    [Signal] public delegate void WinnerEventHandler(Team team);

    private void OnBodyEntered(Node3D body)
    {
        if (body is not Player) return;
        Player player = (Player)body;
        EmitSignal(SignalName.Winner, Variant.From(player.Team));
    }
}
