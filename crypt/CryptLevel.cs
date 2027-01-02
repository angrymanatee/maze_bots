using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MazeBots;

public enum EnemyKind
{
    Swarmer,
    Shooter,
    Brute,
    Elite,
}

/// One room. Depth is the number of doors between it and the start room by the shortest way.
/// Floor is the walkable square between the walls. All positions in a level are in metres in
/// the XZ plane, with Vector2.Y as world Z.
public record CryptRoom(
    int Index, Vector2I Cell, int Depth, Rect2 Floor, Rect2[] Cover, EnemyKind[] Enemies, Vector2[] Healing);

/// An opening between two neighbouring rooms. Position is the middle of the gap.
public record CryptDoor(int RoomA, int RoomB, Vector2 Position)
{
    public bool Joins(int room) => RoomA == room || RoomB == room;
}

/// Everything about a level that stays the same however many times it is played. Where the
/// hero and enemies stand varies by run: see CryptPlacement.
public record CryptLevel(
    CryptKnobs Knobs, int Seed, CryptRoom[] Rooms, CryptDoor[] Doors, Rect2[] Walls, int EliteRoom, Vector2 Exit)
{
    /// The hero always starts in this room, which holds no enemies.
    public const int StartRoom = 0;

    /// The room a hero at `position` counts as being in, given the one it was in before. It
    /// changes only on stepping onto another room's floor, so a doorway can't flicker.
    public int RoomAt(Vector2 position, int previous) =>
        Rooms.FirstOrDefault(room => room.Floor.HasPoint(position))?.Index ?? previous;

    /// The door to take from room `from` for the shortest way to room `to`, which must differ.
    public CryptDoor NextDoor(int from, int to)
    {
        // Outward from the destination, so the first door found into `from` is the one to take.
        var seen = new HashSet<int> { to };
        var queue = new Queue<int>(seen);
        while (queue.TryDequeue(out int room))
        {
            foreach (CryptDoor door in DoorsOf(room))
            {
                int next = door.RoomA == room ? door.RoomB : door.RoomA;
                if (next == from)
                {
                    return door;
                }
                if (seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }
        throw new ArgumentException($"No way from room {from} to room {to}");
    }

    public IEnumerable<CryptDoor> DoorsOf(int room) => Doors.Where(door => door.Joins(room));
}
