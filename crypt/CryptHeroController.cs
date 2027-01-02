using System.Linq;
using Godot;

namespace MazeBots;

/// A hand-written hero. It takes the shortest way to the elite, fights whatever is awake on the
/// way, and picks up healing it passes when hurt. It exists to exercise the batch runner and to
/// be compared with trained bots, not to play well.
public partial class CryptHeroController : ScriptedController
{
    private const float BackOffDistance = 3.5f;

    /// Fighting further out than this risks strafing through a door, which sends the room's
    /// enemies home.
    private const float MaxDistanceFromCentre = 4.0f;
    private const float HurtFraction = 0.6f;
    private const int DecisionsPerStrafe = 5;

    /// Where to line up before a door, and how far past it to walk.
    private const float DoorApproach = 0.8f;
    private static readonly float AimTolerance = Mathf.DegToRad(6.0f);

    private CryptGame game;

    /// Controllers outlive a run, so anything that counts has to start again with each one.
    private int decisionsBefore;

    private CryptRoom Room => game.Level.Rooms[game.HeroRoom];

    protected override Rect2[] Obstacles => Room.Cover;

    public void Enter(CryptGame game)
    {
        this.game = game;
        decisionsBefore = Decisions;
        Bind(game.Hero, null);
    }

    protected override Command Decide()
    {
        Player enemy = game.Enemies
            .Where(enemy => enemy.Alive && !enemy.Asleep)
            .MinBy(enemy => enemy.GlobalPosition.DistanceSquaredTo(Self.GlobalPosition));
        if (enemy is not null)
        {
            Bind(Self, enemy);
            return Fight();
        }
        Vector2[] healing = game.HealingIn(game.HeroRoom).ToArray();
        if (healing.Length > 0 && Self.HealthFraction < HurtFraction)
        {
            return MoveTo(OnFloor(healing[0]), null);
        }
        return MoveTo(OnFloor(game.HeroRoom == game.Level.EliteRoom ? game.Level.Exit : TowardNextRoom()), null);
    }

    private Command Fight()
    {
        Vector3 offset = Target.GlobalPosition - Self.GlobalPosition;
        if (!CanSeeTarget() || !ShotIsClear())
        {
            return MoveTo(Target.GlobalPosition, offset);
        }
        Vector3 away = -offset.Normalized();
        float side = (Decisions - decisionsBefore) / DecisionsPerStrafe % 2 == 0 ? 1.0f : -1.0f;
        Vector3 strafe = new Vector3(-away.Z, 0.0f, away.X) * side;
        Vector3 inward = OnFloor(Room.Floor.GetCenter()) - Self.GlobalPosition;
        Vector3 direction = inward.Length() > MaxDistanceFromCentre ? inward.Normalized() + 0.3f * strafe
            : offset.Length() < BackOffDistance ? away + 0.7f * strafe
            : strafe;
        bool aimed = Mathf.Abs(HeadingError(offset)) <= AimTolerance;
        return new Command(direction, aimed ? Action.Ranged : Action.None, TurnToward(offset));
    }

    /// Lines up with the door first, so it doesn't catch on the edge of the gap.
    private Vector2 TowardNextRoom()
    {
        CryptDoor door = game.Level.NextDoor(game.HeroRoom, game.Level.EliteRoom);
        CryptRoom next = game.Level.Rooms[door.RoomA == game.HeroRoom ? door.RoomB : door.RoomA];
        Vector2 through = (next.Floor.GetCenter() - Room.Floor.GetCenter()).Normalized();
        Vector2 toDoor = door.Position - new Vector2(Self.GlobalPosition.X, Self.GlobalPosition.Z);
        float sideways = Mathf.Abs(toDoor.Cross(through));
        return sideways < CryptGenerator.DoorWidth / 4.0f
            ? door.Position + through * DoorApproach
            : door.Position - through * DoorApproach;
    }

    private static Vector3 OnFloor(Vector2 position) => new(position.X, 0.0f, position.Y);
}
