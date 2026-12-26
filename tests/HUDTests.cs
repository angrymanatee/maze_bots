using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class HUDTests
{
    [TestCase]
    public void FormatTime_WholeSeconds_FormatsAsMinutesColonSeconds()
    {
        AssertThat(HUD.FormatTime(45f)).IsEqual("0:45");
    }

    [TestCase]
    public void FormatTime_OverAMinute_FormatsMinutesCorrectly()
    {
        AssertThat(HUD.FormatTime(125f)).IsEqual("2:05");
    }

    [TestCase]
    public void FormatTime_Zero_FormatsAsZero()
    {
        AssertThat(HUD.FormatTime(0f)).IsEqual("0:00");
    }

    [TestCase]
    public void FormatTime_Negative_ClampsToZero()
    {
        AssertThat(HUD.FormatTime(-5f)).IsEqual("0:00");
    }

    [TestCase]
    public void FormatTime_FractionalSeconds_Truncates()
    {
        AssertThat(HUD.FormatTime(45.9f)).IsEqual("0:45");
    }

    [TestCase]
    public void FormatResult_SaysHowTheLastRoundEnded()
    {
        AssertThat(HUD.FormatResult(GameResult.Won)).IsEqual("Last round: You win!");
        AssertThat(HUD.FormatResult(GameResult.Defended)).IsEqual("Last round: Defender held out");
    }
}
