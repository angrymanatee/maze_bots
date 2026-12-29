using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

/// The runner and defender as the Python client sees them.
[TestSuite]
public class ChaseAgentTests
{
    private const int TicksPerDecision = 8;
    private const int Runner = 0;
    private const int Defender = 1;

    private static RLController Agent(ChaseWorld chase, int index) => (RLController)chase.Controllers[index];

    private static float[] Observe(ChaseWorld chase, int index, string key) =>
        (float[])Agent(chase, index).GetObservationDict()[key];

    private static void Act(
        RLController agent, float forward = 0.0f, float strafe = 0.0f, float turn = 0.0f, int attack = 0) =>
        agent.GetNode("RLAgent").Call("set_action", new Godot.Collections.Dictionary
        {
            ["movement"] = new Godot.Collections.Array { forward, strafe },
            ["rotation"] = new Godot.Collections.Array { turn },
            ["attack"] = attack,
        });

    private static string[] ActionKeys(RLController agent) =>
        ((Godot.Collections.Dictionary)agent.GetNode("RLAgent").Call("get_action_space"))
            .Keys.Select(key => key.AsString()).ToArray();

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EachAgent_HasItsOwnPolicySensorsAndAttack()
    {
        using var chase = new ChaseWorld("rl", "rl");

        foreach (int index in new[] { Runner, Defender })
        {
            RLController agent = Agent(chase, index);
            var observation = agent.GetObservationDict();
            AssertThat(observation.Keys.Select(key => key.AsString()).OrderBy(key => key).ToArray())
                .ContainsExactly("goalbearing", "opponent", "rays", "self");
            AssertThat(((float[])observation["rays"]).Length).IsEqual(48);
            AssertThat(((float[])observation["self"]).Length).IsEqual(6);
            AssertThat(((float[])observation["opponent"]).Length).IsEqual(10);
            AssertThat(ActionKeys(agent)).ContainsExactly("movement", "rotation", "attack");
        }
        AssertThat(Agent(chase, Runner).GetNode("RLAgent").Get("policy_name").AsString()).IsEqual("runner");
        AssertThat(Agent(chase, Defender).GetNode("RLAgent").Get("policy_name").AsString()).IsEqual("defender");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EachAgent_SeesFromItsOwnPlace()
    {
        using var chase = new ChaseWorld("rl", "rl");
        Vector3 goal = chase.Goal.GlobalPosition;

        AssertThat(Observe(chase, Runner, "goalbearing")[2]).IsEqualApprox(
            Mathf.Log(1.0f + chase.Game.Runner.GlobalPosition.DistanceTo(goal)), 1e-4f);
        AssertThat(Observe(chase, Defender, "goalbearing")[2]).IsEqualApprox(
            Mathf.Log(1.0f + chase.Game.Defender.GlobalPosition.DistanceTo(goal)), 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void SoloAgent_ObservationsAndActionsUnchanged()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var game = runner.Scene().GetChildren().OfType<GameRunnerBase>().First();
        var agent = (RLController)game.GetChildren().OfType<SpawnMarker>().First().Controller;

        AssertThat(agent.GetObservationDict().Keys.Select(key => key.AsString()).OrderBy(key => key).ToArray())
            .ContainsExactly("goalbearing", "rays");
        AssertThat(ActionKeys(agent)).ContainsExactly("movement", "rotation");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Self_ReportsOwnStateAndTheClock()
    {
        using var chase = new ChaseWorld("rl", "rl");
        chase.Game.Defender.Hit(4.0f);
        AssertThat(Observe(chase, Defender, "self")[0]).IsEqualApprox(0.6f, 1e-5f);
        Act(Agent(chase, Runner), attack: 1);
        await chase.World.Ticks(2);
        chase.Game.Defender.Hit(100.0f);
        await chase.World.Seconds(1.5f);

        float[] runner = Observe(chase, Runner, "self");
        float[] defender = Observe(chase, Defender, "self");
        AssertThat(runner[1]).IsLess(1.0f);
        AssertThat(runner[3]).IsEqual(1.0f);
        AssertThat(runner[4]).IsEqualApprox(1.0f - 1.5f / 30.0f, 0.01f);
        AssertThat(runner[5]).IsEqual(0.0f);
        AssertThat(defender[0]).IsEqual(0.0f);
        AssertThat(defender[3]).IsEqual(0.0f);
        AssertThat(defender[5]).IsEqualApprox(0.5f, 0.05f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task DeadOpponent_LeaksNothing()
    {
        using var chase = new ChaseWorld("rl", "rl");
        AssertThat(Observe(chase, Runner, "opponent")[8]).IsEqual(1.0f);
        chase.Game.Defender.Hit(100.0f);
        await chase.World.Seconds(1.5f);

        float[] opponent = Observe(chase, Runner, "opponent");

        AssertThat(opponent.Take(9).All(value => value == 0.0f)).IsTrue();
        AssertThat(opponent[9]).IsEqualApprox(0.5f, 0.05f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Sensors_FollowTheNewPlayersAfterAReset()
    {
        using var chase = new ChaseWorld("rl", "rl");
        chase.Reset();
        chase.Game.Defender.Hit(5.0f);

        AssertThat(Observe(chase, Runner, "opponent")[7]).IsEqualApprox(0.5f, 1e-5f);
        AssertThat(Observe(chase, Defender, "self")[0]).IsEqualApprox(0.5f, 1e-5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Attack_UsesTheWeaponInTheRolesConfig()
    {
        using var chase = new ChaseWorld("rl", "rl");
        chase.Game.Defender.GlobalPosition = new Vector3(0, 0, 9);
        chase.Game.Runner.GlobalPosition = new Vector3(0, 0, 8);
        chase.Game.Defender.GlobalRotation = Vector3.Zero;
        Act(Agent(chase, Defender), attack: 1);
        await chase.World.Ticks(10);
        AssertThat(chase.Game.Runner.HealthFraction).IsEqualApprox(0.6f, 1e-5f);

        chase.Game.Config = chase.Game.Config with
        {
            Defender = chase.Game.Config.Defender with { Attack = Action.Ranged, Ammo = 5 },
        };
        chase.Reset();
        Act(Agent(chase, Defender), attack: 1);
        await chase.World.Ticks(2);

        AssertThat(chase.Game.Defender.RangedAttack.CurrentAmmo).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task NoAttack_DoesNothing()
    {
        using var chase = new ChaseWorld("rl", "rl");
        Act(Agent(chase, Runner), attack: 0);
        await chase.World.Ticks(10);

        AssertThat(chase.Game.Runner.AmmoFraction).IsEqual(1.0f);
        AssertThat(chase.Game.Runner.CooldownFraction).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Rewards_SumToZeroEveryDecision()
    {
        using var chase = new ChaseWorld("rl", "rl");
        var rng = new Random(0);
        float Next() => (float)(rng.NextDouble() * 2.0 - 1.0);
        int decisionsWithReward = 0;
        bool roundEnded = false;
        chase.Game.GameEnded += (_, _) => roundEnded = true;

        for (int decision = 0; decision < 200; decision++)
        {
            foreach (int index in new[] { Runner, Defender })
            {
                Act(Agent(chase, index), Next(), Next(), Next());
            }
            if (decision == 40)
            {
                chase.Game.Defender.Hit(100.0f);
            }
            if (decision == 120)
            {
                chase.Game.Runner.Hit(100.0f);
            }
            await chase.World.Ticks(TicksPerDecision);

            float runner = Agent(chase, Runner).PopReward();
            float defender = Agent(chase, Defender).PopReward();
            AssertThat(Mathf.Abs(runner + defender)).IsLess(1e-5f);
            decisionsWithReward += runner != 0.0f ? 1 : 0;
        }

        AssertThat(roundEnded).IsTrue();
        AssertThat(decisionsWithReward).IsGreater(150);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void DefenderShaping_FollowsTheRunnersDistance()
    {
        using var chase = new ChaseWorld("rl", "rl");
        RLController runner = Agent(chase, Runner), defender = Agent(chase, Defender);
        runner.PopReward();
        defender.PopReward();
        float standingStill = defender.PopReward();

        chase.Game.Defender.GlobalPosition += new Vector3(2, 0, 4);
        AssertThat(defender.PopReward()).IsEqualApprox(standingStill, 1e-5f);

        runner.PopReward();
        chase.Game.Runner.GlobalPosition += (chase.Goal.GlobalPosition - chase.Game.Runner.GlobalPosition) * 0.25f;
        float approaching = runner.PopReward();
        AssertThat(approaching).IsGreater(1.0f);
        AssertThat(defender.PopReward()).IsEqualApprox(-approaching, 1e-5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public async Task Reset_ForgetsTheLastAction()
    {
        using var chase = new ChaseWorld("rl", "rl");
        Act(Agent(chase, Runner), forward: 1.0f, attack: 1);
        Act(Agent(chase, Defender), forward: 1.0f, attack: 1);

        chase.Reset();
        await chase.World.Ticks(3);

        foreach (Player player in new[] { chase.Game.Runner, chase.Game.Defender })
        {
            AssertThat(player.CooldownFraction).IsEqual(0.0f);
            AssertThat(player.AmmoFraction).IsEqual(1.0f);
            AssertThat(new Vector2(player.Velocity.X, player.Velocity.Z).Length()).IsEqual(0.0f);
        }
    }
}
