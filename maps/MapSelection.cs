using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

/// Resolves which map scene Main should instantiate. Kept free of Godot types so the
/// argument parsing is covered by the plain unit suite.
public static class MapSelection
{
    public const string DefaultMap = "GoStraight";
    public const string ArgPrefix = "--map=";

    private const string MapDirectory = "res://maps/";

    /// Accepts a bare map name ("GoStraightTrap") or a full "res://" scene path.
    public static string ResolvePath(IEnumerable<string> userArgs)
    {
        string argument = userArgs?
            .FirstOrDefault(arg => arg.StartsWith(ArgPrefix))
            ?.Substring(ArgPrefix.Length);
        string map = string.IsNullOrEmpty(argument) ? DefaultMap : argument;
        return map.StartsWith("res://") ? map : $"{MapDirectory}{map}.tscn";
    }
}
