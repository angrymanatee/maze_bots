using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class RLController : ControllerBase
{
    private Node rlAgentNode;
    private bool done;

    public override void _Ready()
    {
        base._Ready();
        rlAgentNode = GetNode("RLAgent");
        rlAgentNode.Call("init_bridge", Callable.From(GetObservationDict), Callable.From(PopReward), Callable.From(PopDone));
    }

    public override void OnGameEnded(GameResult result, Player winner) => done = true;

    public bool PopDone()
    {
        bool value = done;
        done = false;
        return value;
    }

    public IEnumerable<Observation> CollectObservations() =>
        GetTree().GetNodesInGroup("observation").OfType<IObservation>().Select(o => o.GetObservation());

    public Godot.Collections.Dictionary GetObservationDict()
    {
        var dict = new Godot.Collections.Dictionary();
        foreach (Observation observation in CollectObservations())
        {
            dict[observation.Kind.ToString().ToLowerInvariant()] = new float[]
            {
                observation.Position.X, observation.Position.Y, observation.Position.Z,
                observation.Orientation.X, observation.Orientation.Y, observation.Orientation.Z,
            };
        }
        return dict;
    }

    public float PopReward()
    {
        float value = reward;
        reward = 0.0f;
        return value;
    }

    public override Command GetCommand()
    {
        var action = (Godot.Collections.Dictionary)rlAgentNode.Call("get_last_action");
        if (!action.ContainsKey("direction"))
        {
            return new Command();
        }

        var direction = (Godot.Collections.Array)action["direction"];
        float x = (float)direction[0];
        float z = (float)direction[1];
        return new Command(new Vector3(x, 0f, z));
    }
}
