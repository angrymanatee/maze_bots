namespace MazeBots;

public interface IObservation
{
    Observation GetObservation();
}

public enum ObservationKind
{
    Rays,
    GoalBearing,
    Self,
    Opponent,
}

public struct Observation
{
    public ObservationKind Kind;

    /// Variable-width payload, keyed into the RL bridge dict by the lowercased kind name.
    /// Width is fixed per kind but differs between kinds, which is why this is not a pose.
    public float[] Values;

    public Observation(ObservationKind kind, float[] values)
    {
        Kind = kind;
        Values = values;
    }
}
