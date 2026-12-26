using System;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

/// Decides who controls each side of the chase, from `--runner=` and `--defender=`. Kept
/// free of Godot types so it is covered by the plain unit suite.
public static class ControllerSelection
{
    public const string Runner = "runner";
    public const string Defender = "defender";

    /// Stands still. Also the safe fallback while the game is quitting over a bad argument.
    public const string IdleScene = "res://player/controllers/ControllerBase.tscn";

    private static readonly Dictionary<string, string> RunnerScenes = new()
    {
        ["manual"] = "res://player/controllers/ManualController.tscn",
        ["rl"] = "res://player/controllers/RunnerRLController.tscn",
        ["idle"] = IdleScene,
    };

    private static readonly Dictionary<string, string> DefenderScenes = new()
    {
        ["chaser"] = "res://player/controllers/ChaserController.tscn",
        ["guard"] = "res://player/controllers/GuardController.tscn",
        ["rl"] = "res://player/controllers/DefenderRLController.tscn",
        ["idle"] = IdleScene,
    };

    /// Returns a controller scene path. With a Python client attached both roles default to
    /// RL; otherwise a person plays the runner against the chaser.
    public static string Resolve(IEnumerable<string> userArgs, string role, bool clientAttached)
    {
        bool isRunner = role == Runner;
        Dictionary<string, string> scenes = isRunner ? RunnerScenes : DefenderScenes;
        string prefix = $"--{role}=";
        string argument = userArgs.FirstOrDefault(arg => arg.StartsWith(prefix));
        string choice = argument is not null ? argument.Substring(prefix.Length)
            : clientAttached ? "rl"
            : isRunner ? "manual" : "chaser";
        if (!scenes.TryGetValue(choice, out string scene))
        {
            throw new ArgumentException($"{prefix}{choice}: expected one of {string.Join(", ", scenes.Keys)}");
        }
        return scene;
    }
}
