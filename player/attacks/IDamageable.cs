namespace MazeBots;

public interface IDamageable
{
    Team Team { get; }

    bool Hit(float amount);
}
