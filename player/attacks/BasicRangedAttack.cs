using Godot;

namespace MazeBots;

public partial class BasicRangedAttack : ActionBase
{
    [Signal] public delegate void AmmoChangedEventHandler(int current, int max);

    [Export] public float Damage = 1.0f;
    [Export] public int MaxAmmo = 5;
    [Export] public PackedScene ProjectileScene;

    public int CurrentAmmo { get; private set; }

    public override void _Ready() => Refill();

    public void Refill()
    {
        CurrentAmmo = MaxAmmo;
        EmitSignal(SignalName.AmmoChanged, CurrentAmmo, MaxAmmo);
    }

    public override void Run()
    {
        if (CurrentAmmo <= 0)
        {
            return;
        }

        // The muzzle is further from the player's centre than a wall is thick, so a shot
        // fired while touching one would otherwise start on its far side.
        Vector3 shooter = AtAttackHeight(GetParentOrNull<Node3D>() ?? this);
        if (!Hits.WallBetween(this, shooter, GlobalPosition))
        {
            SpawnProjectile();
        }

        CurrentAmmo -= 1;
        EmitSignal(SignalName.AmmoChanged, CurrentAmmo, MaxAmmo);
    }

    private void SpawnProjectile()
    {
        var projectile = ProjectileScene.Instantiate<Projectile>();
        projectile.Damage = Damage;
        projectile.Team = Team;
        projectile.HitConfirmed += OnProjectileHitConfirmed;
        // Positioned before AddChild: a body entering the tree at the origin can touch
        // whatever stands there before it is moved.
        Node parent = GetTree().CurrentScene;
        projectile.Transform = parent is Node3D parent3D
            ? parent3D.GlobalTransform.AffineInverse() * GlobalTransform
            : GlobalTransform;
        parent.AddChild(projectile);
    }

    private void OnProjectileHitConfirmed()
    {
        AccumAndEmitReward(ActionReward);
    }
}
