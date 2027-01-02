using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

/// One hero (Team.A) against the enemies of a generated level (Team.B). The hero wins by
/// killing the elite and then reaching the exit.
///
/// Only the enemies in the hero's room are awake. The rest stand still and can't be hurt, so
/// they can't be picked off from a doorway, and they cost almost no simulation time.
public partial class CryptGame : GameRunnerBase
{
    /// How close the hero's centre must come to take a pickup or use the exit.
    private const float ReachDistance = 0.7f;

    private static readonly Dictionary<EnemyKind, StandardMaterial3D> EnemyMaterials = new()
    {
        [EnemyKind.Swarmer] = new() { AlbedoColor = Colors.Orange },
        [EnemyKind.Shooter] = new() { AlbedoColor = Colors.DodgerBlue },
        [EnemyKind.Brute] = new() { AlbedoColor = Colors.Crimson },
        [EnemyKind.Elite] = new() { AlbedoColor = Colors.DarkViolet },
    };

    private static readonly StandardMaterial3D HealingMaterial = new() { AlbedoColor = Colors.LimeGreen };
    private static readonly StandardMaterial3D ExitLockedMaterial = new() { AlbedoColor = Colors.DimGray };
    private static readonly StandardMaterial3D ExitOpenMaterial = new() { AlbedoColor = Colors.LimeGreen };

    private readonly List<(Player Player, EnemyPlacement Start)> enemies = new();
    private readonly List<(MeshInstance3D Mesh, Vector2 Position)> healing = new();
    private MeshInstance3D exitMesh;

    /// Null only while the game is quitting because its settings were invalid.
    public CryptConfig Config { get; private set; }

    public string ConfigPath { get; private set; }

    /// Null until the map begins the first run.
    public CryptLevel Level { get; private set; }

    private CryptPlacement placement;

    public Player Hero { get; private set; }

    /// The room whose enemies are awake.
    public int HeroRoom { get; private set; }

    public bool ExitOpen { get; private set; }

    /// Measurements of the current run.
    public CryptRunStats Stats { get; private set; }

    public IEnumerable<Player> Enemies => enemies.Select(enemy => enemy.Player);

    // Before the spawn marker is ready, since that is when it creates its controller.
    public override void _EnterTree()
    {
        base._EnterTree();
        SpawnMarker spawn = HeroSpawn;
        try
        {
            string[] args = OS.GetCmdlineUserArgs();
            ControllerSelection.RequireValues(args);
            spawn.ControllerScene = GD.Load<PackedScene>(
                ControllerSelection.Resolve(args, ControllerSelection.Hero, clientAttached: false));
            var source = new ConfigSource("res://configs/crypt.cfg", "--crypt-config=");
            Config = CryptConfig.Load(source);
            ConfigPath = source.ResolvedPath;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            GD.PrintErr($"Crypt: {error.Message}");
            spawn.ControllerScene = GD.Load<PackedScene>(ControllerSelection.IdleScene);
            GetTree().Quit(1);
        }
    }

    public override void _Ready()
    {
        if (Config is null)
        {
            return;
        }
        base._Ready();
        GetNode<HUD>("HUD").HideAmmo();
    }

    /// Pickups still on the floor of a room.
    public IEnumerable<Vector2> HealingIn(int room) => healing
        .Select(pickup => pickup.Position)
        .Where(Level.Rooms[room].Floor.HasPoint);

    /// Changes who plays the hero, from the next Begin.
    public void UseHero(string controllerScene) =>
        HeroSpawn.UseController(GD.Load<PackedScene>(controllerScene));

    /// Takes everyone and everything that moves out of the world at once, rather than at the end
    /// of the frame. For a map about to swap in a new physics world: call Begin next.
    public void LeaveWorld()
    {
        IEnumerable<Node> movers = GetTree().GetNodesInGroup(Projectile.Group).Concat(Enemies);
        foreach (Node mover in (Hero is null ? movers : movers.Append(Hero)).ToArray())
        {
            mover.GetParent()?.RemoveChild(mover);
            mover.QueueFree();
        }
        enemies.Clear();
    }

    /// Starts a run. The map must already have built the level's walls and cover.
    public void Begin(CryptLevel level, CryptPlacement placement)
    {
        Level = level;
        this.placement = placement;
        Reset();
    }

