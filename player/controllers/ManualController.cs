using Godot;

namespace MazeBots;

public partial class ManualController : ControllerBase
{
    [Export] public float AimGain = 4.0f;

    public override Command GetCommand()
    {
        Vector2 dir2d = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        Vector3 direction = ToCameraRelativeDirection(dir2d);

        Action action = Action.None;
        if (Input.IsActionPressed("attack_melee"))
        {
            action = Action.Melee;
        }
        else if (Input.IsActionPressed("attack_ranged"))
        {
            action = Action.Ranged;
        }

        Vector2 aim2d = Input.GetVector("aim_left", "aim_right", "aim_forward", "aim_back");
        Vector3 aimDirection = ToCameraRelativeDirection(aim2d);

        float turn = 0.0f;
        if (aimDirection != Vector3.Zero)
        {
            float desiredHeading = Mathf.Atan2(-aimDirection.X, -aimDirection.Z);
            turn = AimToTurnRate(desiredHeading, GlobalRotation.Y, AimGain);
        }

        return new Command(direction, action, turn);
    }

    // The plant rate-limits heading, so aiming is an outer loop closing on heading error
    // and saturating at that limit -- which also keeps the human and the policy subject to
    // the same MaxTurnRate. A mouse-driven desired heading slots into the same path later.
    public static float AimToTurnRate(float desiredHeading, float currentHeading, float aimGain)
    {
        float headingError = Mathf.Wrap(desiredHeading - currentHeading, -Mathf.Pi, Mathf.Pi);
        return Mathf.Clamp(aimGain * headingError, -1.0f, 1.0f);
    }

    private Vector3 ToCameraRelativeDirection(Vector2 dir2d)
    {
        Camera3D camera = GetViewport()?.GetCamera3D();
        if (camera == null)
        {
            return Vector3.Zero;
        }

        // Project the camera's forward/right onto the ground plane rather than
        // reading a yaw angle directly, so this stays correct even though the
        // camera's fixed transform combines yaw and pitch (an isometric tilt).
        Vector3 cameraForward = -camera.GlobalTransform.Basis.Z;
        cameraForward.Y = 0;
        cameraForward = cameraForward.Normalized();

        Vector3 cameraRight = camera.GlobalTransform.Basis.X;
        cameraRight.Y = 0;
        cameraRight = cameraRight.Normalized();

        return cameraRight * dir2d.X - cameraForward * dir2d.Y;
    }
}
