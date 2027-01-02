using System;

namespace MazeBots;

/// What makes one role play differently from another. Speed is in m/s and Cooldown in
/// seconds. Attack is the only attack the role may use; Ammo limits ranged attacks only.
public record RoleStats(float Health, float Speed, Action Attack, float Damage, int Ammo, float Cooldown)
{
    /// Reads the section named after the role. Throws InvalidOperationException if a key is
    /// missing or can't work.
    public static RoleStats Load(ConfigSource source, string role) => new(
        Health: source.RequirePositive(role, "health"),
        Speed: source.RequirePositive(role, "speed"),
        Attack: ParseAttack(source.RequireString(role, "attack"), role),
        Damage: source.RequireFloat(role, "damage"),
        Ammo: (int)source.RequireFloat(role, "ammo"),
        Cooldown: source.RequirePositive(role, "cooldown"));

    private static Action ParseAttack(string name, string role) => name switch
    {
        "ranged" => Action.Ranged,
        "melee" => Action.Melee,
        _ => throw new InvalidOperationException(
            $"[{role}] attack must be \"ranged\" or \"melee\", not \"{name}\""),
    };
}
