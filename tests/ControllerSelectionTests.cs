using System;
using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ControllerSelectionTests
{
    private const string Folder = "res://player/controllers/";

    [TestCase("runner", false, Folder + "ManualController.tscn")]
    [TestCase("runner", true, Folder + "RunnerRLController.tscn")]
    [TestCase("defender", false, Folder + "ChaserController.tscn")]
    [TestCase("defender", true, Folder + "DefenderRLController.tscn")]
    [TestCase("hero", false, Folder + "ManualController.tscn")]
    public void Resolve_DefaultsDependOnWhoLaunchedTheGame(string role, bool clientAttached, string expected)
    {
        AssertThat(ControllerSelection.Resolve(Array.Empty<string>(), role, clientAttached)).IsEqual(expected);
    }

    [TestCase("runner", "idle", Folder + "ControllerBase.tscn")]
    [TestCase("runner", "rl", Folder + "RunnerRLController.tscn")]
    [TestCase("defender", "rl", Folder + "DefenderRLController.tscn")]
    [TestCase("defender", "chaser", Folder + "ChaserController.tscn")]
    [TestCase("defender", "guard", Folder + "GuardController.tscn")]
    public void Resolve_ExplicitChoiceWins(string role, string choice, string expected)
    {
        string[] args = { "--map=Chase", $"--{role}={choice}" };
        AssertThat(ControllerSelection.Resolve(args, role, true)).IsEqual(expected);
    }

    [TestCase("runner", "guard")]
    [TestCase("defender", "manual")]
    [TestCase("defender", "")]
    public void Resolve_UnknownName_ThrowsListingTheValidOnes(string role, string choice)
    {
        AssertThrown(() => ControllerSelection.Resolve(new[] { $"--{role}={choice}" }, role, false))
            .IsInstanceOf<ArgumentException>()
            .StartsWithMessage($"--{role}={choice}: expected one of ");
    }

    [TestCase("--runner")]
    [TestCase("--defender")]
    [TestCase("--chase-config")]
    [TestCase("--chase-config=")]
    [TestCase("--hero")]
    [TestCase("--crypt-config=")]
    public void RequireValues_RejectsAnArgumentWithoutOne(string argument)
    {
        AssertThrown(() => ControllerSelection.RequireValues(new[] { "--map=Chase", argument, "idle" }))
            .IsInstanceOf<ArgumentException>();
    }

    [TestCase]
    public void RequireValues_AcceptsCompleteArguments()
    {
        ControllerSelection.RequireValues(new[] { "--map=Chase", "--runner=idle", "--chase-config=res://a.cfg" });
    }
}
