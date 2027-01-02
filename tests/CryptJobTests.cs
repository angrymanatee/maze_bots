using System;
using System.Text.Json;
using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class CryptJobTests
{
    private const string Line = """
        {"level_id":"a","knobs":{"rooms":7,"extra_door_chance":0.25,"cover_per_room":2,"enemy_budget":4,"budget_growth":0.5,"swarmer_share":1,"shooter_share":1,"brute_share":1,"healing":2,"elite_strength":2},"level_seed":3,"bot":"scripted","runs":30,"first_run_seed":100}
        """;

    private static CryptJob[] Parse(params string[] lines) => CryptJob.ParseAll(lines, CryptWorld.Rules);

    [TestCase]
    public void ReadsEveryField()
    {
        AssertThat(Parse(Line)[0]).IsEqual(new CryptJob("a", CryptWorld.Knobs, 3, "scripted", 30, 100));
    }

    [TestCase]
    public void SurvivesARoundTrip()
    {
        CryptJob job = Parse(Line)[0];

        AssertThat(Parse(JsonSerializer.Serialize(job, CryptJob.JsonOptions))[0]).IsEqual(job);
    }

    [TestCase("\"rooms\":7", "\"rooms\":11", "Rooms is 11")]
    [TestCase("\"healing\":2,", "", "healing")]
    [TestCase("\"healing\"", "\"haeling\"", "haeling")]
    [TestCase("\"scripted\"", "\"clever\"", "no bot is called")]
    [TestCase("\"scripted\"", "\"manual\"", "no bot is called")]
    [TestCase("\"runs\":30", "\"runs\":0", "runs is 0")]
    [TestCase("{\"level_id\"", "\"level_id\"", "line 2")]
    public void BadLine_ThrowsWithItsNumber(string good, string bad, string expected)
    {
        string message = null;
        try
        {
            Parse(Line, Line.Replace(good, bad));
        }
        catch (ArgumentException error)
        {
            message = error.Message;
        }

        AssertThat(message).StartsWith("job line 2: ").Contains(expected);
    }

    [TestCase]
    public void EmptyFile_Throws()
    {
        AssertThrown(() => Parse()).IsInstanceOf<ArgumentException>();
    }
}