    /// Restarts the current run from its first tick. Does nothing before the first Begin.
    public override void Reset()
    {
        if (Level is null)
        {
            return;
        }
        foreach (Projectile projectile in GetTree().GetNodesInGroup(Projectile.Group).OfType<Projectile>())
        {
            projectile.Cancel();
        }
        ClearLevel();

        TimeLimitSeconds = Config.RoundSeconds;
        HeroSpawn.GlobalTransform = new Transform3D(
            new Basis(Vector3.Up, placement.HeroYaw), OnFloor(placement.Hero));
        base.Reset();
        Hero.Died += OnHeroDied;
        HeroRoom = CryptLevel.StartRoom;
        Stats = new CryptRunStats(
            Level.Rooms.Length, Config.Hero.Health, 1.0f / Engine.PhysicsTicksPerSecond);
        // Bound to this run's own objects, in case the old hero still has a hit coming.
        CryptRunStats stats = Stats;
        Hero.Health.HealthChanged += (current, _) => stats.HealthChanged(HeroRoom, current);

        foreach (EnemyPlacement start in placement.Enemies)
        {
            enemies.Add((SpawnEnemy(start), start));
        }
        foreach (Vector2 position in Level.Rooms.SelectMany(room => room.Healing))
        {
            healing.Add((AddMarker(new SphereMesh { Radius = 0.25f, Height = 0.5f }, HealingMaterial, position), position));
        }
        ExitOpen = false;
        exitMesh = AddMarker(
            new TorusMesh { InnerRadius = 0.5f, OuterRadius = 0.7f }, ExitLockedMaterial, Level.Exit);
        if (HeroSpawn.Controller is CryptHeroController scripted)
        {
            scripted.Enter(this);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Level is null || Result != GameResult.InProgress)
        {
            return;
        }
        var position = new Vector2(Hero.GlobalPosition.X, Hero.GlobalPosition.Z);
        int room = Level.RoomAt(position, HeroRoom);
        if (room != HeroRoom)
        {
            HeroRoom = room;
            WakeOnlyHeroRoom();
        }
        Stats.Tick(HeroRoom);
        TakeHealing(position);
        if (ExitOpen && position.DistanceTo(Level.Exit) <= ReachDistance)
        {
            EndRound(GameResult.Won, Hero);
        }
    }

    protected override void ConfigurePlayer(SpawnMarker spawn, Player player)
    {
        Hero = player;
        player.Configure(Config.Hero);
    }

    private SpawnMarker HeroSpawn => GetNode<SpawnMarker>("HeroSpawn");

    private static Vector3 OnFloor(Vector2 position) => new(position.X, 0.0f, position.Y);

    private Player SpawnEnemy(EnemyPlacement start)
    {
        Player enemy = HeroSpawn.PlayerScene.Instantiate<Player>();
        enemy.Team = Team.B;
        // Positioned before AddChild, for the reason given in GameRunnerBase.Reset.
        enemy.Transform = new Transform3D(new Basis(Vector3.Up, start.Yaw), OnFloor(start.Position));
        AddChild(enemy);
        enemy.Configure(Config.StatsOf(start.Kind, Level.Knobs.EliteStrength));
        enemy.GetNode<MeshInstance3D>("Body").MaterialOverride = EnemyMaterials[start.Kind];

        var controller = new CryptEnemyController();
        enemy.SetController(controller);
        // Only evaluates rewards, which scripted enemies don't have.
        controller.SetPhysicsProcess(false);
        controller.Enter(Level.Rooms[start.Room], enemy, Hero);
        enemy.Asleep = true;

        CryptRunStats stats = Stats;
        enemy.Died += _ => stats.Rooms[start.Room].Kills++;
        // An attack reports a hit just after landing it, so after any death it caused.
        enemy.MeleeAttack.Reward += (_, _) => stats.LastAttacker = start.Kind;
        enemy.RangedAttack.Reward += (_, _) => stats.LastAttacker = start.Kind;
        if (start.Kind == EnemyKind.Elite)
        {
            enemy.Died += OnEliteDied;
        }
        return enemy;
    }

    /// Enemies go back to where they began, at full health, as they fall asleep. One left in a
    /// doorway would block it for good, since it can't be hurt until the hero gets past. And
    /// without the healing, a hero could wear a room down safely by stepping in and out.
    private void WakeOnlyHeroRoom()
    {
        foreach ((Player enemy, EnemyPlacement start) in enemies.Where(enemy => enemy.Player.Alive))
        {
            bool awake = start.Room == HeroRoom;
            if (!awake && !enemy.Asleep)
            {
                enemy.GlobalTransform = new Transform3D(
                    new Basis(Vector3.Up, start.Yaw), OnFloor(start.Position));
                enemy.Heal(float.PositiveInfinity);
            }
            enemy.Asleep = !awake;
        }
    }

    /// A hero at full health leaves the pickup for later.
    private void TakeHealing(Vector2 position)
    {
        int index = Hero.Alive && Hero.HealthFraction < 1.0f
            ? healing.FindIndex(pickup => pickup.Position.DistanceTo(position) <= ReachDistance)
            : -1;
        if (index >= 0)
        {
            Hero.Heal(Config.HealAmount);
            Stats.Rooms[HeroRoom].HealingUsed++;
            healing[index].Mesh.QueueFree();
            healing.RemoveAt(index);
        }
    }

    private MeshInstance3D AddMarker(Mesh mesh, Material material, Vector2 position)
    {
        var marker = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Position = OnFloor(position) + Vector3.Up * 0.3f,
        };
        AddChild(marker);
        return marker;
    }

    private void ClearLevel()
    {
        foreach ((Player enemy, _) in enemies)
        {
            enemy.Retire();
            enemy.QueueFree();
        }
        enemies.Clear();
        foreach ((MeshInstance3D mesh, _) in healing)
        {
            mesh.QueueFree();
        }
        healing.Clear();
        exitMesh?.QueueFree();
        exitMesh = null;
    }

    private void OnHeroDied(Player hero) => EndRound(GameResult.Died, null);

    private void OnEliteDied(Player elite)
    {
        ExitOpen = true;
        exitMesh.MaterialOverride = ExitOpenMaterial;
    }
}
