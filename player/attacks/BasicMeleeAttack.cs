using Godot;

namespace MazeBots;

public partial class BasicMeleeAttack : ActionBase
{

    [Export] public float Damage = 1.0f;
    [Export] public float Duration = 0.5f;

    private Area3D area;
    private Timer durationTimer;

    public override void _Ready()
    {
        durationTimer = GetNode<Timer>("DurationTimer");
        area = GetNode<Area3D>("Area3D");
        durationTimer.Timeout += OnDurationTimerTimeout;
        area.BodyEntered += OnAreaBodyEntered;
    }

    public override void Run()
    {
        if (!durationTimer.IsStopped())
        {
            return;
        }
        area.Monitoring = true;
        area.Visible = true;
        durationTimer.Start(Duration);
    }

    private void OnDurationTimerTimeout()
    {
        area.Monitoring = false;
        area.Visible = false;
    }

    private void OnAreaBodyEntered(Node3D body)
    {
        if (!body.IsInGroup("Enemy"))
        {
            return;
        }
        if (body is IDamageable damageable && damageable.Hit(Damage))
        {
            AccumAndEmitReward(ActionReward);
        }
    }
}
