using System;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

/// Decides who controls each side of the chase, from `--runner=` and `--defender=`,
/// and who plays the Crypt hero, from `--hero=`. Kept
/// free of Godot types so it is covered by the plain unit suite.
public static class ControllerSelection
{
    public const string Runner = "runner";
    public const string Defender = "defender";
    public const string Hero = "hero";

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

    private static readonly Dictionary<string, string> HeroScenes = new()
    {
        ["manual"] = "res://player/controllers/ManualController.tscn",
        ["scripted"] = "res://crypt/CryptHeroController.tscn",
        ["idle"] = IdleScene,
    };

    /// The scene for a hero named in a batch job, which can't be a person. Throws
    /// ArgumentException for any other name.
    public static string HeroScene(string bot) =>
        bot is not null and not "manual" && HeroScenes.TryGetValue(bot, out string scene)
            ? scene
            : throw new ArgumentException($"no bot is called \"{bot}\"");

    /// Throws ArgumentException for a argument with nothing after an `=`, such as
    /// `--runner idle`, which would otherwise be ignored and play the default.
    public static void RequireValues(IEnumerable<string> userArgs)
    {
        foreach (string argument in userArgs)
        {
            string name = argument.TrimEnd('=');
            if (name is "--runner" or "--defender" or "--chase-config" or "--hero" or "--crypt-config"
                or "--crypt-jobs" or "--crypt-results")
            {
                throw new ArgumentException($"{name} needs a value, as in {name}=<value>");
            }
        }
    }

    /// Returns a controller scene path. With a Python client attached both roles default to
    /// RL; otherwise a person plays the runner against the chaser. The hero has no RL
    /// controller yet, so it defaults to a person either way.
    public static string Resolve(IEnumerable<string> userArgs, string role, bool clientAttached)
    {
        (Dictionary<string, string> scenes, string byDefault) = role switch
        {
            Runner => (RunnerScenes, clientAttached ? "rl" : "manual"),
            Defender => (DefenderScenes, clientAttached ? "rl" : "chaser"),
            Hero => (HeroScenes, "manual"),
            _ => throw new ArgumentException($"No such role: {role}"),
        };
        string prefix = $"--{role}=";
        string argument = userArgs.FirstOrDefault(arg => arg.StartsWith(prefix));
        string choice = argument is not null ? argument.Substring(prefix.Length) : byDefault;
        if (!scenes.TryGetValue(choice, out string scene))
        {
            throw new ArgumentException($"{prefix}{choice}: expected one of {string.Join(", ", scenes.Keys)}");
        }
        return scene;
    }
}
