namespace MazeBots;

/// What makes one role play differently from another. Speed is in m/s and Cooldown in
/// seconds. Attack is the only attack the role may use; Ammo limits ranged attacks only.
public record RoleStats(float Health, float Speed, Action Attack, float Damage, int Ammo, float Cooldown);
