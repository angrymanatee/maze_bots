using Godot;

namespace MazeBots;

public partial class SpawnMarker : Marker3D
{
    [Export] public PackedScene PlayerScene;
    [Export] public PackedScene ControllerScene;
    [Export] public Team Team = Team.A;
    private ControllerBase controller;
    private Player player = null;

    /// Instantiated in _Ready, so this is already populated when the parent GameRunnerBase
    /// runs its own _Ready — Godot readies children bottom-up.
    public ControllerBase Controller => controller;

    public override void _Ready()
    {
        base._Ready();
        controller = ControllerScene.Instantiate<ControllerBase>();
    }

    /// Swaps in a different controller. Any player it has is removed first.
    public void UseController(PackedScene scene)
    {
        if (player != null)
        {
            ClearPlayer();
        }
        controller?.QueueFree();
        controller = scene.Instantiate<ControllerBase>();
    }

    public Player Spawn()
    {
        if (player != null)
        {
            GD.PushError("Player is already spawned");
            return player;
        }
        player = PlayerScene.Instantiate<Player>();
        player.Team = Team;
        return player;
    }

    // Must be called after the spawned player has entered the scene tree
    // (i.e. after AddChild), since SetController touches nodes Player
    // fetches in _Ready.
    public void AttachController()
    {
        player.SetController(controller);
    }

    public void ClearPlayer()
    {
        if (player == null)
        {
            GD.Print("No player to remove");
            return;
        }
        player.RemoveChild(controller);
        player.Retire();
        player.QueueFree();
        player = null;
    }
}
