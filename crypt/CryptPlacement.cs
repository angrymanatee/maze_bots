using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

/// Where one enemy stands when a run begins. Yaw is in radians.
public record EnemyPlacement(EnemyKind Kind, int Room, Vector2 Position, float Yaw);

/// Where everyone stands at the start of one run of a level. A frozen bot would otherwise play
/// the same level identically every time, and its clear rate could only be 0% or 100%.
public record CryptPlacement(Vector2 Hero, float HeroYaw, EnemyPlacement[] Enemies)
{
    /// How far anyone starts from walls and cover.
    public const float Clearance = 0.5f;

    /// Enemies keep this far from doors, so the hero is never hit on the way in.
    public const float DoorClearance = 3.0f;
    public const float EnemySpacing = 1.0f;

    /// The same level and run seed always give the same placement.
    public static CryptPlacement Sample(CryptLevel level, int runSeed)
    {
        // Mixes in the level's seed, so run 1 of two levels doesn't share its draws.
        int placementSeed = CryptGenerator.SeedOf(level.Seed, CryptGenerator.Stream.Placement);
        var rng = new Random(LayoutSampler.DeriveSeed(placementSeed, runSeed));
        CryptRoom start = level.Rooms[CryptLevel.StartRoom];
        Vector2 hero = CryptGenerator.SampleFloor(
            rng, start.Floor, start.Cover, Clearance, _ => true, "the hero");
        float heroYaw = DrawYaw(rng);

        var enemies = new List<EnemyPlacement>();
        foreach (CryptRoom room in level.Rooms)
        {
            var taken = new List<Vector2>();
            Vector2[] doors = level.DoorsOf(room.Index).Select(door => door.Position).ToArray();
            foreach (EnemyKind kind in room.Enemies)
            {
                Vector2 position = CryptGenerator.SampleFloor(
                    rng, room.Floor, room.Cover, Clearance,
                    point => doors.All(door => door.DistanceTo(point) >= DoorClearance)
                        && taken.All(other => other.DistanceTo(point) >= EnemySpacing),
                    $"a {kind} in room {room.Index}");
                taken.Add(position);
                enemies.Add(new EnemyPlacement(kind, room.Index, position, DrawYaw(rng)));
            }
        }
        return new CryptPlacement(hero, heroYaw, enemies.ToArray());
    }

    private static float DrawYaw(Random rng) => (float)(rng.NextDouble() * Mathf.Tau);
}
