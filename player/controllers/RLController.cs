using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class RLController : ControllerBase
{
    private Node rlAgentNode;

    public override void _Ready()
    {
        base._Ready();
        rlAgentNode = GetNode("RLAgent");
        rlAgentNode.Call("init_bridge", Callable.From(GetObservationVector), Callable.From(PopReward));
    }

    public IEnumerable<Observation> CollectObservations() =>
        GetTree().GetNodesInGroup("observation").OfType<IObservation>().Select(o => o.GetObservation());

    public float[] GetObservationVector() =>
        CollectObservations()
            .SelectMany(observation => new[] { observation.Position.X, observation.Position.Y, observation.Position.Z })
            .ToArray();

    public float PopReward()
    {
        float value = reward;
        reward = 0.0f;
        return value;
    }
}
