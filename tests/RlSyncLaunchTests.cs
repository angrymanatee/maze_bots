using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class RlSyncLaunchTests
{
    [TestCase]
    public void PortArg_MeansAClientIsAttached()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(new[] { "--port=11008", "--env_seed=0" }))
            .IsTrue();
    }

    [TestCase]
    public void NoArgs_MeansNoClient()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(new string[] { })).IsFalse();
    }

    [TestCase]
    public void EditorAndUserArgs_MeanNoClient()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(
            new[] { "--headless", "--map=GoStraightTrap", "--rl-config=res://configs/no_rays.cfg" }))
            .IsFalse();
    }

    // sync.gd's own parser splits each argument on "=", so "--port 11008" would never
    // reach _get_port() as a port either. Matching the prefix exactly keeps this check
    // and the port Sync actually dials from ever disagreeing.
    [TestCase]
    public void SpaceSeparatedPort_MeansNoClient()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(new[] { "--port", "11008" })).IsFalse();
    }

    [TestCase]
    public void ArgWithPortPrefixButDifferentName_MeansNoClient()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(new[] { "--portfolio=3" })).IsFalse();
    }

    [TestCase]
    public void EmptyPortValue_MeansNoClient()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(new[] { "--port=" })).IsFalse();
    }

    [TestCase]
    public void NullArgs_MeanNoClient()
    {
        AssertThat(RlSyncLaunch.PythonClientAttached(null)).IsFalse();
    }

    [TestCase]
    public void ClientWithRlControllers_IsNotAMismatch()
    {
        AssertThat(RlSyncLaunch.DescribeMismatch(true, true)).IsNull();
    }

    [TestCase]
    public void NoClientAndNoRlControllers_IsNotAMismatch()
    {
        AssertThat(RlSyncLaunch.DescribeMismatch(false, false)).IsNull();
    }

    [TestCase]
    public void RlControllersWithNoClient_IsAMismatch()
    {
        AssertThat(RlSyncLaunch.DescribeMismatch(false, true)).Contains("no Python client");
    }

    [TestCase]
    public void ClientWithNoRlControllers_IsAMismatch()
    {
        AssertThat(RlSyncLaunch.DescribeMismatch(true, false)).Contains("no RLController");
    }
}
