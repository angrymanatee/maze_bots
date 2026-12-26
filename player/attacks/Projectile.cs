using Godot;

namespace MazeBots;

public partial class Projectile : Area3D
{
    public const string Group = "projectile";

    [Export] public float Speed = 15.0f;
    [Export] public float Lifetime = 2.0f;

    public float Damage = 1.0f;
    public Team Team = Team.None;

    [Signal] public delegate void HitConfirmedEventHandler();

    private double aliveTime;
    private bool spent;

    public override void _Ready()
    {
        AddToGroup(Group);
        BodyEntered += OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        GlobalPosition -= GlobalTransform.Basis.Z * Speed * (float)delta;
        aliveTime += delta;
        if (aliveTime >= Lifetime)
        {
            Cancel();
        }
    }

    /// Removes the shot. QueueFree() alone leaves it able to hit until the end of the frame.
    public void Cancel()
    {
        spent = true;
        QueueFree();
    }

    private void OnBodyEntered(Node3D body)
    {
        if (spent)
        {
            return;
        }
        if (body is IDamageable target)
        {
            if (!Hits.AreOpponents(Team, target.Team))
            {
                return;
            }
            if (target.Hit(Damage))
            {
                EmitSignal(SignalName.HitConfirmed);
            }
        }
        Cancel();
    }
}
