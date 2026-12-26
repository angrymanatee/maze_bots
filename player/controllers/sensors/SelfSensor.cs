using Godot;

namespace MazeBots;

/// The agent's own condition: health, ammo, cooldown, alive, round time left, time until its
/// respawn. All are fractions in [0, 1].
public partial class SelfSensor : Node3D, IObservation, IRoundBound
{
    private ChaseGame game;
    private Player self;

    public override void _Ready() => AddToGroup("observation");

    public void BindRound(ChaseGame game, Player self, Player opponent)
    {
        this.game = game;
        this.self = self;
    }

    public Observation GetObservation() => new(ObservationKind.Self, new[]
    {
        self.HealthFraction,
        self.AmmoFraction,
        self.CooldownFraction,
        self.Alive ? 1.0f : 0.0f,
        game.TimeFraction,
        game.RespawnFractionOf(self),
    });
}
