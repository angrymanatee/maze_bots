using Godot;

namespace MazeBots;

/// The opponent in the agent's body frame, seen through walls: bearing (cos, sin),
/// log(1 + range), relative velocity (forward, right), facing (cos, sin), health, alive,
/// time until respawn. While the opponent is dead only the last is non-zero.
public partial class OpponentSensor : Node3D, IObservation, IRoundBound
{
    private const int Size = 10;

    /// Fixed rather than read from a role's stats, so tuning speeds can't rescale what a
    /// trained policy sees.
    private const float VelocityScale = 5.0f;

    private ChaseGame game;
    private Player self;
    private Player opponent;

    public override void _Ready() => AddToGroup("observation");

    public void BindRound(ChaseGame game, Player self, Player opponent)
    {
        this.game = game;
        this.self = self;
        this.opponent = opponent;
    }

    /// Encodes a living opponent. The vectors are in the observer's body frame, forward -Z.
    public static float[] Encode(
        Vector3 bodyOffset, Vector3 bodyRelativeVelocity, Vector3 bodyFacing, float health)
    {
        float[] position = GoalBearingSensor.Encode(bodyOffset);
        return new[]
        {
            position[0],
            position[1],
            position[2],
            -bodyRelativeVelocity.Z / VelocityScale,
            bodyRelativeVelocity.X / VelocityScale,
            -bodyFacing.Z,
            bodyFacing.X,
            health,
            1.0f,
            0.0f,
        };
    }

    public Observation GetObservation()
    {
        if (!opponent.Alive)
        {
            var values = new float[Size];
            values[Size - 1] = game.RespawnFractionOf(opponent);
            return new Observation(ObservationKind.Opponent, values);
        }
        Basis toBody = GlobalTransform.Basis.Inverse();
        return new Observation(ObservationKind.Opponent, Encode(
            toBody * (opponent.GlobalPosition - self.GlobalPosition),
            toBody * (opponent.Velocity - self.Velocity),
            toBody * -opponent.GlobalTransform.Basis.Z,
            opponent.HealthFraction));
    }
}
