using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class RLController : ControllerBase, IRoundBound
{
    /// Runtime-only: prints one line per action pull and one per observation pull to the
    /// Godot console. Defaults false so headless training doesn't flood stdout.
    [Export] public bool DebugLog = false;

    /// Whether the agent has an `attack` action (0 or 1). The weapon is the one in its role's
    /// config, so it can't disagree with what the player is allowed to use.
    [Export] public bool CanAttack = false;

    private Node rlAgentNode;
    private bool done;
    private Godot.Collections.Dictionary pendingInfo;

    public override void _Ready()
    {
        base._Ready();
        DebugLog = RLConfig.GetBool("rl_controller", "debug_log", DebugLog);
        rlAgentNode = GetNode("RLAgent");
        rlAgentNode.Call("init_bridge", Callable.From(GetObservationDict), Callable.From(PopReward), Callable.From(PopDone), Callable.From(GetInfo), CanAttack);
    }

    /// Forgets the last action, which would otherwise play on into the new round until the next
    /// decision and could spend a shot. Solo maps never call this.
    public void BindRound(ChaseGame game, Player self, Player opponent) =>
        rlAgentNode.Call("set_action", new Godot.Collections.Dictionary());

    public override void OnGameEnded(GameResult result, Player winner)
    {
        done = true;
        // Captured now because MapBase resets the round as soon as this cascade finishes, so
        // by the time Sync asks, the sensors already see the next episode. The first result
        // wins: a death is reported by Player and then again by GameRunnerBase.
        pendingInfo ??= new Godot.Collections.Dictionary
        {
            ["outcome"] = result.ToString(),
            ["TimeLimit.truncated"] = EpisodeOutcome.IsTimeLimit(result),
            ["terminal_observation"] = GetObservationDict(),
        };
    }

    /// How the last episode ended, or empty if none ended since the previous PopDone. The key
    /// names are the ones Stable-Baselines3 looks for.
    ///
    /// Only PopDone clears it: Sync's reply to a reset sends info but not done, so clearing it
    /// here would leave the next step reporting an episode end with no outcome.
    public Godot.Collections.Dictionary GetInfo() => pendingInfo ?? new Godot.Collections.Dictionary();

    public bool PopDone()
    {
        bool value = done;
        done = false;
        pendingInfo = null;
        return value;
    }

    /// Only this agent's own sensors: another agent's are in the same group.
    public IEnumerable<Observation> CollectObservations() =>
        GetTree().GetNodesInGroup("observation")
            .Where(IsAncestorOf)
            .OfType<IObservation>()
            .Select(o => o.GetObservation());

    public Godot.Collections.Dictionary GetObservationDict()
    {
        var dict = new Godot.Collections.Dictionary();
        var logParts = DebugLog ? new List<string>() : null;
        foreach (Observation observation in CollectObservations())
        {
            string key = observation.Kind.ToString().ToLowerInvariant();
            dict[key] = observation.Values;
            logParts?.Add($"{key}=[{string.Join(",", observation.Values.Select(v => v.ToString("F2")))}]");
        }

        if (DebugLog)
        {
            LogDebug("observation", string.Join(" ", logParts));
        }

        return dict;
    }

    // sync.gd calls this once per agent decision step (via _get_reward_from_agents ->
    // agent.get_reward()), so this is the agent's MDP transition boundary and the only
    // correct place to evaluate per-decision reward terms.
    public float PopReward()
    {
        EvaluateDecisionRewards();
        float value = reward;
        reward = 0.0f;
        return value;
    }

    public override Command GetCommand()
    {
        var action = (Godot.Collections.Dictionary)rlAgentNode.Call("get_last_action");
        if (!action.ContainsKey("movement"))
        {
            return new Command();
        }

        var movement = (Godot.Collections.Array)action["movement"];
        float forward = (float)movement[0];
        float strafe = (float)movement[1];

        // The controller is a child of Player, so its basis is the player's. Godot forward
        // is -Z. This is the single body->world conversion in the codebase: Command.direction
        // stays world-frame so ManualController and Player are untouched by the frame change.
        Vector3 worldDirection = GlobalTransform.Basis * new Vector3(strafe, 0f, -forward);

        float turn = 0.0f;
        if (action.ContainsKey("rotation"))
        {
            turn = (float)((Godot.Collections.Array)action["rotation"])[0];
        }

        Action attack = Action.None;
        if (CanAttack && action.ContainsKey("attack") && (int)action["attack"] == 1)
        {
            attack = GetParent<Player>().RoleAttack ?? Action.None;
        }

        if (DebugLog)
        {
            LogDebug("action", $"movement=({forward:F2},{strafe:F2}) rotation={turn:F2} attack={attack}");
        }

        return new Command(worldDirection, attack, turn);
    }

    private void LogDebug(string label, string details) =>
        GD.Print($"[RLController t={Time.GetTicksMsec() / 1000.0:F3}s pos={GlobalPosition}] {label}: {details}");
}
