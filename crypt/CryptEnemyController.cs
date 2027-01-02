using Godot;

namespace MazeBots;

/// Fights the hero inside one room. Melee enemies run the hero down; shooters keep their
/// distance and fire whenever they have a line of sight.
public partial class CryptEnemyController : ScriptedController
{
    // Two distances so a shooter doesn't dither when the hero hovers at one of them.
    private const float TooClose = 3.0f;
    private const float TooFar = 7.0f;
    private static readonly float AimTolerance = Mathf.DegToRad(4.0f);

    private CryptRoom room;

    // Its room is all it needs to walk around, since it only ever fights in there.
    protected override Rect2[] Obstacles => room.Cover;

    public void Enter(CryptRoom room, Player self, Player hero)
    {
        this.room = room;
        Bind(self, hero);
    }

    protected override Command Decide() =>
        Self.RoleAttack == Action.Ranged ? KeepDistanceAndShoot() : ChaseTarget();

    private Command KeepDistanceAndShoot()
    {
        Vector3 offset = Target.GlobalPosition - Self.GlobalPosition;
        if (!CanSeeTarget() || !ShotIsClear())
        {
            return MoveTo(Target.GlobalPosition, null);
        }
        Vector3 toward = offset.Normalized();
        Vector3 direction = offset.Length() > TooFar ? toward
            : offset.Length() < TooClose ? -toward
            : Vector3.Zero;
        bool aimed = Mathf.Abs(HeadingError(offset)) <= AimTolerance;
        return new Command(direction, aimed ? Action.Ranged : Action.None, TurnToward(offset));
    }
}
