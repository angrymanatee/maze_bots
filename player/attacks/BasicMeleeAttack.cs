using System.Collections.Generic;
using Godot;

namespace MazeBots;

public partial class BasicMeleeAttack : ActionBase
{

    [Export] public float Damage = 1.0f;
    [Export] public float Duration = 0.5f;

    private readonly HashSet<IDamageable> hitThisSwing = new();
    private Area3D area;
    private Timer durationTimer;

    public override void _Ready()
    {
        durationTimer = GetNode<Timer>("DurationTimer");
        area = GetNode<Area3D>("Area3D");
        durationTimer.Timeout += OnDurationTimerTimeout;
    }

    public override void Run()
    {
        if (!durationTimer.IsStopped())
        {
            return;
        }
        hitThisSwing.Clear();
        area.Monitoring = true;
        area.Visible = true;
        durationTimer.Start(Duration);
    }

    /// Ends a swing early. Safe inside a physics callback.
    public void Cancel()
    {
        durationTimer.Stop();
        area.SetDeferred(Area3D.PropertyName.Monitoring, false);
        area.Visible = false;
    }

    // Overlaps are read every tick rather than taken from BodyEntered, which fires only on
    // entry and so would miss a target that steps out from behind a wall mid-swing.
    public override void _PhysicsProcess(double delta)
    {
        if (durationTimer.IsStopped() || !area.Monitoring)
        {
            return;
        }
        foreach (Node3D body in area.GetOverlappingBodies())
        {
            if (body is IDamageable target)
            {
                TryHit(target, body);
            }
        }
    }

    private void TryHit(IDamageable target, Node3D body)
    {
        if (!Hits.AreOpponents(Team, target.Team) || hitThisSwing.Contains(target))
        {
            return;
        }
        Vector3 start = AtAttackHeight(GetParentOrNull<Node3D>() ?? this);
        if (Hits.WallBetween(this, start, AtAttackHeight(body)))
        {
            return;
        }
        hitThisSwing.Add(target);
        if (target.Hit(Damage))
        {
            AccumAndEmitReward(ActionReward);
        }
    }

    private void OnDurationTimerTimeout()
    {
        area.Monitoring = false;
        area.Visible = false;
    }
}
