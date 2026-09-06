using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class MapSelectionTests
{
    [TestCase]
    public void NoArgs_ResolvesToDefaultMap()
    {
        AssertThat(MapSelection.ResolvePath(new string[] { }))
            .IsEqual("res://maps/GoStraight.tscn");
    }

    [TestCase]
    public void UnrelatedArgs_ResolveToDefaultMap()
    {
        AssertThat(MapSelection.ResolvePath(new[] { "--rl-config=res://configs/no_rays.cfg" }))
            .IsEqual("res://maps/GoStraight.tscn");
    }

    [TestCase]
    public void BareName_ResolvesUnderMapsDirectory()
    {
        AssertThat(MapSelection.ResolvePath(new[] { "--map=GoStraightTrap" }))
            .IsEqual("res://maps/GoStraightTrap.tscn");
    }

    [TestCase]
    public void FullResourcePath_IsUsedVerbatim()
    {
        AssertThat(MapSelection.ResolvePath(new[] { "--map=res://maps/GoStraightTrap.tscn" }))
            .IsEqual("res://maps/GoStraightTrap.tscn");
    }

    [TestCase]
    public void EmptyValue_FallsBackToDefaultMap()
    {
        AssertThat(MapSelection.ResolvePath(new[] { "--map=" }))
            .IsEqual("res://maps/GoStraight.tscn");
    }
}
