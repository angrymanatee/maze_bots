using Godot;
using System.Linq;

namespace MazeBots;

/// Loads RL controller/sensor/reward parameters from a Godot ConfigFile so they can be
/// swapped per training run without editing the scene. Path defaults to
/// res://configs/rl_config.cfg, overridable with `-- --rl-config=<res://path>` on the
/// command line (everything after Godot's own `--` separator).
public static class RLConfig
{
    private const string DefaultPath = "res://configs/rl_config.cfg";
    private const string ArgPrefix = "--rl-config=";

    private static ConfigFile file;

    private static ConfigFile File
    {
        get
        {
            if (file is not null)
            {
                return file;
            }

            file = new ConfigFile();
            string path = ResolvePath();
            Error error = file.Load(path);
            if (error != Error.Ok)
            {
                GD.PushWarning($"RLConfig: could not load '{path}' ({error}); using scene-configured defaults.");
            }
            return file;
        }
    }

    private static string ResolvePath()
    {
        string argPath = OS.GetCmdlineUserArgs()
            .FirstOrDefault(arg => arg.StartsWith(ArgPrefix))
            ?.Substring(ArgPrefix.Length);
        return string.IsNullOrEmpty(argPath) ? DefaultPath : argPath;
    }

    public static bool GetBool(string section, string key, bool defaultValue) =>
        File.GetValue(section, key, defaultValue).AsBool();

    public static int GetInt(string section, string key, int defaultValue) =>
        File.GetValue(section, key, defaultValue).AsInt32();

    public static float GetFloat(string section, string key, float defaultValue) =>
        File.GetValue(section, key, defaultValue).AsSingle();
}
