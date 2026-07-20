using Godot;

namespace MazeBots;

public partial class ManualController : ControllerBase
{
    public override Command GetCommand()
    {
        Vector2 dir2d = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        Vector3 direction = new Vector3(dir2d.X, 0, dir2d.Y);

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
}
