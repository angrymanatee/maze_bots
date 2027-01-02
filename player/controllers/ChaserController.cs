namespace MazeBots;

/// Always goes for the runner.
public partial class ChaserController : ChaseScriptedController
{
    protected override Command Decide() => ChaseTarget();
}
