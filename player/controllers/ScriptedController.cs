using System.Linq;
using Godot;

namespace MazeBots;

/// A hand-written fighter with one target. It picks a command every 8 physics ticks and holds it in between,
/// so it reacts no faster than a trained policy.
public abstract partial class ScriptedController : ControllerBase
{
    private const int TicksPerDecision = 8;

    /// A player's 0.25 m radius plus a margin.
    private const float Clearance = 0.35f;

    /// A shot's 0.15 m radius plus a margin.
    private const float ShotClearance = 0.2f;
    private const float AttackRange = 1.4f;
    private static readonly float AttackHalfAngle = Mathf.DegToRad(30.0f);

    private int ticksUntilDecision;
    private Command held;

    protected Player Self { get; private set; }
    protected Player Target { get; private set; }

    /// Cover to walk around, as XZ rectangles.
    protected abstract Rect2[] Obstacles { get; }

    private float SecondsPerDecision => TicksPerDecision * (float)GetPhysicsProcessDeltaTime();

    public int Decisions { get; private set; }

    protected void Bind(Player self, Player target)
    {
        Self = self;
        Target = target;
        ticksUntilDecision = 0;
    }

    public override Command GetCommand()
    {
        if (ticksUntilDecision == 0)
        {
            held = Decide();
            Decisions++;
            ticksUntilDecision = TicksPerDecision;
        }
        ticksUntilDecision--;
        return held;
    }

    protected abstract Command Decide();

    /// Runs the target down: around cover until close, then straight at them, swinging
    /// whenever they are in reach.
    protected Command ChaseTarget()
    {
        Vector3 offset = Target.GlobalPosition - Self.GlobalPosition;
        bool canSee = CanSeeTarget();
        if (!canSee || offset.Length() > AttackRange)
        {
            return MoveTo(Target.GlobalPosition, canSee ? offset : null);
        }
        bool facing = Mathf.Abs(HeadingError(offset)) <= AttackHalfAngle;
        return new Command(offset.Normalized(), facing ? Action.Melee : Action.None, TurnToward(offset));
    }

    /// Heads for `destination` around cover, facing `lookAlong` or else the way it moves.
    protected Command MoveTo(Vector3 destination, Vector3? lookAlong)
    {
        Vector3 position = Self.GlobalPosition;
        Vector2 waypoint = ChaseNavigator.NextWaypoint(
            new Vector2(position.X, position.Z),
            new Vector2(destination.X, destination.Z),
            Obstacles,
            Clearance);
        var travel = new Vector3(waypoint.X - position.X, 0.0f, waypoint.Y - position.Z);
        // Slows down only for a waypoint it would otherwise overshoot before deciding again.
        float reach = Self.MovementSpeed * SecondsPerDecision;
        return new Command((travel / reach).LimitLength(1.0f), Action.None, TurnToward(lookAlong ?? travel));
    }

    protected bool CanSeeTarget()
    {
        float height = Self.MeleeAttack.GlobalPosition.Y;
        return !Hits.WallBetween(this, AtHeight(Self, height), AtHeight(Target, height));
    }

    /// Whether a shot, which is wider than the thin line of sight, would miss all cover. Without
    /// this a shooter fires into the edge of a block for as long as its target stands behind it.
    protected bool ShotIsClear() => !ChaseNavigator.IsBlocked(
        new Vector2(Self.GlobalPosition.X, Self.GlobalPosition.Z),
        new Vector2(Target.GlobalPosition.X, Target.GlobalPosition.Z),
        Obstacles.Select(block => block.Grow(ShotClearance)).ToArray());

    private static Vector3 AtHeight(Node3D node, float height) =>
        new(node.GlobalPosition.X, height, node.GlobalPosition.Z);

    protected float HeadingError(Vector3 direction) =>
        Mathf.Wrap(Heading(direction) - Self.GlobalRotation.Y, -Mathf.Pi, Mathf.Pi);

    private static float Heading(Vector3 direction) => Mathf.Atan2(-direction.X, -direction.Z);

    protected float TurnToward(Vector3 direction)
    {
        if (direction.IsZeroApprox())
        {
            return 0.0f;
        }
        // The gain that closes the whole error in one decision, so holding it can't overshoot.
        float gain = 1.0f / (Self.MaxTurnRate * SecondsPerDecision);
        return ManualController.AimToTurnRate(Heading(direction), Self.GlobalRotation.Y, gain);
    }
}
