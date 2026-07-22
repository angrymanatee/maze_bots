using Godot;

namespace MazeBots;

public enum Team
{
    None, NEUTRAL, A, B, C, D
}

public partial class Player : CharacterBody3D, IDamageable
{
    [Export] public Team Team = Team.A;

    [Export] public float MovementSpeed = 5.0f;
    [Export] public float CooldownSpeedFraction = 0.5f;

    [Export] public float MeleeCooldown = 0.5f;
    [Export] public float RangedCooldown = 0.5f;

    private ControllerBase controller;
    private Timer cooldownTimer;
    private Health health;
    private BasicMeleeAttack meleeAttack;
    private BasicRangedAttack rangedAttack;

    public Health Health => health;
    public BasicRangedAttack RangedAttack => rangedAttack;

    public override void _Ready()
    {
        base._Ready();
        controller = GetNode<ControllerBase>("Controller");
        cooldownTimer = GetNode<Timer>("CooldownTimer");
        health = GetNode<Health>("Health");
        meleeAttack = GetNode<BasicMeleeAttack>("BasicMeleeAttack");
        rangedAttack = GetNode<BasicRangedAttack>("BasicRangedAttack");
        meleeAttack.Reward += controller.AccumulateReward;
        rangedAttack.Reward += controller.AccumulateReward;
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector3 velocity = Vector3.Zero;
        velocity.Y = Velocity.Y;

        if (!IsOnFloor())
        {
            velocity += GetGravity() * (float)delta;
        }

        Command command = controller.GetCommand();
        bool onCooldown = !cooldownTimer.IsStopped();
        float speed = onCooldown ? MovementSpeed * CooldownSpeedFraction : MovementSpeed;
        velocity += command.direction * speed;

        if (!onCooldown)
        {
            DoAction(command.action);
            float cooldown = GetCooldown(command.action);
            if (cooldown > 0.0f)
            {
                cooldownTimer.Start(cooldown);
            }
        }

        if (command.direction != Vector3.Zero)
        {
            LookAt(Position + command.direction, Vector3.Up);
        }

        Velocity = velocity;
        MoveAndSlide();
    }

    public bool Hit(float amount)
    {
        health.CurrentHealth -= amount;
        return true;
    }

    public void AccumulateReward(float amount) => controller.AccumulateReward(amount);

    private void DoAction(Action action)
    {
        switch (action)
        {
            case Action.Melee: meleeAttack.Run(); break;
            case Action.Ranged: rangedAttack.Run(); break;
            default: break;
        }
    }

    public float GetCooldown(Action action)
    {
        return action switch
        {
            Action.Melee => MeleeCooldown,
            Action.Ranged => RangedCooldown,
            _ => 0.0f,
        };
    }

}
