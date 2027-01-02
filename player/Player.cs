using Godot;

namespace MazeBots;

public enum Team
{
    None, NEUTRAL, A, B, C, D
}

public partial class Player : CharacterBody3D, IDamageable
{
    [Signal] public delegate void DiedEventHandler(Player player);

    [Export] public Team Team { get; set; } = Team.A;

    [Export] public float MovementSpeed = 5.0f;
    [Export] public float MaxTurnRate = 3.0f;
    [Export] public float CooldownSpeedFraction = 0.5f;

    [Export] public float MeleeCooldown = 0.5f;
    [Export] public float RangedCooldown = 0.5f;

    private ControllerBase controller;
    private Timer cooldownTimer;
    private Health health;
    private BasicMeleeAttack meleeAttack;
    private BasicRangedAttack rangedAttack;
    private bool asleep;
    private uint livingLayer;
    private uint livingMask;


    public Health Health => health;
    public BasicRangedAttack RangedAttack => rangedAttack;
    public BasicMeleeAttack MeleeAttack => meleeAttack;

    /// The only attack this player may use. Null until Configure: solo maps allow either.
    public Action? RoleAttack { get; private set; }

    /// False between dying and Revive. A dead player stays in the tree, because its RL agent
    /// has to exist for the life of the process, but nothing can see, touch or move it.
    public bool Alive { get; private set; } = true;

    /// While asleep a player stands still, doesn't act and can't be hurt, and costs no physics
    /// time. Waking resumes where it left off.
    public bool Asleep
    {
        get => asleep;
        set
        {
            asleep = value;
            SetPhysicsProcess(!value);
            if (value)
            {
                Velocity = Vector3.Zero;
                meleeAttack.Cancel();
            }
        }
    }

    public float HealthFraction =>
        health.MaxHealth > 0.0f ? Mathf.Clamp(health.CurrentHealth / health.MaxHealth, 0.0f, 1.0f) : 0.0f;

    /// 1 for a role whose attack doesn't use ammo.
    public float AmmoFraction =>
        RoleAttack == Action.Melee || rangedAttack.MaxAmmo <= 0
            ? 1.0f
            : (float)rangedAttack.CurrentAmmo / rangedAttack.MaxAmmo;

    /// Share of the cooldown still to run, 0 when ready to attack.
    public float CooldownFraction =>
        cooldownTimer.IsStopped() ? 0.0f : (float)(cooldownTimer.TimeLeft / cooldownTimer.WaitTime);

    public override void _Ready()
    {
        base._Ready();
        cooldownTimer = GetNode<Timer>("CooldownTimer");
        health = GetNode<Health>("Health");
        meleeAttack = GetNode<BasicMeleeAttack>("BasicMeleeAttack");
        rangedAttack = GetNode<BasicRangedAttack>("BasicRangedAttack");
        health.HealthChanged += OnHealthChanged;
        livingLayer = CollisionLayer;
        livingMask = CollisionMask;
    }

    /// Applies a role's stats and fills health and ammo. Call once the player is in the tree.
    public void Configure(RoleStats stats)
    {
        RoleAttack = stats.Attack;
        MovementSpeed = stats.Speed;
        MeleeCooldown = stats.Cooldown;
        RangedCooldown = stats.Cooldown;
        meleeAttack.Damage = stats.Damage;
        // A swing outlasting its cooldown would swallow the next one.
        meleeAttack.Duration = Mathf.Min(meleeAttack.Duration, stats.Cooldown);
        rangedAttack.Damage = stats.Damage;
        rangedAttack.MaxAmmo = stats.Ammo;
        health.MaxHealth = stats.Health;
        Refill();
    }

    /// Brings a dead player back at full strength.
    public void Revive(Vector3 position, float yaw)
    {
        GlobalPosition = position;
        GlobalRotation = new Vector3(0.0f, yaw, 0.0f);
        Velocity = Vector3.Zero;
        cooldownTimer.Stop();
        CollisionLayer = livingLayer;
        CollisionMask = livingMask;
        Visible = true;
        Alive = true;
        Refill();
    }

    /// Takes the player out of play for good, just before it is freed. QueueFree alone leaves
    /// it in the world until the end of the frame, where it could still push a new player off
    /// its spawn or fire a shot into the next round.
    public void Retire()
    {
        SetPhysicsProcess(false);
        CollisionLayer = 0;
        meleeAttack.Cancel();
    }

    /// Restores up to `amount` health, never past the maximum.
    public void Heal(float amount) =>
        health.CurrentHealth = Mathf.Min(health.CurrentHealth + amount, health.MaxHealth);

    private void Refill()
    {
        health.CurrentHealth = health.MaxHealth;
        rangedAttack.Refill();
    }

    /// Caps a movement direction at unit length, leaving shorter vectors untouched so a
    /// controller keeps a throttle. Enforced here rather than per-controller because it is
    /// what makes MovementSpeed the actual top speed: RLController passes the policy's raw
    /// (strafe, forward) pair, each component in [-1, 1], so a corner action used to move
    /// sqrt(2) times faster than straight ahead and PPO learned to strafe for free speed.
    /// ManualController never hit this -- Input.GetVector already normalizes past length 1.
    public static Vector3 ClampMovementDirection(Vector3 direction) =>
        direction.LengthSquared() > 1.0f ? direction.Normalized() : direction;

    public override void _PhysicsProcess(double delta)
    {
        if (!Alive)
        {
            return;
        }

        Vector3 velocity = Vector3.Zero;
        velocity.Y = Velocity.Y;

        if (!IsOnFloor())
        {
            velocity += GetGravity() * (float)delta;
        }

        if (controller == null)
        {
            GD.PushWarning("Controller not set yet");
        }
        else
        {
            Command command = controller.GetCommand();
            bool onCooldown = !cooldownTimer.IsStopped();
            float speed = onCooldown ? MovementSpeed * CooldownSpeedFraction : MovementSpeed;
            velocity += ClampMovementDirection(command.direction) * speed;

            if (!onCooldown)
            {
                Action action = Allows(command.action) ? command.action : Action.None;
                DoAction(action);
                float cooldown = GetCooldown(action);
                if (cooldown > 0.0f)
                {
                    cooldownTimer.Start(cooldown);
                }
            }

            RotateY(command.turn * MaxTurnRate * (float)delta);

        }

        Velocity = velocity;

        MoveAndSlide();
    }

    public bool Hit(float amount)
    {
        if (!Alive || Asleep)
        {
            return false;
        }
        health.CurrentHealth -= amount;
        return true;
    }

    public void AccumulateReward(float amount) => controller.AccumulateReward(amount);

    public void OnGameEnded(GameResult result, Player winner) => controller.OnGameEnded(result, winner);

    private void OnHealthChanged(float current, float max)
    {
        if (!Alive || current > 0) return;
        Alive = false;
        Visible = false;
        Velocity = Vector3.Zero;
        CollisionLayer = 0;
        CollisionMask = 0;
        meleeAttack.Cancel();
        // Whether a death ends the round is the game's decision, not the player's.
        EmitSignal(SignalName.Died, this);
    }

    private bool Allows(Action action) => RoleAttack is null || action == RoleAttack;

    private void DoAction(Action action)
    {
        meleeAttack.Team = Team;
        rangedAttack.Team = Team;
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

    public void SetController(ControllerBase newController)
    {
        AddChild(newController);
        controller = newController;
        meleeAttack.Reward += controller.AccumulateReward;
        rangedAttack.Reward += controller.AccumulateReward;
        controller.ResetRewards();
    }

}
