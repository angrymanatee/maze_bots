using Godot;

namespace MazeBots;

public partial class Projectile : Area3D
{
    [Export] public float Speed = 15.0f;
    [Export] public float Lifetime = 2.0f;

    public float Damage = 1.0f;

    [Signal] public delegate void HitConfirmedEventHandler();

    private double aliveTime;

    public override void _Ready()
    {
        BodyEntered += OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        GlobalPosition -= GlobalTransform.Basis.Z * Speed * (float)delta;
        aliveTime += delta;
        if (aliveTime >= Lifetime)
        {
            QueueFree();
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (!body.IsInGroup("Enemy"))
        {
            return;
        }
        if (body is IDamageable damageable && damageable.Hit(Damage))
        {
            EmitSignal(SignalName.HitConfirmed);
        }
        QueueFree();
    }
}
