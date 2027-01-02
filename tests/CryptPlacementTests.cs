using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CryptPlacementTests
{
    private static string Describe(CryptPlacement placement) =>
        $"{placement.Hero} {placement.HeroYaw} {string.Join(" ", placement.Enemies.Select(enemy => enemy.ToString()))}";

    [TestCase]
    public void SameLevelAndRunSeed_SamePlacement()
    {
        CryptLevel level = CryptWorld.Generate(CryptWorld.Knobs, 4);

        AssertThat(Describe(CryptPlacement.Sample(level, 1))).IsEqual(Describe(CryptPlacement.Sample(level, 1)));
        AssertThat(Describe(CryptPlacement.Sample(level, 1))).IsNotEqual(Describe(CryptPlacement.Sample(level, 2)));
    }

    [TestCase]
    public void EveryEnemyOfTheLevel_IsPlacedInItsRoom()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(100))
        {
            CryptPlacement placement = CryptPlacement.Sample(level, 0);
            foreach (CryptRoom room in level.Rooms)
            {
                EnemyPlacement[] here = placement.Enemies.Where(enemy => enemy.Room == room.Index).ToArray();
                AssertThat(here.Select(enemy => enemy.Kind).SequenceEqual(room.Enemies)).IsTrue();
                AssertThat(here.All(enemy => room.Floor.HasPoint(enemy.Position))).IsTrue();
            }
            AssertThat(level.Rooms[CryptLevel.StartRoom].Floor.HasPoint(placement.Hero)).IsTrue();
        }
    }

    [TestCase]
    public void Enemies_KeepTheirDistances()
    {
        foreach (CryptLevel level in CryptWorld.VariedLevels(100))
        {
            EnemyPlacement[] enemies = CryptPlacement.Sample(level, 7).Enemies;
            for (int i = 0; i < enemies.Length; i++)
            {
                Vector2 position = enemies[i].Position;
                var point = new Vector3(position.X, 0.0f, position.Y);
                Rect2[] solid = level.Walls.Concat(level.Rooms[enemies[i].Room].Cover).ToArray();
                AssertThat(LayoutSampler.IsClear(point, solid, CryptPlacement.Clearance - 1e-3f)).IsTrue();
                AssertThat(level.DoorsOf(enemies[i].Room)
                    .All(door => door.Position.DistanceTo(position) >= CryptPlacement.DoorClearance)).IsTrue();
                AssertThat(enemies.Skip(i + 1)
                    .All(other => other.Position.DistanceTo(position) >= CryptPlacement.EnemySpacing)).IsTrue();
            }
        }
    }
}
