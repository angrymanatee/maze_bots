using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

/// Decides whether a godot_rl Python client is driving this process, which is the only
/// condition under which GameRunnerBase should create the Sync node. Kept free of Godot
/// types so the argument parsing is covered by the plain unit suite.
///
/// The signal is `--port=`, which rl_godot's launcher (rl_godot/env_launch.py) always
/// emits and nothing else does — not the editor, not the gdUnit4 runner, not a manual
/// Main.cs launch. Sync itself is unsafe to create without a client: it pauses the tree,
/// blocks a second in connect_to_server(), and then waits for a handshake in a busy loop
/// that has no timeout, so a clientless launch can hang the process forever.
///
/// Note this is deliberately stricter than sync.gd's own `args.get("port", DEFAULT_PORT)`,
/// whose fallback to 11008 is what makes a clientless launch dial out at all.
public static class RlSyncLaunch
{
    public const string PortArgPrefix = "--port=";

    /// `commandLineArgs` must come from OS.GetCmdlineArgs(), not OS.GetCmdlineUserArgs():
    /// the launcher puts --port before Godot's `--` separator, unlike --map and --rl-config.
    public static bool PythonClientAttached(IEnumerable<string> commandLineArgs)
    {
        string port = commandLineArgs?
            .FirstOrDefault(arg => arg.StartsWith(PortArgPrefix))
            ?.Substring(PortArgPrefix.Length);
        return !string.IsNullOrEmpty(port);
    }

    /// Explains a disagreement between the launch signal and what the map actually spawns,
    /// or null when the two agree. Neither case is an error the game can recover from, but
    /// both produce a silently inert run — an agent that never receives actions, or a client
    /// that waits forever for an agent that will never register — so they are worth saying
    /// out loud rather than leaving to be diagnosed from a motionless player.
    public static string DescribeMismatch(bool clientAttached, bool rlControllersPresent)
    {
        if (clientAttached == rlControllersPresent)
        {
            return null;
        }
        return clientAttached
            ? $"launched with {PortArgPrefix} but no RLController was spawned; the Python "
              + "client will block waiting for an agent that will never register."
            : "map spawns an RLController but no Python client is attached (no "
              + $"{PortArgPrefix} argument), so no Sync node was created and the agent will "
              + "not move. Launch through rl_godot if you meant to train or play a policy.";
    }
}
