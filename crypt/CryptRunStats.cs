using System;
using System.Linq;

namespace MazeBots;

/// What happened in one room over a run. HealingUsed counts pickups.
public class CryptRoomStats
{
    public int Room { get; init; }
    public float Seconds { get; set; }
    public float DamageTaken { get; set; }
    public int Kills { get; set; }
    public int HealingUsed { get; set; }
}

/// Measures one run as it is played. Plain C#, so it is covered by the unit suite.
public class CryptRunStats
{
    private readonly float secondsPerTick;
    private readonly int[] ticksIn;
    private float lastHealth;

    public CryptRoomStats[] Rooms { get; }

    /// The least health the hero ever had, never below 0.
    public float LowestHealth { get; private set; }

    /// Who last hurt the hero. If the hero died, this is who killed it.
    public EnemyKind? LastAttacker { get; set; }

    public float Seconds => ticksIn.Sum() * secondsPerTick;
    public float DamageTaken => Rooms.Sum(room => room.DamageTaken);

    public CryptRunStats(int roomCount, float heroHealth, float secondsPerTick)
    {
        this.secondsPerTick = secondsPerTick;
        ticksIn = new int[roomCount];
        lastHealth = LowestHealth = heroHealth;
        Rooms = Enumerable.Range(0, roomCount).Select(room => new CryptRoomStats { Room = room }).ToArray();
    }

    public void Tick(int room)
    {
        ticksIn[room]++;
        // From the count, because adding up 60ths would drift.
        Rooms[room].Seconds = ticksIn[room] * secondsPerTick;
    }

    /// Takes the hero's new health and counts any drop as damage. Overkill isn't counted.
    public void HealthChanged(int room, float health)
    {
        health = MathF.Max(health, 0.0f);
        Rooms[room].DamageTaken += MathF.Max(lastHealth - health, 0.0f);
        LowestHealth = MathF.Min(LowestHealth, health);
        lastHealth = health;
    }
}
