using Godot;

namespace MazeBots;

/// A scripted defender in the chase, whose target is the runner.
public abstract partial class ChaseScriptedController : ScriptedController, IRoundBound
{
    protected ChaseGame Game { get; private set; }

    // Read on demand: the map sets the layout after the first round has been bound.
    protected override Rect2[] Obstacles => Game.Layout.Obstacles;

    public void BindRound(ChaseGame game, Player self, Player opponent)
    {
        Game = game;
        Bind(self, opponent);
    }
}
