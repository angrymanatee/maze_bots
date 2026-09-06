using System.Collections.Generic;
using Godot;

namespace MazeBots;

[Tool]
public partial class SpikeTrap : Area3D, IResettable
{
    private Vector3 _size = new Vector3(2.0f, 0.5f, 2.0f);

    [Export]
    public Vector3 Size
    {
        get => _size;
        set
        {
            _size = value;
            ApplySize();
        }
    }

    [Export] public float Damage = 1.0f;
    [Export] public float DamageInterval = 0.25f;
    [Export] public float DamageReward = -1.0f;

    private readonly HashSet<Player> occupants = new();
    private Timer damageTimer;

    public override void _Ready()
    {
        base._Ready();
        ApplySize();
        if (Engine.IsEditorHint())
        {
            return;
        }
        damageTimer = GetNode<Timer>("DamageTimer");
        damageTimer.Timeout += OnDamageTimerTimeout;
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is not Player player)
        {
            return;
        }
        occupants.Add(player);
        DamagePlayer(player);
        if (damageTimer.IsStopped())
        {
            damageTimer.Start(DamageInterval);
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is not Player player)
        {
            return;
        }
        occupants.Remove(player);
        if (occupants.Count == 0)
        {
            damageTimer.Stop();
        }
    }

    private void OnDamageTimerTimeout()
    {
        foreach (Player player in occupants)
        {
            DamagePlayer(player);
        }
    }

    private void DamagePlayer(Player player)
    {
        player.Hit(Damage);
        player.AccumulateReward(DamageReward);
    }

    /// Drops all overlap bookkeeping. Required on episode reset because a player that dies
    /// inside the trap is removed with QueueFree(), which does not fire BodyExited -- the
    /// disposed Player would otherwise stay in occupants and be handed to Hit() on the next
    /// damage tick. Safe to call when already empty.
    public void Reset()
    {
        occupants.Clear();
        damageTimer?.Stop();
    }

    private void ApplySize()
    {
        // Resolved on demand rather than cached in _Ready(): on a C# hot-reload, Godot
        // recreates this script instance and restores Size on an already-ready node without
        // calling _Ready() again, so cached fields would still be null here even though the
        // child nodes exist. Same reasoning as Wall.cs.
        var collision = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        var mesh = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
        var sensorBody = GetNodeOrNull<StaticBody3D>("SensorBody");
        var sensorShape = GetNodeOrNull<CollisionShape3D>("SensorBody/CollisionShape3D");
        if (collision == null || mesh == null || sensorBody == null || sensorShape == null)
        {
            return;
        }
        ((BoxShape3D)collision.Shape).Size = _size;
        ((BoxMesh)mesh.Mesh).Size = _size;
        ((BoxShape3D)sensorShape.Shape).Size = _size;

        // Node origin sits on the floor, so lift the box by half its height -- otherwise
        // raising Size.Y buries half the trap, the way Wall.tscn's hardcoded offset does.
        var offset = new Vector3(0.0f, _size.Y / 2.0f, 0.0f);
        collision.Position = offset;
        mesh.Position = offset;
        sensorBody.Position = offset;
    }
}
