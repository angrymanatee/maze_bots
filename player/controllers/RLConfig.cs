namespace MazeBots;

/// Loads RL controller/sensor/reward parameters. Path defaults to
/// res://configs/rl_config.cfg, overridable with `-- --rl-config=<res://path>`.
public static class RLConfig
{
    private static readonly ConfigSource Source =
        new("res://configs/rl_config.cfg", "--rl-config=");

    public static bool GetBool(string section, string key, bool defaultValue) =>
        Source.GetBool(section, key, defaultValue);

    public static int GetInt(string section, string key, int defaultValue) =>
        Source.GetInt(section, key, defaultValue);

    public static float GetFloat(string section, string key, float defaultValue) =>
        Source.GetFloat(section, key, defaultValue);
}
