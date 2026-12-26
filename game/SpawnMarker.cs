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
        // QueueFree leaves the body in the physics world until the end of the frame, where it
        // would push a new player spawning on the same spot.
        player.CollisionLayer = 0;
        player.QueueFree();
        player = null;
    }
}
