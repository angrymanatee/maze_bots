using Godot;
using System;
using System.Linq;

namespace MazeBots;

/// Lazily-loaded Godot ConfigFile with typed getters, pathed from a command-line override.
/// The override is read from OS.GetCmdlineUserArgs(), i.e. arguments after Godot's own `--`
/// separator, which is the only place maze_bots' launcher can put them.
public class ConfigSource
{
    private readonly string defaultPath;
    private readonly string argPrefix;
    private ConfigFile file;

    public ConfigSource(string defaultPath, string argPrefix)
    {
        this.defaultPath = defaultPath;
        this.argPrefix = argPrefix;
    }

    public string ResolvedPath
    {
        get
        {
            string argPath = OS.GetCmdlineUserArgs()
                .FirstOrDefault(arg => arg.StartsWith(argPrefix))
                ?.Substring(argPrefix.Length);
            return string.IsNullOrEmpty(argPath) ? defaultPath : argPath;
        }
    }

    private ConfigFile File
    {
        get
        {
            if (file is not null)
            {
                return file;
            }
            file = new ConfigFile();
            string path = ResolvedPath;
            Error error = file.Load(path);
            if (error != Error.Ok)
            {
                GD.PushWarning($"ConfigSource: could not load '{path}' ({error}); using defaults.");
            }
            return file;
        }
    }

    public bool HasSection(string section) => File.HasSection(section);

    public bool GetBool(string section, string key, bool defaultValue) =>
        File.GetValue(section, key, defaultValue).AsBool();

    public int GetInt(string section, string key, int defaultValue) =>
        File.GetValue(section, key, defaultValue).AsInt32();

    public float GetFloat(string section, string key, float defaultValue) =>
        File.GetValue(section, key, defaultValue).AsSingle();

    public string GetString(string section, string key, string defaultValue) =>
        File.GetValue(section, key, defaultValue).AsString();

    public float RequireFloat(string section, string key) => Require(section, key).AsSingle();

    /// For values that can't be zero. Godot's timers, for one, ignore a zero wait and keep
    /// their previous one.
    public float RequirePositive(string section, string key)
    {
        float value = RequireFloat(section, key);
        return value > 0.0f
            ? value
            : throw new InvalidOperationException($"{ResolvedPath}: [{section}] {key} must be more than 0");
    }

    public string RequireString(string section, string key) => Require(section, key).AsString();

    private Variant Require(string section, string key)
    {
        if (!File.HasSectionKey(section, key))
        {
            throw new InvalidOperationException($"{ResolvedPath} has no [{section}] {key}");
        }
        return File.GetValue(section, key);
    }

    public Aabb GetAabb(string section, string key, Aabb defaultValue) =>
        File.GetValue(section, key, defaultValue).AsAabb();
}
