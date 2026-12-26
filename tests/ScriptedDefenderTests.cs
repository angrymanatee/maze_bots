using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ScriptedDefenderTests
{
    private const int LayoutCount = 20;

    /// Puts the round on a seeded layout, moving the players as MapBase would.
    private static void UseLayout(ChaseWorld chase, int seed)
    {
        LayoutSample layout = LayoutSamplerTests.SampleChase(seed);
        chase.Game.GetNode<Node3D>("RunnerSpawn").GlobalPosition = layout.SpawnPosition;
        chase.Game.GetNode<Node3D>("DefenderSpawn").GlobalTransform =
            new Transform3D(new Basis(Vector3.Up, layout.DefenderYaw), layout.DefenderPosition.Value);
        chase.Goal.GlobalPosition = layout.GoalPosition;
        chase.Reset();
    }

    private static Vector3 FarFrom(Vector3 goal) =>
        new(goal.X > 0 ? -4.0f : 4.0f, 0, goal.Z > 0 ? -9.0f : 9.0f);

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Chaser_KillsAnIdleRunner_OnEveryLayout()
    {
        using var chase = new ChaseWorld(defender: "chaser");
        for (int seed = 0; seed < LayoutCount; seed++)
        {
            UseLayout(chase, seed);
            GameResult? result = null;
            void OnEnded(GameResult ended, Player _) => result ??= ended;
            chase.Game.GameEnded += OnEnded;
            for (int second = 0; second < 15 && result is null; second++)
            {
                await chase.World.Seconds(1.0f);
            }
            chase.Game.GameEnded -= OnEnded;

            AssertThat(result).OverrideFailureMessage($"layout {seed}: {result}").IsEqual(GameResult.Died);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Guard_StaysNearTheGoal_WhileTheRunnerIsFar()
    {
        using var chase = new ChaseWorld(defender: "guard");
        for (int seed = 0; seed < LayoutCount; seed++)
        {
            UseLayout(chase, seed);
            chase.Game.Runner.GlobalPosition = FarFrom(chase.Goal.GlobalPosition);
            await chase.World.Seconds(5.0f);

            float distance = chase.Game.Defender.GlobalPosition.DistanceTo(chase.Goal.GlobalPosition);
            AssertThat(distance).OverrideFailureMessage($"layout {seed}: {distance} m").IsBetween(0.75f, 2.5f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Guard_KillsARunnerThatStopsNearTheGoal()
    {
        using var chase = new ChaseWorld(defender: "guard");
        bool died = false;
        chase.Game.GameEnded += (result, _) => died |= result == GameResult.Died;

        chase.Game.Runner.GlobalPosition = chase.Goal.GlobalPosition + new Vector3(3, 0, 1);
        await chase.World.Seconds(6.0f);

        AssertThat(died).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Guard_ReturnsAfterTheRunnerLeaves()
    {
        using var chase = new ChaseWorld(defender: "guard");
        Vector3 goal = chase.Goal.GlobalPosition;
        chase.Game.Runner.GlobalPosition = goal + new Vector3(3.5f, 0, 1.5f);
        await chase.World.Seconds(0.9f);
        chase.Game.Runner.GlobalPosition = new Vector3(0, 0, 9);
        await chase.World.Seconds(4.0f);

        AssertThat(chase.Game.Defender.GlobalPosition.DistanceTo(goal)).IsBetween(0.75f, 2.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Chaser_HoldsEachCommandForEightTicks()
    {
        using var chase = new ChaseWorld(defender: "chaser");
        var chaser = (ScriptedController)chase.Controllers[1];
        int before = chaser.Decisions;

        await chase.World.Ticks(80);

        AssertThat(chaser.Decisions - before).IsBetween(9, 11);
    }
}
