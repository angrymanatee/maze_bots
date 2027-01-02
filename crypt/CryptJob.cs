using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MazeBots;

/// One line of a batch's job file: play one level `Runs` times, with run seeds counting up from
/// FirstRunSeed. LevelId is the caller's own name for the level and is only copied to the results.
public record CryptJob(string LevelId, CryptKnobs Knobs, int LevelSeed, string Bot, int Runs, int FirstRunSeed)
{
    /// Shared with the results, so both files use the same snake_case names.
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        // A misspelled or missing field must not quietly become a default.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// Reads and checks every job before any is played, so a batch can't fail halfway over a bad
    /// line. Throws ArgumentException giving the line number.
    public static CryptJob[] ParseAll(IEnumerable<string> lines, CryptRules rules)
    {
        CryptJob[] jobs = lines.Select((line, index) => Parse(line, index + 1, rules)).ToArray();
        return jobs.Length > 0 ? jobs : throw new ArgumentException("The job file is empty");
    }

    private static CryptJob Parse(string line, int lineNumber, CryptRules rules)
    {
        try
        {
            CryptJob job = JsonSerializer.Deserialize<CryptJob>(line, JsonOptions)
                ?? throw new ArgumentException("it is null");
            if (job.Knobs is null)
            {
                throw new ArgumentException("knobs is null");
            }
            job.Knobs.Validate(rules);
            ControllerSelection.HeroScene(job.Bot);
            return job.Runs > 0 ? job : throw new ArgumentException($"runs is {job.Runs}, not at least 1");
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            throw new ArgumentException($"job line {lineNumber}: {error.Message}", error);
        }
    }
}
