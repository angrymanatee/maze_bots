using Godot;

namespace MazeBots;

public partial class BasicRangedAttack : ActionBase
{

    [Export] public float Damage = 1.0f;
    [Export] public int MaxAmmo = 5;
    [Export] public PackedScene ProjectileScene;

    public int CurrentAmmo { get; private set; }

    public override void _Ready()
    {
        CurrentAmmo = MaxAmmo;
    }

    public override void Run()
    {
        if (CurrentAmmo <= 0)
        {
            return;
        }

        var projectile = ProjectileScene.Instantiate<Projectile>();
        GetTree().CurrentScene.AddChild(projectile);
        projectile.GlobalTransform = GlobalTransform;
        projectile.Damage = Damage;
        projectile.HitConfirmed += OnProjectileHitConfirmed;

        CurrentAmmo -= 1;
    }

    private void OnProjectileHitConfirmed()
    {
        AccumAndEmitReward(ActionReward);
    }
}
