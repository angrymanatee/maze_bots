using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ChaseGameTests
{
    private static GameResult? WatchResult(ChaseGame game, System.Action body)
    {
        GameResult? result = null;
        void OnEnded(GameResult ended, Player _) => result = ended;
        game.GameEnded += OnEnded;
        body();
        game.GameEnded -= OnEnded;
        return result;
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Start_AppliesRolesAndTeams()
    {
        using var chase = new ChaseWorld();

        AssertThat(chase.Game.Runner.Team).IsEqual(Team.A);
        AssertThat(chase.Game.Defender.Team).IsEqual(Team.B);
        AssertThat(chase.Game.Runner.RangedAttack.CurrentAmmo).IsEqual(8);
        AssertThat(chase.Game.Defender.MeleeAttack.Damage).IsEqual(4.0f);
        AssertThat(chase.Game.TimeRemaining).IsBetween(29.0f, 30.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task RunnerReachesGoal_Won()
    {
        using var chase = new ChaseWorld();
        GameResult? result = null;
        chase.Game.GameEnded += (ended, _) => result = ended;

        chase.Game.Runner.GlobalPosition = chase.Goal.GlobalPosition;
        await chase.World.Ticks(5);

        AssertThat(result).IsEqual(GameResult.Won);
        AssertThat(chase.Controllers[0].reward).IsEqual(10.0f);
        AssertThat(chase.Controllers[1].reward).IsEqual(-10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task DefenderEntersGoal_NothingHappens()
    {
        using var chase = new ChaseWorld();
        bool ended = false;
        chase.Game.GameEnded += (_, _) => ended = true;

        chase.Game.Defender.GlobalPosition = chase.Goal.GlobalPosition;
        await chase.World.Ticks(10);

        AssertThat(ended).IsFalse();
        AssertThat(chase.Controllers[1].reward).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RunnerDies_Died()
    {
        using var chase = new ChaseWorld();

        GameResult? result = WatchResult(chase.Game, () => chase.Game.Runner.Hit(100.0f));

        AssertThat(result).IsEqual(GameResult.Died);
        AssertThat(chase.Controllers[0].reward).IsEqual(-10.0f);
        AssertThat(chase.Controllers[1].reward).IsEqual(10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task TimeRunsOut_Defended()
    {
        using var chase = new ChaseWorld();
        chase.Game.Config = chase.Game.Config with { RoundSeconds = 1.0f };
        ((MapBase)chase.World.Root).Reset();
        GameResult? result = null;
        chase.Game.GameEnded += (ended, _) => result = ended;

        await chase.World.Seconds(1.2f);

        AssertThat(result).IsEqual(GameResult.Defended);
        AssertThat(chase.Controllers[0].reward).IsEqual(-10.0f);
        AssertThat(chase.Controllers[1].reward).IsEqual(10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task DefenderDies_RoundContinues_AndItRespawns()
    {
        using var chase = new ChaseWorld();
        Player defender = chase.Game.Defender;
        bool ended = false;
        chase.Game.GameEnded += (_, _) => ended = true;

        defender.Hit(100.0f);
        AssertThat(chase.Game.RespawnFraction).IsEqualApprox(1.0f, 0.01f);
        await chase.World.Seconds(1.5f);
        AssertThat(defender.Alive).IsFalse();
        AssertThat(chase.Game.RespawnFraction).IsEqualApprox(0.5f, 0.05f);
        await chase.World.Seconds(1.6f);

        AssertThat(ended).IsFalse();
        AssertThat(chase.Game.Defender).IsEqual(defender);
        AssertThat(defender.Alive).IsTrue();
        AssertThat(chase.Game.RespawnFraction).IsEqual(0.0f);
        Vector3 position = defender.GlobalPosition;
        AssertThat(LayoutSampler.IsClear(position, chase.Game.Layout.Obstacles, 0.45f)).IsTrue();
        AssertThat(position.DistanceTo(chase.Goal.GlobalPosition)).IsGreaterEqual(3.95f);
        AssertThat(position.DistanceTo(chase.Game.Runner.GlobalPosition)).IsGreaterEqual(4.95f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void BothDieTogether_EndsOnceAsDied()
    {
        foreach (bool runnerFirst in new[] { true, false })
        {
            using var chase = new ChaseWorld();
            Player runner = chase.Game.Runner, defender = chase.Game.Defender;
            int endings = 0;
            GameResult? result = null;
            chase.Game.GameEnded += (ended, _) =>
            {
                endings++;
                result = ended;
            };

            (runnerFirst ? runner : defender).Hit(100.0f);
            (runnerFirst ? defender : runner).Hit(100.0f);

            AssertThat(endings).IsEqual(1);
            AssertThat(result).IsEqual(GameResult.Died);
            AssertThat(chase.Game.Defender.Alive).IsTrue();
            AssertThat(chase.Game.RespawnFraction).IsEqual(0.0f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task RoundEndingWhileTheDefenderIsDead_NextRoundIsClean()
    {
        using var chase = new ChaseWorld();
        chase.Game.Defender.Hit(100.0f);
        await chase.World.Seconds(1.0f);
        chase.Game.Runner.Hit(100.0f);
        Vector3 start = chase.Game.Defender.GlobalPosition;

        AssertThat(chase.Game.Runner.Alive).IsTrue();
        AssertThat(chase.Game.Defender.Alive).IsTrue();
        await chase.World.Seconds(3.0f);

        // The previous round's respawn would have teleported it by now.
        AssertThat(chase.Game.Defender.GlobalPosition.DistanceTo(start)).IsLess(0.1f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Reset_RemovesShotsInFlight()
    {
        using var chase = new ChaseWorld();
        chase.Game.Runner.RangedAttack.Run();
        AssertThat(chase.World.Root.GetTree().GetNodesInGroup(Projectile.Group).Count).IsEqual(1);

        ((MapBase)chase.World.Root).Reset();
        await chase.World.Ticks(2);

        AssertThat(chase.World.Root.GetTree().GetNodesInGroup(Projectile.Group).Count).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task HitsGiveNoReward()
    {
        using var chase = new ChaseWorld();
        Player runner = chase.Game.Runner, defender = chase.Game.Defender;
        runner.GlobalTransform = new Transform3D(Basis.Identity, new Vector3(0, 0, 9));
        defender.GlobalPosition = new Vector3(0, 0, 7);
        runner.RangedAttack.Team = Team.A;

        runner.RangedAttack.Run();
        await chase.World.Seconds(0.5f);

        AssertThat(defender.Health.CurrentHealth).IsEqual(8.0f);
        AssertThat(chase.Controllers[0].reward).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void TimeFraction_IsStillCorrectWhenPlayersHearTheRoundEnded()
    {
        using var chase = new ChaseWorld();
        var recorder = new TimeRecorder { Game = chase.Game };
        chase.Game.Runner.SetController(recorder);

        chase.Game.Runner.Hit(100.0f);

        AssertThat(recorder.TimeFraction).IsGreater(0.9f);
        recorder.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ControllersSurviveRoundsInOrder()
    {
        using var chase = new ChaseWorld();
        ControllerBase[] before = chase.Controllers;

        for (int round = 0; round < 3; round++)
        {
            chase.Game.Runner.Hit(100.0f);
        }

        AssertThat(chase.Controllers).ContainsExactly(before);
        AssertThat(before[0].GetParent()).IsEqual(chase.Game.Runner);
        AssertThat(before[1].GetParent()).IsEqual(chase.Game.Defender);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void HUD_SubscribesOnce()
    {
        using var chase = new ChaseWorld();
        for (int round = 0; round < 5; round++)
        {
            ((MapBase)chase.World.Root).Reset();
        }
        var hud = chase.Game.GetNode<HUD>("HUD");
        int updatesBefore = hud.ResultUpdates;

        chase.Game.Runner.Hit(100.0f);

        AssertThat(hud.ResultUpdates - updatesBefore).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task EveryBlock_StopsAShot()
    {
        using var chase = new ChaseWorld();
        Rect2[] cover = chase.Game.Layout.Obstacles;
        AssertThat(cover.Length).IsEqual(3);
        Player runner = chase.Game.Runner, defender = chase.Game.Defender;
        runner.RangedAttack.Team = Team.A;
        foreach (Rect2 block in cover)
        {
            Vector2 centre = block.GetCenter();
            runner.GlobalTransform = new Transform3D(Basis.Identity, new Vector3(centre.X, 0, centre.Y + 2));
            defender.GlobalPosition = new Vector3(centre.X, 0, centre.Y - 2);
            runner.RangedAttack.Run();
            await chase.World.Seconds(0.6f);
        }

        AssertThat(defender.Health.CurrentHealth).IsEqual(10.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PlayersLookDifferent()
    {
        using var chase = new ChaseWorld();
        Color ColourOf(Player player) =>
            ((StandardMaterial3D)player.GetNode<MeshInstance3D>("Body").GetActiveMaterial(0)).AlbedoColor;

        AssertThat(ColourOf(chase.Game.Runner)).IsNotEqual(ColourOf(chase.Game.Defender));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void HUD_ShowsTheNewRunnersHealthAfterADeath()
    {
        using var chase = new ChaseWorld();

        chase.Game.Runner.Hit(12.0f);

        AssertThat(chase.Game.GetNode<Label>("HUD/Margin/VBox/HealthLabel").Text).IsEqual("Health: 10/10");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task OutgoingRunner_CannotShootIntoTheNextRound()
    {
        using var chase = new ChaseWorld();
        var trigger = new StubController();
        chase.Game.Runner.SetController(trigger);
        bool ended = false;
        // Runs after the reset, in the tick where the old runner would still act.
        chase.Game.GameEnded += (_, _) =>
        {
            ended = true;
            trigger.Next = new Command(action: Action.Ranged);
        };

        chase.Game.Runner.GlobalPosition = chase.Goal.GlobalPosition;
        for (int tick = 0; tick < 10; tick++)
        {
            await chase.World.Ticks(1);
            AssertThat(chase.World.Root.GetTree().GetNodesInGroup(Projectile.Group).Count).IsEqual(0);
        }

        AssertThat(ended).IsTrue();
    }
}

public partial class TimeRecorder : ControllerBase
{
    public ChaseGame Game;
    public float TimeFraction = -1.0f;

    public override void OnGameEnded(GameResult result, Player winner) => TimeFraction = Game.TimeFraction;
}
