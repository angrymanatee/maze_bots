using Godot;

namespace MazeBots;

public interface IObservation
{
    Observation GetObservation();
}

public enum ObservationKind
{
    Goal,
}

public struct Observation
{
    public ObservationKind Kind;
    public Vector3 Position;

    public Observation(ObservationKind kind, Vector3 position)
    {
        Kind = kind;
        Position = position;
    }
}
