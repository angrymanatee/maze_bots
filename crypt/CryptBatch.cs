using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Godot;

namespace MazeBots;

/// One line of a batch's results file. KilledBy and DeathPosition (world X and Z, in metres) are
/// null unless the hero died. Build and Config identify the code and the balance file, and two
/// runs are only comparable when both match.
public record CryptResult(
    string LevelId,
    int LevelSeed,
    int RunSeed,
    string Bot,
    GameResult Outcome,
    float Seconds,
    float DamageTaken,
    float LowestHealth,
    EnemyKind? KilledBy,
    float[] DeathPosition,
    CryptRoomStats[] Rooms,
    string Build,
    string Config);

/// Plays a job file and writes one result line per run, for launches with `--crypt-jobs=` and
/// `--crypt-results=`. Both are ordinary file paths, and results are appended.
public sealed class CryptBatch
{
    private const string JobsPrefix = "--crypt-jobs=";
    private const string ResultsPrefix = "--crypt-results=";

    private readonly string resultsPath;
    private readonly string config;
    private readonly IEnumerator<(CryptJob Job, int RunSeed)> runs;

    public CryptJob Job => runs.Current.Job;
    public int RunSeed => runs.Current.RunSeed;

    private CryptBatch(CryptJob[] jobs, string resultsPath, string config)
    {
        this.resultsPath = resultsPath;
        this.config = config;
        runs = jobs
            .SelectMany(job => Enumerable.Range(job.FirstRunSeed, job.Runs).Select(seed => (job, seed)))
            .GetEnumerator();
    }

    /// Null when this isn't a batch launch. Throws ArgumentException or IOException if it is one
    /// but can't be played.
    public static CryptBatch FromArguments(string[] userArgs, CryptRules rules, string configPath)
    {
        string jobsPath = ValueOf(userArgs, JobsPrefix), resultsPath = ValueOf(userArgs, ResultsPrefix);
        if (jobsPath is null && resultsPath is null)
        {
            return null;
        }
        if (string.IsNullOrEmpty(jobsPath) || string.IsNullOrEmpty(resultsPath))
        {
            throw new ArgumentException($"a batch needs both {JobsPrefix}<path> and {ResultsPrefix}<path>");
        }
        CryptJob[] jobs = CryptJob.ParseAll(File.ReadLines(jobsPath), rules);
        // Finds out now rather than after the first run that the file can't be written.
        File.AppendAllText(resultsPath, "");
        byte[] hash = SHA256.HashData(Godot.FileAccess.GetFileAsBytes(configPath));
        return new CryptBatch(jobs, resultsPath, Convert.ToHexStringLower(hash)[..12]);
    }

    /// Moves to the next run. False once every job is done.
    public bool Next() => runs.MoveNext();

    public void Record(CryptGame game)
    {
        CryptRunStats stats = game.Stats;
        bool died = game.Result == GameResult.Died;
        Vector3 position = game.Hero.GlobalPosition;
        var result = new CryptResult(
            Job.LevelId, Job.LevelSeed, RunSeed, Job.Bot, game.Result,
            stats.Seconds, stats.DamageTaken, stats.LowestHealth,
            died ? stats.LastAttacker : null,
            died ? new[] { position.X, position.Z } : null,
            stats.Rooms,
            // Changes whenever the compiled code does.
            typeof(CryptBatch).Module.ModuleVersionId.ToString("N")[..12],
            config);
        File.AppendAllText(resultsPath, JsonSerializer.Serialize(result, CryptJob.JsonOptions) + "\n");
    }

    private static string ValueOf(string[] userArgs, string prefix) =>
        userArgs.FirstOrDefault(arg => arg.StartsWith(prefix))?.Substring(prefix.Length);
}
