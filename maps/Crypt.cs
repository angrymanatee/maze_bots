using System;
using System.IO;
using System.Linq;
using Godot;

namespace MazeBots;

/// Plays one generated level after another, or a batch of them: see CryptBatch.
///
/// Outside a batch, each level's knobs and layout come from a single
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
    private CryptBatch batch;
    private string bot;
    private CryptJob builtFor;
    private CryptLevel level;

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
        try
        {
            batch = CryptBatch.FromArguments(OS.GetCmdlineUserArgs(), game.Config.Rules, game.ConfigPath);
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            GD.PrintErr($"Crypt: {error.Message}");
            GetTree().Quit(1);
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

    /// Starts the next run, or quits if the batch has none left.
    public void Reset()
    {
        if (batch is null)
        {
            StartRandomLevel();
            return;
        }
        // Left uncaught, Godot would log the error and then sit there forever with no run to play.
        try
        {
            if (batch.Next())
            {
                StartBatchRun();
            }
            else
            {
                // Godot can crash while shutting down C# if many dropped objects, such as ray
                // queries, are still waiting to be cleaned up.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GetTree().Quit();
            }
        }
        catch (Exception error)
        {
            StopBatch(error);
        }
    }

    private void StopBatch(Exception error)
    {
        GD.PrintErr($"Crypt: level {batch.Job.LevelId}, run {batch.RunSeed}: {error}");
        GetTree().Quit(1);
    }

    private void StartBatchRun()
    {
        CryptJob job = batch.Job;
        if (job.Bot != bot)
        {
            bot = job.Bot;
            game.UseHero(ControllerSelection.HeroScene(bot));
        }
        // The physics engine resolves crowded contacts in an order that depends on everything it
        // has simulated before. In a new world each run comes out the same whatever ran first.
        if (builtFor is not null)
        {
            game.LeaveWorld();
            GetViewport().World3D = new World3D();
        }
        if (job != builtFor)
        {
            builtFor = job;
            level = CryptGenerator.Generate(job.Knobs, job.LevelSeed, game.Config.Rules);
            BuildWalls(level);
        }
        game.EpisodeSeed = job.LevelSeed;
        game.Begin(level, CryptPlacement.Sample(level, batch.RunSeed));
    }

    private void StartRandomLevel()
    {
        int seed = MapBase.ReadLayoutSeed() ?? LayoutSampler.DeriveSeed(envSeed, episodeIndex++);
        var rng = new Random(CryptGenerator.SeedOf(seed, CryptGenerator.Stream.Knobs));
        CryptKnobs knobs = CryptKnobs.Sample(rng, game.Config.Rules);
        level = CryptGenerator.Generate(knobs, seed, game.Config.Rules);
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
    private void OnGameEnded(GameResult result, Player _winner) => Callable.From(FinishRun).CallDeferred();

    private void FinishRun()
    {
        if (batch is null)
        {
            GD.Print($"Crypt: level {level.Seed} {game.Result}");
        }
        else
        {
            try
            {
                batch.Record(game);
            }
            catch (Exception error)
            {
                StopBatch(error);
                return;
            }
        }
        Reset();
    }
}
