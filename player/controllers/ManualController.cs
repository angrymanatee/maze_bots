using Godot;

namespace MazeBots;

public partial class ManualController : ControllerBase
{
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

        return new Command(direction, action);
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
