namespace MazeBots;

/// Always goes for the runner.
public partial class ChaserController : ScriptedController
{
    protected override Command Decide() => ChaseRunner();
}
