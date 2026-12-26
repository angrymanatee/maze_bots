using System.Linq;
using Godot;

namespace MazeBots;

/// Stands between the runner and the goal, and attacks only when the runner comes close to it.
public partial class GuardController : ScriptedController
{
    private const float PostDistance = 1.5f;

    // Two distances so it doesn't dither when the runner hovers at one of them.
    private const float EngageDistance = 4.0f;
    private const float DisengageDistance = 5.0f;

    private bool engaged;

    protected override Command Decide()
    {
        Vector3 goal = Game.GetChildren().OfType<Goal>().First().GlobalPosition;
        Vector3 runner = Game.Runner.GlobalPosition;
        engaged = runner.DistanceTo(goal) < (engaged ? DisengageDistance : EngageDistance);
        return engaged
            ? ChaseRunner()
            : MoveTo(goal + (runner - goal).Normalized() * PostDistance, runner - Self.GlobalPosition);
    }
}
