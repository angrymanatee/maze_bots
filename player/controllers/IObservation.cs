using Godot;

namespace MazeBots;

public interface IObservation
{
    Observation GetObservation();
}

public enum ObservationKind
{
    Goal,
    Player,
}

public struct Observation
{
    public ObservationKind Kind;
    public Vector3 Position;
    public Vector3 Orientation;

    public Observation(ObservationKind kind, Vector3 position, Vector3 orientation)
    {
        Kind = kind;
        Position = position;
        Orientation = orientation;
    }
}
