using System;
using System.Linq;
using Godot;

namespace MazeBots;

/// Plays one generated level after another. Each level's knobs and layout come from a single
/// seed, which is printed: pass it back as `--layout-seed=` to play that level again.
public partial class Crypt : Node3D, IResettable
{
    /// Low enough for the tilted camera to see over, and too high to walk or shoot over.
    private const float WallHeight = 1.2f;

    private static readonly PackedScene WallScene =
        GD.Load<PackedScene>("res://terrain/components/Wall.tscn");

    private CryptGame game;
    private Node3D walls;
    private Node3D camera;
    private int envSeed;
    private int episodeIndex;

    public override void _Ready()
    {
        base._Ready();
        game = GetNode<CryptGame>("CryptGame");
        walls = GetNode<Node3D>("Walls");
        camera = GetNode<Node3D>("Camera");
        if (game.Config is null)
        {
            return;
        }
        envSeed = MapBase.ReadEnvSeed();
        game.GameEnded += OnGameEnded;
        Reset();
    }

    public override void _Process(double delta)
    {
        if (game.Hero is not null)
        {
            camera.GlobalPosition = game.Hero.GlobalPosition;
        }
    }

    /// Builds the next level and starts it.
    public void Reset()
    {
        int seed = MapBase.ReadLayoutSeed() ?? LayoutSampler.DeriveSeed(envSeed, episodeIndex++);
        var rng = new Random(CryptGenerator.SeedOf(seed, CryptGenerator.Stream.Knobs));
        CryptKnobs knobs = CryptKnobs.Sample(rng, game.Config.Rules);
        CryptLevel level = CryptGenerator.Generate(knobs, seed, game.Config.Rules);
        GD.Print($"Crypt: level {seed}, {knobs}");

        BuildWalls(level);
        game.EpisodeSeed = seed;
        game.Begin(level, CryptPlacement.Sample(level, runSeed: 0));
    }

    private void BuildWalls(CryptLevel level)
    {
        // Freed at once: the old level's walls would still be solid until the end of the frame.
        foreach (Node wall in walls.GetChildren())
        {
            wall.Free();
        }
        foreach (Rect2 block in level.Walls.Concat(level.Rooms.SelectMany(room => room.Cover)))
        {
            Vector2 centre = block.GetCenter();
            Wall wall = WallScene.Instantiate<Wall>();
            wall.Size = new Vector3(block.Size.X, WallHeight, block.Size.Y);
            // A wall's box is centred 1.5 m above its origin.
            wall.Position = new Vector3(centre.X, WallHeight / 2.0f - 1.5f, centre.Y);
            walls.AddChild(wall);
        }
    }

    // Deferred because a round can end inside a collision callback, where the physics world
    // can't be rebuilt.
    private void OnGameEnded(GameResult result, Player _winner)
    {
        GD.Print($"Crypt: level {game.Level.Seed} {result}");
        Callable.From(Reset).CallDeferred();
    }
}
