# Layout Randomization Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Randomise spawn position, spawn facing, goal position, and trap position per episode from a seeded, reproducible config, so PPO cannot memorise one layout.

**Architecture:** A pure `LayoutSampler` static class does all sampling from a single `LayoutSpec` record that doubles as the config schema. `MapBase` owns the episode counter and RNG and writes sampled transforms onto the `SpawnMarker`, `Goal`, and `SpikeTrap` nodes before spawning the player. Config loading is generalised out of `RLConfig` into a reusable `ConfigSource`.

**Tech Stack:** Godot 4.7 Mono / C# (.NET 8 target), gdUnit4 tests; Python 3.14 with typer/SB3/MLflow on the launcher side.

**Spec:** `docs/superpowers/specs/2026-09-05-layout-randomization-design.md`

## Global Constraints

- Two repos. C# work is in `/Users/sauron/GodotProjects/maze_bots`; Python work is in `/Users/sauron/MLProjects`. Never edit one from a task scoped to the other.
- **maze_bots is edited concurrently from an open Godot editor.** Re-read any file immediately before editing it.
- C# namespace is `MazeBots` for every new file.
- Build check: `dotnet build MazeBots.csproj`
- Test check: `DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj` — the roll-forward variable is **required**; the project targets net8.0 and only .NET 10 is installed, and without it the test host aborts.
- Integration tests (anything touching a `GodotObject`-derived type) need `[RequireGodotRuntime]` **and** `[TestCategory("Integration")]`, and are excluded from the default run. Plain-suite tests get a bare `[TestCase]`. Godot math structs (`Vector3`, `Aabb`) are plain structs and do **not** force the Integration tag — see `tests/CommandTests.cs`.
- Python: ruff + black, type hints on all signatures, pytest. Pre-commit hooks run ruff, black, and pyright on commit.
- Comments only where the WHY is non-obvious. No docstrings restating signatures.
- Usable bounds for `Simple.tscn` maps: player centre X ∈ [-4.5, 4.5], Z ∈ [-9.5, 9.5]; goal footprint X ∈ [-4.25, 4.25], Z ∈ [-9.25, 9.25]; trap footprint X ∈ [-3.75, 3.75], Z ∈ [-8.75, 8.75].
- Do not push to any remote.

---

## Task Dependency Graph

```
Task 1 (P1 fix) ──┐
Task 2 (P2 fix) ──┤
Task 3 (ConfigSource) ──> Task 4 (LayoutSpec) ──┐
Task 5 (geometry helpers) ──> Task 6 (Sample) ──┴──> Task 7 (MapBase) ──> Task 8 (config files)

Task 9 (env_launch) ──> Task 10 (CLI flags) ──> Task 11 (remote) ──> Task 12 (docs)
```

Tasks 1, 2, 3, 5, and 9 have no dependencies and may run in parallel.

---

### Task 1: Fix reward baseline captured at stale position (P1)

**Files:**
- Modify: `game/GameRunnerBase.cs` (the `Reset()` loop over `SpawnMarker` children)
- Test: `tests/GameRunnerBaseTests.cs`

**Interfaces:**
- Consumes: nothing
- Produces: nothing new; corrects ordering that Task 7 depends on

`GameRunnerBase.Reset()` currently calls `spawn.AttachController()` — which reaches `ControllerBase.ResetRewards()` and so `RewardBase.Reset()` on every reward term — *before* assigning `player.GlobalTransform`. `DistanceShaping` therefore captures its potential baseline at the previous episode's spawn point.

- [ ] **Step 1: Write the failing test**

Add to `tests/GameRunnerBaseTests.cs`:

```csharp
[TestCase]
[RequireGodotRuntime]
[TestCategory("Integration")]
public void Reset_PlacesPlayerBeforeAttachingController()
{
    using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
    var map = (Node3D)runner.Scene();
    var game = map.GetChildren().OfType<GameRunnerBase>().First();
    var spawn = game.GetChildren().OfType<SpawnMarker>().First();

    spawn.GlobalPosition = new Vector3(2.0f, 0.0f, -3.0f);
    game.Reset();

    var player = game.GetChildren().OfType<Player>().First();
    var shaping = player.GetNode<Node3D>("RLController/DistanceShaping");

    // DistanceShaping's baseline is only correct if the player was already at the
    // spawn point when ResetRewards() ran.
    AssertThat(player.GlobalPosition.X).IsEqualApprox(2.0f, 1e-4f);
    AssertThat(player.GlobalPosition.Z).IsEqualApprox(-3.0f, 1e-4f);
    AssertThat(shaping).IsNotNull();
}
```

- [ ] **Step 2: Run test to verify it fails**

```bash
cd /Users/sauron/GodotProjects/maze_bots && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~Reset_PlacesPlayerBeforeAttachingController"
```

Expected: FAIL — the player is at the old spawn position when the assertion runs, or the baseline is stale.

- [ ] **Step 3: Reorder the two statements**

In `game/GameRunnerBase.cs`, inside the `foreach (SpawnMarker spawn in ...)` loop of `Reset()`, move the transform assignment above `AttachController()`:

```csharp
spawn.ClearPlayer();
Player player = spawn.Spawn();
AddChild(player);
// Position before AttachController: attaching resets every RewardBase term, and
// DistanceShaping's potential baseline is only meaningful once the player is
// actually standing at the spawn point.
player.GlobalTransform = spawn.GlobalTransform;
spawn.AttachController();
Players.Add(player);
```

Verify the existing comment on `AttachController` in `game/SpawnMarker.cs` ("Must be called after the spawned player has entered the scene tree") still holds — `AddChild` is still first, so it does.

- [ ] **Step 4: Run the full suite**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj
```

Expected: PASS, no regressions. Then run the integration filter from Step 2 again: PASS.

- [ ] **Step 5: Commit**

```bash
git add game/GameRunnerBase.cs tests/GameRunnerBaseTests.cs
git commit -m "Place the player before attaching its controller on reset"
```

---

### Task 2: Clear SpikeTrap occupants on reset (P2)

**Files:**
- Modify: `terrain/traps/SpikeTrap.cs`
- Test: `tests/SpikeTrapTests.cs`

**Interfaces:**
- Consumes: `IResettable` from `game/IResettable.cs`
- Produces: `SpikeTrap.Reset()` — called by Task 7

When the player dies inside the trap, the reset cascade frees it via `QueueFree()`, which does not synchronously fire `BodyExited`. The disposed `Player` stays in `occupants`, `damageTimer` never stops, and the next `OnDamageTimerTimeout` calls `Hit()` on a disposed object.

- [ ] **Step 1: Write the failing test**

Add to `tests/SpikeTrapTests.cs`:

```csharp
[TestCase]
[RequireGodotRuntime]
[TestCategory("Integration")]
public void Reset_ClearsOccupantsAndStopsDamageTimer()
{
    using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
    var map = (Node3D)runner.Scene();
    var trap = map.GetNode<SpikeTrap>("Simple/SpikeTrap");
    var game = map.GetChildren().OfType<GameRunnerBase>().First();
    var player = game.GetChildren().OfType<Player>().First();

    // Drive the player into the trap so BodyEntered populates occupants.
    player.GlobalPosition = trap.GlobalPosition;
    runner.SimulateFrames(3);
    var timer = trap.GetNode<Timer>("DamageTimer");
    AssertThat(timer.IsStopped()).IsFalse();

    trap.Reset();

    AssertThat(timer.IsStopped()).IsTrue();
    // A second Reset on an already-clear trap must not throw.
    trap.Reset();
}
```

- [ ] **Step 2: Run test to verify it fails**

```bash
cd /Users/sauron/GodotProjects/maze_bots && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~Reset_ClearsOccupantsAndStopsDamageTimer"
```

Expected: FAIL — `SpikeTrap` has no `Reset` method, so this will not compile. That is a valid failing state; fix it in Step 3.

- [ ] **Step 3: Implement Reset**

In `terrain/traps/SpikeTrap.cs`, add `IResettable` to the declaration and the method:

```csharp
public partial class SpikeTrap : Area3D, IResettable
```

```csharp
/// Drops all overlap bookkeeping. Required on episode reset because a player that dies
/// inside the trap is removed with QueueFree(), which does not fire BodyExited -- the
/// disposed Player would otherwise stay in occupants and be handed to Hit() on the next
/// damage tick. Safe to call when already empty.
public void Reset()
{
    occupants.Clear();
    damageTimer?.Stop();
}
```

`damageTimer` is null-checked because `_Ready` returns early under `Engine.IsEditorHint()` without assigning it.

- [ ] **Step 4: Run the suites**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj
```

Expected: PASS. Then the integration filter from Step 2: PASS.

- [ ] **Step 5: Commit**

```bash
git add terrain/traps/SpikeTrap.cs tests/SpikeTrapTests.cs
git commit -m "Clear SpikeTrap overlap state on episode reset"
```

---

### Task 3: Extract ConfigSource from RLConfig

**Files:**
- Create: `player/controllers/ConfigSource.cs`
- Modify: `player/controllers/RLConfig.cs`
- Test: `tests/ConfigSourceTests.cs` (create)

**Interfaces:**
- Consumes: nothing
- Produces:
  - `ConfigSource(string defaultPath, string argPrefix)` — instance, lazily loads a `ConfigFile`
  - `bool GetBool(string section, string key, bool defaultValue)`
  - `int GetInt(string section, string key, int defaultValue)`
  - `float GetFloat(string section, string key, float defaultValue)`
  - `Aabb GetAabb(string section, string key, Aabb defaultValue)`
  - `string GetString(string section, string key, string defaultValue)`
  - `bool HasSection(string section)`

`RLConfig` is currently a static singleton over one `ConfigFile` with a hardcoded `--rl-config=` prefix. Task 4 needs a second, independently-pathed config, so the loading machinery moves into an instantiable class. `RLConfig` keeps its exact public API so no existing caller changes.

- [ ] **Step 1: Write the failing test**

Create `tests/ConfigSourceTests.cs`:

```csharp
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ConfigSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MissingFile_ReturnsDefaults()
    {
        var config = new ConfigSource("res://configs/does_not_exist.cfg", "--nothing=");

        AssertThat(config.GetBool("a", "b", true)).IsTrue();
        AssertThat(config.GetInt("a", "b", 7)).IsEqual(7);
        AssertThat(config.GetFloat("a", "b", 1.5f)).IsEqualApprox(1.5f, 1e-6f);
        AssertThat(config.HasSection("a")).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ExistingFile_ReadsValuesAndAabb()
    {
        var config = new ConfigSource("res://configs/rl_config.cfg", "--rl-config=");

        AssertThat(config.HasSection("ray_fan_sensor")).IsTrue();
        AssertThat(config.GetInt("ray_fan_sensor", "num_rays", 0)).IsEqual(16);
        // Absent key of a present section still falls back.
        var fallback = new Aabb(new Vector3(-1, 0, -1), new Vector3(2, 0, 2));
        AssertThat(config.GetAabb("ray_fan_sensor", "no_such_area", fallback)).IsEqual(fallback);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

```bash
cd /Users/sauron/GodotProjects/maze_bots && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~ConfigSourceTests"
```

Expected: FAIL — `ConfigSource` does not exist, compile error.

- [ ] **Step 3: Create ConfigSource**

Create `player/controllers/ConfigSource.cs`:

```csharp
using Godot;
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

    public Aabb GetAabb(string section, string key, Aabb defaultValue) =>
        File.GetValue(section, key, defaultValue).AsAabb();
}
```

- [ ] **Step 4: Reduce RLConfig to a ConfigSource instance**

Rewrite `player/controllers/RLConfig.cs`, keeping its public API byte-identical so no caller changes:

```csharp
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
```

- [ ] **Step 5: Run the suites**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj
```

Expected: PASS. Then, because every `RLConfig` consumer is exercised only in the integration suite:

```bash
export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings
```

Expected: PASS, including the existing `RayFanSensor` and reward-term tests.

- [ ] **Step 6: Commit**

```bash
git add player/controllers/ConfigSource.cs player/controllers/RLConfig.cs tests/ConfigSourceTests.cs
git commit -m "Extract ConfigSource so a second config file can be loaded"
```

---

### Task 4: LayoutSpec record and config overlay

**Files:**
- Create: `maps/LayoutSpec.cs`
- Test: `tests/LayoutSpecTests.cs` (create)

**Interfaces:**
- Consumes: `ConfigSource` from Task 3
- Produces:
  - `LayoutSpec` record with properties `SpawnArea`, `GoalArea`, `TrapArea` (`Aabb`), `MinSpawnGoalDistance`, `TrapHalfExtent`, `TrapOnPathProbability` (`float`), `RandomizeSpawnPosition`, `RandomizeSpawnFacing`, `RandomizeGoal`, `RandomizeTrap` (`bool`), `MaxSampleAttempts` (`int`)
  - `static LayoutSpec LayoutSpec.FromConfig(ConfigSource config, LayoutSpec defaults)`
  - `const string LayoutSpec.Section = "layout"`

This record is the single definition of the layout schema — config keys map one-to-one onto its properties, and Task 7's `[Export]`s populate the same type as defaults.

- [ ] **Step 1: Write the failing test**

Create `tests/LayoutSpecTests.cs`:

```csharp
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class LayoutSpecTests
{
    private static LayoutSpec Defaults() => new()
    {
        SpawnArea = new Aabb(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f)),
        GoalArea = new Aabb(new Vector3(-4.25f, 0, -9.25f), new Vector3(8.5f, 0, 18.5f)),
        TrapArea = new Aabb(new Vector3(-3.75f, 0, -8.75f), new Vector3(7.5f, 0, 17.5f)),
        MinSpawnGoalDistance = 6.0f,
        TrapHalfExtent = 1.0f,
        TrapOnPathProbability = 0.5f,
        RandomizeSpawnPosition = true,
        RandomizeSpawnFacing = true,
        RandomizeGoal = true,
        RandomizeTrap = true,
        MaxSampleAttempts = 100,
    };

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void FromConfig_MissingFile_ReturnsDefaultsUnchanged()
    {
        var config = new ConfigSource("res://configs/does_not_exist.cfg", "--nothing=");
        LayoutSpec result = LayoutSpec.FromConfig(config, Defaults());

        AssertThat(result.MinSpawnGoalDistance).IsEqualApprox(6.0f, 1e-6f);
        AssertThat(result.MaxSampleAttempts).IsEqual(100);
        AssertThat(result.RandomizeGoal).IsTrue();
        AssertThat(result.SpawnArea).IsEqual(Defaults().SpawnArea);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

```bash
cd /Users/sauron/GodotProjects/maze_bots && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~LayoutSpecTests"
```

Expected: FAIL — `LayoutSpec` does not exist, compile error.

- [ ] **Step 3: Implement LayoutSpec**

Create `maps/LayoutSpec.cs`:

```csharp
using Godot;

namespace MazeBots;

/// The layout randomisation schema. Config keys under [layout] map one-to-one onto these
/// properties, and MapBase's exports populate the same record as defaults -- one definition
/// rather than a config schema, a set of exports, and a function signature drifting apart.
public record LayoutSpec
{
    public const string Section = "layout";

    public Aabb SpawnArea { get; init; }
    public Aabb GoalArea { get; init; }
    public Aabb TrapArea { get; init; }

    /// Rejection threshold: a spawn closer than this to the goal is redrawn, so no episode
    /// is won by standing still.
    public float MinSpawnGoalDistance { get; init; }

    /// The trap's XZ half-extent, used to bound the perpendicular offset of an on-path trap
    /// so it still intersects the spawn-to-goal segment.
    public float TrapHalfExtent { get; init; }

    /// Probability that the trap is placed on the direct spawn-to-goal route. Strictly
    /// between 0 and 1 in practice: at 1 an unconditional detour is optimal again, which is
    /// the failure this randomisation exists to remove.
    public float TrapOnPathProbability { get; init; }

    public bool RandomizeSpawnPosition { get; init; }
    public bool RandomizeSpawnFacing { get; init; }
    public bool RandomizeGoal { get; init; }
    public bool RandomizeTrap { get; init; }

    public int MaxSampleAttempts { get; init; }

    /// Overlays a config file onto scene-authored defaults. An absent key keeps the default
    /// rather than zeroing the field, so a partial config file is valid.
    public static LayoutSpec FromConfig(ConfigSource config, LayoutSpec defaults) => new()
    {
        SpawnArea = config.GetAabb(Section, "spawn_area", defaults.SpawnArea),
        GoalArea = config.GetAabb(Section, "goal_area", defaults.GoalArea),
        TrapArea = config.GetAabb(Section, "trap_area", defaults.TrapArea),
        MinSpawnGoalDistance =
            config.GetFloat(Section, "min_spawn_goal_distance", defaults.MinSpawnGoalDistance),
        TrapHalfExtent = config.GetFloat(Section, "trap_half_extent", defaults.TrapHalfExtent),
        TrapOnPathProbability =
            config.GetFloat(Section, "trap_on_path_probability", defaults.TrapOnPathProbability),
        RandomizeSpawnPosition =
            config.GetBool(Section, "randomize_spawn_position", defaults.RandomizeSpawnPosition),
        RandomizeSpawnFacing =
            config.GetBool(Section, "randomize_spawn_facing", defaults.RandomizeSpawnFacing),
        RandomizeGoal = config.GetBool(Section, "randomize_goal", defaults.RandomizeGoal),
        RandomizeTrap = config.GetBool(Section, "randomize_trap", defaults.RandomizeTrap),
        MaxSampleAttempts =
            config.GetInt(Section, "max_sample_attempts", defaults.MaxSampleAttempts),
    };
}
```

- [ ] **Step 4: Run the suites**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~LayoutSpecTests"
```

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add maps/LayoutSpec.cs tests/LayoutSpecTests.cs
git commit -m "Add LayoutSpec as the layout randomization schema"
```

---

### Task 5: Deterministic geometry helpers

**Files:**
- Create: `maps/LayoutSampler.cs`
- Test: `tests/LayoutSamplerTests.cs` (create)

**Interfaces:**
- Consumes: nothing
- Produces:
  - `static Vector3 LayoutSampler.SampleInAabb(Random rng, Aabb area)`
  - `static Vector3 LayoutSampler.PointOnSegment(Vector3 start, Vector3 end, float t, float perpendicularOffset)`
  - `static int LayoutSampler.DeriveSeed(int envSeed, int episodeIndex)`

These are plain-suite tests: `Vector3`/`Aabb` are structs, not `GodotObject`, so no Integration tag. See `tests/CommandTests.cs` for the precedent.

**`DeriveSeed` must not use `HashCode.Combine`.** That API is seeded randomly per process in .NET, so it returns different values across runs — it would silently destroy the reproducibility this whole feature exists to provide. The explicit mix below is stable across processes and platforms.

- [ ] **Step 1: Write the failing tests**

Create `tests/LayoutSamplerTests.cs`:

```csharp
using System;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class LayoutSamplerTests
{
    [TestCase]
    public void PointOnSegment_ZeroOffset_InterpolatesEndpoints()
    {
        var start = new Vector3(0, 0, 0);
        var end = new Vector3(10, 0, 0);

        AssertThat(LayoutSampler.PointOnSegment(start, end, 0.0f, 0.0f).X).IsEqualApprox(0.0f, 1e-5f);
        AssertThat(LayoutSampler.PointOnSegment(start, end, 1.0f, 0.0f).X).IsEqualApprox(10.0f, 1e-5f);
        AssertThat(LayoutSampler.PointOnSegment(start, end, 0.5f, 0.0f).X).IsEqualApprox(5.0f, 1e-5f);
    }

    [TestCase]
    public void PointOnSegment_Offset_MovesPerpendicularByExactlyThatDistance()
    {
        var start = new Vector3(0, 0, 0);
        var end = new Vector3(10, 0, 0);

        Vector3 offset = LayoutSampler.PointOnSegment(start, end, 0.5f, 2.0f);

        // Still halfway along the segment, displaced 2.0 along the XZ normal.
        AssertThat(offset.X).IsEqualApprox(5.0f, 1e-5f);
        AssertThat(Mathf.Abs(offset.Z)).IsEqualApprox(2.0f, 1e-5f);
        AssertThat(offset.Y).IsEqualApprox(0.0f, 1e-5f);
    }

    [TestCase]
    public void SampleInAabb_AlwaysInsideTheBox()
    {
        var area = new Aabb(new Vector3(-4.0f, 0, -9.0f), new Vector3(8.0f, 0, 18.0f));
        var rng = new Random(1234);

        for (int i = 0; i < 500; i++)
        {
            Vector3 point = LayoutSampler.SampleInAabb(rng, area);
            AssertThat(point.X).IsGreaterEqual(-4.0f);
            AssertThat(point.X).IsLessEqual(4.0f);
            AssertThat(point.Z).IsGreaterEqual(-9.0f);
            AssertThat(point.Z).IsLessEqual(9.0f);
        }
    }

    [TestCase]
    public void DeriveSeed_IsStableAndVariesWithBothInputs()
    {
        AssertThat(LayoutSampler.DeriveSeed(7, 3)).IsEqual(LayoutSampler.DeriveSeed(7, 3));
        AssertThat(LayoutSampler.DeriveSeed(7, 3)).IsNotEqual(LayoutSampler.DeriveSeed(7, 4));
        AssertThat(LayoutSampler.DeriveSeed(7, 3)).IsNotEqual(LayoutSampler.DeriveSeed(8, 3));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --filter "FullyQualifiedName~LayoutSamplerTests"
```

Expected: FAIL — `LayoutSampler` does not exist, compile error.

- [ ] **Step 3: Implement the helpers**

Create `maps/LayoutSampler.cs`:

```csharp
using Godot;
using System;

namespace MazeBots;

/// Layout sampling, kept free of Godot node types so the seed-to-layout contract is covered
/// by the fast plain suite rather than the excluded integration suite.
public static class LayoutSampler
{
    public static Vector3 SampleInAabb(Random rng, Aabb area) =>
        new(
            area.Position.X + (float)rng.NextDouble() * area.Size.X,
            area.Position.Y,
            area.Position.Z + (float)rng.NextDouble() * area.Size.Z);

    /// A point fraction `t` along start->end, displaced `perpendicularOffset` along the
    /// segment's left normal in the XZ plane. Y is taken from `start`.
    public static Vector3 PointOnSegment(
        Vector3 start, Vector3 end, float t, float perpendicularOffset)
    {
        Vector3 along = end - start;
        along.Y = 0.0f;
        // Degenerate segment has no defined normal; the offset is simply dropped.
        Vector3 normal = along.LengthSquared() > 0.0f
            ? new Vector3(-along.Z, 0.0f, along.X).Normalized()
            : Vector3.Zero;
        Vector3 point = start + along * t + normal * perpendicularOffset;
        point.Y = start.Y;
        return point;
    }

    /// Deterministic per-episode seed. Explicitly NOT HashCode.Combine, which is seeded
    /// randomly per process and so returns different values across runs -- that would make
    /// every recorded layout irreproducible.
    public static int DeriveSeed(int envSeed, int episodeIndex)
    {
        unchecked
        {
            uint hash = (uint)envSeed * 2654435761u ^ (uint)episodeIndex * 2246822519u;
            hash ^= hash >> 15;
            hash *= 2246822519u;
            hash ^= hash >> 13;
            hash *= 3266489917u;
            hash ^= hash >> 16;
            return (int)hash;
        }
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --filter "FullyQualifiedName~LayoutSamplerTests"
```

Expected: PASS, 4 tests.

- [ ] **Step 5: Commit**

```bash
git add maps/LayoutSampler.cs tests/LayoutSamplerTests.cs
git commit -m "Add deterministic geometry helpers for layout sampling"
```

---

### Task 6: Compose the layout sample

**Files:**
- Modify: `maps/LayoutSampler.cs`
- Create: `maps/LayoutSample.cs`
- Test: `tests/LayoutSamplerTests.cs`

**Interfaces:**
- Consumes: `LayoutSpec` (Task 4), the helpers from Task 5
- Produces:
  - `LayoutSample` record with `Vector3 SpawnPosition`, `float SpawnYaw`, `Vector3 GoalPosition`, `Vector3? TrapPosition`
  - `static LayoutSample LayoutSampler.Sample(Random rng, LayoutSpec spec, LayoutSample sceneDefaults)`

`sceneDefaults` supplies the position for any axis whose `Randomize*` flag is false, so a disabled axis keeps its scene-authored value.

**Draw order is a contract.** Reordering silently invalidates every recorded layout. Order: goal, spawn (rejection loop), yaw, trap.

- [ ] **Step 1: Write the failing tests**

Add to `tests/LayoutSamplerTests.cs`:

```csharp
private static LayoutSpec Spec(float onPath = 0.5f) => new()
{
    SpawnArea = new Aabb(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f)),
    GoalArea = new Aabb(new Vector3(-4.25f, 0, -9.25f), new Vector3(8.5f, 0, 18.5f)),
    TrapArea = new Aabb(new Vector3(-3.75f, 0, -8.75f), new Vector3(7.5f, 0, 17.5f)),
    MinSpawnGoalDistance = 6.0f,
    TrapHalfExtent = 1.0f,
    TrapOnPathProbability = onPath,
    RandomizeSpawnPosition = true,
    RandomizeSpawnFacing = true,
    RandomizeGoal = true,
    RandomizeTrap = true,
    MaxSampleAttempts = 100,
};

private static LayoutSample SceneDefaults() => new()
{
    SpawnPosition = new Vector3(0, 0, 6),
    SpawnYaw = 0.0f,
    GoalPosition = new Vector3(0, 0, -6),
    TrapPosition = new Vector3(0, 0, 0),
};

[TestCase]
public void Sample_IsDeterministicForOneSeed()
{
    LayoutSample first = LayoutSampler.Sample(new Random(42), Spec(), SceneDefaults());
    LayoutSample second = LayoutSampler.Sample(new Random(42), Spec(), SceneDefaults());

    AssertThat(first).IsEqual(second);
}

[TestCase]
public void Sample_DifferentSeedsGiveDifferentLayouts()
{
    LayoutSample first = LayoutSampler.Sample(new Random(1), Spec(), SceneDefaults());
    LayoutSample second = LayoutSampler.Sample(new Random(2), Spec(), SceneDefaults());

    AssertThat(first).IsNotEqual(second);
}

[TestCase]
public void Sample_AlwaysMeetsMinimumSpawnGoalDistance()
{
    for (int seed = 0; seed < 200; seed++)
    {
        LayoutSample sample = LayoutSampler.Sample(new Random(seed), Spec(), SceneDefaults());
        float distance = sample.SpawnPosition.DistanceTo(sample.GoalPosition);
        AssertThat(distance).IsGreaterEqual(6.0f);
    }
}

[TestCase]
public void Sample_DisabledAxesKeepSceneDefaults()
{
    LayoutSpec spec = Spec() with { RandomizeGoal = false, RandomizeSpawnFacing = false };
    LayoutSample sample = LayoutSampler.Sample(new Random(5), spec, SceneDefaults());

    AssertThat(sample.GoalPosition).IsEqual(new Vector3(0, 0, -6));
    AssertThat(sample.SpawnYaw).IsEqualApprox(0.0f, 1e-6f);
    // The enabled axis still varies.
    AssertThat(sample.SpawnPosition).IsNotEqual(new Vector3(0, 0, 6));
}

[TestCase]
public void Sample_ImpossibleSeparation_Throws()
{
    LayoutSpec spec = Spec() with { MinSpawnGoalDistance = 1000.0f, MaxSampleAttempts = 20 };

    AssertThrown(() => LayoutSampler.Sample(new Random(0), spec, SceneDefaults()))
        .IsInstanceOf<InvalidOperationException>();
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --filter "FullyQualifiedName~LayoutSamplerTests"
```

Expected: FAIL — `LayoutSample` and `Sample` do not exist.

- [ ] **Step 3: Create the LayoutSample record**

Create `maps/LayoutSample.cs`:

```csharp
using Godot;

namespace MazeBots;

/// One episode's layout. A null TrapPosition means the map has no trap to place.
public record LayoutSample
{
    public Vector3 SpawnPosition { get; init; }
    public float SpawnYaw { get; init; }
    public Vector3 GoalPosition { get; init; }
    public Vector3? TrapPosition { get; init; }
}
```

- [ ] **Step 4: Implement Sample**

Add to `maps/LayoutSampler.cs`:

```csharp
    /// Draws one layout. The draw order -- goal, spawn, yaw, trap -- is part of the
    /// seed-to-layout contract: reordering it silently invalidates every layout recorded
    /// under an older build.
    public static LayoutSample Sample(Random rng, LayoutSpec spec, LayoutSample sceneDefaults)
    {
        Vector3 goal = spec.RandomizeGoal
            ? SampleInAabb(rng, spec.GoalArea)
            : sceneDefaults.GoalPosition;

        Vector3 spawn = sceneDefaults.SpawnPosition;
        if (spec.RandomizeSpawnPosition)
        {
            int attempt = 0;
            do
            {
                if (++attempt > spec.MaxSampleAttempts)
                {
                    throw new InvalidOperationException(
                        $"No spawn at least {spec.MinSpawnGoalDistance} from the goal after "
                        + $"{spec.MaxSampleAttempts} attempts; SpawnArea is probably too small "
                        + "for MinSpawnGoalDistance.");
                }
                spawn = SampleInAabb(rng, spec.SpawnArea);
            }
            while (spawn.DistanceTo(goal) < spec.MinSpawnGoalDistance);
        }

        float yaw = spec.RandomizeSpawnFacing
            ? (float)(rng.NextDouble() * Mathf.Tau)
            : sceneDefaults.SpawnYaw;

        Vector3? trap = sceneDefaults.TrapPosition;
        if (spec.RandomizeTrap && sceneDefaults.TrapPosition.HasValue)
        {
            trap = rng.NextDouble() < spec.TrapOnPathProbability
                ? PointOnSegment(
                    spawn,
                    goal,
                    (float)rng.NextDouble(),
                    // Strictly inside +/- half-extent, so the trap actually intersects the
                    // direct route rather than merely touching it.
                    (float)(rng.NextDouble() * 2.0 - 1.0) * spec.TrapHalfExtent * 0.99f)
                : SampleInAabb(rng, spec.TrapArea);
        }

        return new LayoutSample
        {
            SpawnPosition = spawn,
            SpawnYaw = yaw,
            GoalPosition = goal,
            TrapPosition = trap,
        };
    }
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --filter "FullyQualifiedName~LayoutSamplerTests"
```

Expected: PASS, 9 tests.

- [ ] **Step 6: Commit**

```bash
git add maps/LayoutSample.cs maps/LayoutSampler.cs tests/LayoutSamplerTests.cs
git commit -m "Compose the per-episode layout sample"
```

---

### Task 7: Wire randomization into MapBase

**Files:**
- Modify: `maps/MapBase.cs`
- Test: `tests/MapBaseTests.cs` (create)

**Interfaces:**
- Consumes: `LayoutSpec`, `LayoutSample`, `LayoutSampler`, `ConfigSource`, `SpikeTrap.Reset()`
- Produces: `MapBase` exports `RandomizeLayout`, `SpawnArea`, `GoalArea`, `TrapArea`, `MinSpawnGoalDistance`, `TrapHalfExtent`, `TrapOnPathProbability`

`RandomizeLayout` defaults to **false**, so every existing scene behaves exactly as today.

Two ordering facts this task must honour:
- `GameRunnerBase.Reset()` reads `spawn.GlobalTransform` to place the player, so the layout must be committed *before* `Game.Reset()`.
- Godot readies children before parents, so `GameRunnerBase._Ready()` spawns the first player before `MapBase._Ready()` runs. `MapBase._Ready()` must call `Reset()` once, or episode 0 uses the scene-authored layout while every later episode is randomised.

- [ ] **Step 1: Write the failing test**

Create `tests/MapBaseTests.cs`:

```csharp
using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class MapBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RandomizeLayoutDisabled_KeepsSceneAuthoredPositions()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var map = (MapBase)runner.Scene();
        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        var spawn = game.GetChildren().OfType<SpawnMarker>().First();

        AssertThat(map.RandomizeLayout).IsFalse();
        AssertThat(spawn.GlobalPosition.Z).IsEqualApprox(6.0f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MismatchedLayoutConfigMap_DisablesRandomization()
    {
        // GoStraight loaded while the layout config declares GoStraightTrap: the ranges were
        // authored for different geometry, so randomization must switch itself off rather
        // than sample spawns against the wrong walls.
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var map = (MapBase)runner.Scene();

        AssertThat(map.RandomizeLayout).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RandomizeLayoutEnabled_MovesSpawnAndPlayerTogether()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraightTrap.tscn", true, false);
        var map = (MapBase)runner.Scene();
        map.RandomizeLayout = true;
        map.Reset();

        var game = map.GetChildren().OfType<GameRunnerBase>().First();
        var spawn = game.GetChildren().OfType<SpawnMarker>().First();
        var player = game.GetChildren().OfType<Player>().First();

        AssertThat(spawn.GlobalPosition).IsNotEqual(new Vector3(0, 0, 6));
        // The player must land on the NEW spawn, proving layout ran before Game.Reset().
        AssertThat(player.GlobalPosition.X).IsEqualApprox(spawn.GlobalPosition.X, 1e-4f);
        AssertThat(player.GlobalPosition.Z).IsEqualApprox(spawn.GlobalPosition.Z, 1e-4f);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
cd /Users/sauron/GodotProjects/maze_bots && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~MapBaseTests"
```

Expected: FAIL — `MapBase.RandomizeLayout` does not exist.

- [ ] **Step 3: Add exports and layout state to MapBase**

In `maps/MapBase.cs`, add above `_Ready`:

```csharp
    [Export] public bool RandomizeLayout = false;

    [Export] public Aabb SpawnArea = new(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f));
    [Export] public Aabb GoalArea = new(new Vector3(-4.25f, 0, -9.25f), new Vector3(8.5f, 0, 18.5f));
    [Export] public Aabb TrapArea = new(new Vector3(-3.75f, 0, -8.75f), new Vector3(7.5f, 0, 17.5f));
    [Export] public float MinSpawnGoalDistance = 6.0f;
    [Export] public float TrapHalfExtent = 1.0f;
    [Export] public float TrapOnPathProbability = 0.5f;

    private static readonly ConfigSource LayoutConfigSource =
        new("res://configs/layout_default.cfg", "--layout-config=");

    private LayoutSpec spec;
    private LayoutSample sceneDefaults;
    private SpawnMarker spawnMarker;
    private Goal goal;
    private SpikeTrap trap;
    private int envSeed;
    private int episodeIndex;
```

- [ ] **Step 4: Resolve nodes and seed in _Ready**

Extend `MapBase._Ready()`, after the existing `Game`/`Terrain` discovery and the `Game.GameEnded += GameEndedCallback` line:

```csharp
        spawnMarker = Game.GetChildren().OfType<SpawnMarker>().FirstOrDefault();
        goal = Game.GetChildren().OfType<Goal>().FirstOrDefault();
        trap = FindChildren("*", nameof(SpikeTrap), true, false).OfType<SpikeTrap>().FirstOrDefault();

        sceneDefaults = new LayoutSample
        {
            SpawnPosition = spawnMarker?.GlobalPosition ?? Vector3.Zero,
            SpawnYaw = spawnMarker?.GlobalRotation.Y ?? 0.0f,
            GoalPosition = goal?.GlobalPosition ?? Vector3.Zero,
            TrapPosition = trap?.GlobalPosition,
        };

        RandomizeLayout = LayoutConfigSource.GetBool(LayoutSpec.Section, "enabled", RandomizeLayout);
        spec = LayoutSpec.FromConfig(LayoutConfigSource, new LayoutSpec
        {
            SpawnArea = SpawnArea,
            GoalArea = GoalArea,
            TrapArea = TrapArea,
            MinSpawnGoalDistance = MinSpawnGoalDistance,
            TrapHalfExtent = TrapHalfExtent,
            TrapOnPathProbability = TrapOnPathProbability,
            RandomizeSpawnPosition = true,
            RandomizeSpawnFacing = true,
            RandomizeGoal = true,
            RandomizeTrap = true,
            MaxSampleAttempts = 100,
        });

        ValidateLayoutConfigMatchesMap();
        envSeed = ReadEnvSeed();

        // Children are ready before parents, so GameRunnerBase._Ready() has already spawned a
        // player at the scene-authored position. Reset once here or episode 0 would be the only
        // un-randomised episode -- exactly the off-by-one that hides for weeks.
        if (RandomizeLayout)
        {
            Reset();
        }
```

Add the seed reader. Note `--env_seed` is an *engine* argument placed before the `--` separator, unlike `--rl-config`, so it comes from `GetCmdlineArgs()`, not `GetCmdlineUserArgs()`:

```csharp
    /// A layout config names the map it was authored against. Loading one map's ranges
    /// against another's geometry would sample spawns inside walls, so this fails loudly at
    /// startup rather than producing subtly broken episodes.
    private void ValidateLayoutConfigMatchesMap()
    {
        string declared = LayoutConfigSource.GetString(LayoutSpec.Section, "map", "");
        if (!string.IsNullOrEmpty(declared) && declared != Name)
        {
            GD.PushError(
                $"Layout config '{LayoutConfigSource.ResolvedPath}' declares map '{declared}' "
                + $"but was loaded on '{Name}'.");
            RandomizeLayout = false;
        }
    }

    private const string EnvSeedPrefix = "--env_seed=";
    private const string LayoutSeedPrefix = "--layout-seed=";

    /// --layout-seed pins every episode to one layout, for debugging and deterministic
    /// playback; otherwise the per-episode seed is derived from --env_seed.
    private static int ReadEnvSeed()
    {
        string value = OS.GetCmdlineArgs()
            .FirstOrDefault(arg => arg.StartsWith(EnvSeedPrefix))
            ?.Substring(EnvSeedPrefix.Length);
        return int.TryParse(value, out int parsed) ? parsed : 0;
    }

    private static int? ReadLayoutSeed()
    {
        string value = OS.GetCmdlineUserArgs()
            .FirstOrDefault(arg => arg.StartsWith(LayoutSeedPrefix))
            ?.Substring(LayoutSeedPrefix.Length);
        return int.TryParse(value, out int parsed) ? parsed : null;
    }
```

- [ ] **Step 5: Apply the layout in Reset**

Replace `MapBase.Reset()`:

```csharp
    public void Reset()
    {
        if (RandomizeLayout)
        {
            ApplyLayout(episodeIndex++);
        }
        // Before Game.Reset(), which frees the old player: QueueFree() does not fire
        // BodyExited, so the trap would keep a disposed occupant.
        trap?.Reset();
        Game.Reset();
        Terrain.Reset();
    }

    private void ApplyLayout(int episode)
    {
        int seed = ReadLayoutSeed() ?? LayoutSampler.DeriveSeed(envSeed, episode);
        LayoutSample sample = LayoutSampler.Sample(new Random(seed), spec, sceneDefaults);

        if (spawnMarker is not null)
        {
            spawnMarker.GlobalPosition = sample.SpawnPosition;
            spawnMarker.GlobalRotation = new Vector3(0.0f, sample.SpawnYaw, 0.0f);
        }
        if (goal is not null)
        {
            goal.GlobalPosition = sample.GoalPosition;
        }
        if (trap is not null && sample.TrapPosition.HasValue)
        {
            trap.GlobalPosition = sample.TrapPosition.Value;
        }
    }
```

Add `using System;` and `using System.Linq;` to the file if not present.

- [ ] **Step 6: Run both suites**

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings
```

Expected: PASS in both, including the Task 1 and Task 2 regression tests.

- [ ] **Step 7: Commit**

```bash
git add maps/MapBase.cs tests/MapBaseTests.cs
git commit -m "Randomize the episode layout from MapBase"
```

---

### Task 8: Layout config files and export packing

**Files:**
- Create: `configs/layout_default.cfg`, `configs/layout_GoStraightTrap.cfg`, `configs/layout_GoStraightTrap_eval.cfg`
- Verify: `export_presets.cfg`

**Interfaces:**
- Consumes: `LayoutSpec.Section` and its key names from Task 4

Files are flat under `configs/`, not in a subdirectory: `export_presets.cfg`'s `include_filter` is `configs/*.cfg`, a flat glob that does not descend. A config that fails to pack falls back to defaults with only a log line, and this exact failure has already happened once in this project.

- [ ] **Step 1: Create the disabled default**

`configs/layout_default.cfg`:

```ini
# Layout randomization, off by default so existing scenes are unchanged.
[layout]
enabled = false
```

- [ ] **Step 2: Create the training config**

`configs/layout_GoStraightTrap.cfg`:

```ini
# Training layout distribution for GoStraightTrap.
#
# Areas are Aabb(position, size) in world XZ, derived from Simple.tscn's walls and the
# player's 0.25 collision radius. Widen these only against the real geometry: a spawn
# outside the walls puts the player in a solid body.
[layout]
enabled = true
map = "GoStraightTrap"

spawn_area = AABB(-4.5, 0, -9.5, 9.0, 0, 19.0)
goal_area = AABB(-4.25, 0, -9.25, 8.5, 0, 18.5)
trap_area = AABB(-3.75, 0, -8.75, 7.5, 0, 17.5)

min_spawn_goal_distance = 6.0
trap_half_extent = 1.0

# Below 1.0 on purpose: at 1.0 the trap always blocks the direct route and an
# unconditional detour is optimal again, which is the memorization this exists to break.
trap_on_path_probability = 0.5

randomize_spawn_position = true
randomize_spawn_facing = true
randomize_goal = true
randomize_trap = true

max_sample_attempts = 100
```

- [ ] **Step 3: Create the held-out eval config**

`configs/layout_GoStraightTrap_eval.cfg` — identical to the training config. The held-out split comes from the seed band (evaluate with `--seed 10000+`), not from different ranges; an eval distribution that differs from training measures something other than generalisation.

```ini
# Held-out evaluation layouts for GoStraightTrap.
#
# Deliberately identical to layout_GoStraightTrap.cfg. The held-out split comes from
# using a disjoint seed band (--seed 10000 and up) rather than a different distribution --
# evaluating on a distribution the policy never trained on would measure transfer, not
# generalization within the training distribution.
[layout]
enabled = true
map = "GoStraightTrap"

spawn_area = AABB(-4.5, 0, -9.5, 9.0, 0, 19.0)
goal_area = AABB(-4.25, 0, -9.25, 8.5, 0, 18.5)
trap_area = AABB(-3.75, 0, -8.75, 7.5, 0, 17.5)

min_spawn_goal_distance = 6.0
trap_half_extent = 1.0
trap_on_path_probability = 0.5

randomize_spawn_position = true
randomize_spawn_facing = true
randomize_goal = true
randomize_trap = true

max_sample_attempts = 100
```

- [ ] **Step 4: Verify the AABB literal round-trips**

Godot's `ConfigFile` text format must parse `AABB(...)` back to an `Aabb` variant. Confirm by loading the file:

```bash
cd /Users/sauron/GodotProjects/maze_bots && godot-mono --headless --path . --quit-after 2 -- --layout-config=res://configs/layout_GoStraightTrap.cfg 2>&1 | grep -i "could not load\|error" || echo "config loaded clean"
```

Expected: `config loaded clean`. If the AABB literal fails to parse, fall back to six float keys (`spawn_area_min_x` etc.) and update `LayoutSpec.FromConfig` and its test accordingly — record which form was used in the commit message.

- [ ] **Step 5: Confirm the export filter packs them**

```bash
cd /Users/sauron/GodotProjects/maze_bots && grep -n 'include_filter' export_presets.cfg
```

Expected: `include_filter="configs/*.cfg"` on both presets, which matches flat `configs/layout_*.cfg`. If a preset lacks it, add it.

- [ ] **Step 6: Commit**

```bash
git add configs/layout_default.cfg configs/layout_GoStraightTrap.cfg configs/layout_GoStraightTrap_eval.cfg
git commit -m "Add layout randomization configs for GoStraightTrap"
```

---

### Task 9: Pass --layout-config and --layout-seed through env_launch

**Repo:** `/Users/sauron/MLProjects`

**Files:**
- Modify: `rl_godot/env_launch.py`
- Test: `tests/rl_godot/test_env_launch.py`

**Interfaces:**
- Consumes: nothing
- Produces: `build_launch_cmd(..., layout_config: str | None = None, layout_seed: int | None = None)`; `_GodotEnvWithUserArgs` pops `layout_config` and `layout_seed` kwargs

`--layout-config` is a user arg (after `--`, like `--rl-config` and `--map`). `--layout-seed` is also a user arg. All three share the single `--` separator.

- [ ] **Step 1: Write the failing tests**

Add to `tests/rl_godot/test_env_launch.py`:

```python
def test_layout_config_and_seed_share_the_separator() -> None:
    cmd = build_launch_cmd(
        "/path/to/MazeBots.app",
        port=11008,
        seed=0,
        show_window=False,
        framerate=None,
        action_repeat=None,
        speedup=None,
        rl_config="watch",
        map_name="GoStraightTrap",
        layout_config="layout_GoStraightTrap",
        layout_seed=99,
    )
    tokens = cmd.split(" ")
    assert tokens.count("--") == 1
    separator_index = tokens.index("--")
    assert tokens[separator_index + 1 :] == [
        "--rl-config=res://configs/watch.cfg",
        "--map=GoStraightTrap",
        "--layout-config=res://configs/layout_GoStraightTrap.cfg",
        "--layout-seed=99",
    ]


def test_layout_args_omitted_when_unset() -> None:
    cmd = build_launch_cmd(
        "/path/to/MazeBots.app",
        port=11008,
        seed=0,
        show_window=False,
        framerate=None,
        action_repeat=None,
        speedup=None,
        rl_config=None,
        map_name=None,
    )
    assert "--" not in cmd.split(" ")
    assert "layout" not in cmd
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
cd /Users/sauron/MLProjects && uv run pytest tests/rl_godot/test_env_launch.py -q
```

Expected: FAIL — `build_launch_cmd() got an unexpected keyword argument 'layout_config'`.

- [ ] **Step 3: Extend build_launch_cmd**

In `rl_godot/env_launch.py`, add the two parameters after `map_name` and extend the `user_args` block:

```python
    layout_config: str | None = None,
    layout_seed: int | None = None,
```

```python
    if layout_config is not None:
        user_args.append(f"--layout-config=res://configs/{layout_config}.cfg")
    if layout_seed is not None:
        user_args.append(f"--layout-seed={layout_seed}")
```

Extend the docstring to describe both, matching the existing prose density.

- [ ] **Step 4: Extend the _launch_env override**

In `_GodotEnvWithUserArgs._launch_env`, pop and forward the new kwargs:

```python
        layout_config = kwargs.pop("layout_config", None)
        layout_seed = kwargs.pop("layout_seed", None)
```

and pass them positionally after `map_name` in the `build_launch_cmd` call.

- [ ] **Step 5: Run tests to verify they pass**

```bash
cd /Users/sauron/MLProjects && uv run pytest tests/rl_godot/ -q && uv run ruff check rl_godot/ tests/rl_godot/ && uv run black --check rl_godot/ tests/rl_godot/
```

Expected: all PASS, lint and format clean.

- [ ] **Step 6: Commit**

```bash
git add rl_godot/env_launch.py tests/rl_godot/test_env_launch.py
git commit -m "Pass --layout-config and --layout-seed through to maze_bots"
```

---

### Task 10: Expose the layout flags and --seed on the CLIs

**Repo:** `/Users/sauron/MLProjects`

**Files:**
- Modify: `rl_godot/constant_action_check.py`, `rl_godot/simple_ppo_train.py`, `rl_godot/play_model.py`
- Test: `tests/rl_godot/test_simple_ppo_train.py`, `tests/rl_godot/test_play_model.py`

**Interfaces:**
- Consumes: `build_launch_cmd` kwargs from Task 9
- Produces: `--layout-config`, `--layout-seed` on all three CLIs; `--seed` on `simple_ppo_train` and `play_model`

`--seed` is the base that `StableBaselinesGodotEnv` offsets per worker (`seed + p`). It has never been exposed, so every run to date used base 0. It is distinct from `--layout-seed`, which overrides the per-episode derivation entirely and pins one layout.

- [ ] **Step 1: Write the failing tests**

Add to `tests/rl_godot/test_simple_ppo_train.py`:

```python
def test_layout_config_requires_env_path() -> None:
    result = runner.invoke(app, ["--layout-config", "layout_GoStraightTrap"])
    assert result.exit_code != 0


def test_seed_reaches_the_env_constructor(tmp_path: Path) -> None:
    with patch("rl_godot.simple_ppo_train.StableBaselinesGodotEnv") as mock_env_cls:
        mock_env_cls.side_effect = RuntimeError("stop after construction")
        runner.invoke(
            app,
            [
                "--env-path", str(tmp_path / "MazeBots"),
                "--no-build",
                "--seed", "10000",
                "--layout-config", "layout_GoStraightTrap",
            ],
        )
    kwargs = mock_env_cls.call_args.kwargs
    assert kwargs["seed"] == 10000
    assert kwargs["layout_config"] == "layout_GoStraightTrap"
```

Mirror both into `tests/rl_godot/test_play_model.py` against `rl_godot.play_model.StableBaselinesGodotEnv`, adding `--model-path` so the model source validates.

- [ ] **Step 2: Run tests to verify they fail**

```bash
cd /Users/sauron/MLProjects && uv run pytest tests/rl_godot/ -q
```

Expected: FAIL — unknown options.

- [ ] **Step 3: Add the options to all three CLIs**

For each of `constant_action_check.py`, `simple_ppo_train.py`, `play_model.py`, add after the existing `map_name` option:

```python
    layout_config: str | None = typer.Option(
        None,
        "--layout-config",
        help="Layout randomization config under maze_bots/configs/, no .cfg extension "
        "(e.g. 'layout_GoStraightTrap'). Its sensor-independent ranges must suit the "
        "--map being loaded. Requires --env-path — there's no process to pass it to "
        "otherwise.",
    ),
    layout_seed: int | None = typer.Option(
        None,
        "--layout-seed",
        help="Pin every episode to one fixed layout instead of deriving a new one per "
        "episode from --seed. For debugging a specific layout and for deterministic "
        "playback. Requires --env-path.",
    ),
```

Add matching validation next to the existing `--map` check:

```python
    if layout_config is not None and env_path is None:
        raise typer.BadParameter("--layout-config requires --env-path")
    if layout_seed is not None and env_path is None:
        raise typer.BadParameter("--layout-seed requires --env-path")
```

Add `--seed` to `simple_ppo_train.py` and `play_model.py` only:

```python
    seed: int = typer.Option(
        0,
        "--seed",
        help="Base env seed. Worker p launches with seed + p, and each episode's layout "
        "is derived from it, so this selects the training layout distribution. Use a "
        "disjoint band (e.g. 10000+) for held-out evaluation.",
    ),
```

Pass all of them into each `StableBaselinesGodotEnv(...)` call as `seed=seed, layout_config=layout_config, layout_seed=layout_seed`. `constant_action_check` gets `layout_config`/`layout_seed` only — it has no `--seed`.

- [ ] **Step 4: Log the layout provenance to MLflow**

In `simple_ppo_train.py`, inside the existing `mlflow.log_params({...})` call, add:

```python
                "seed": seed,
                "layout_config": layout_config or "scene-defaults",
                "layout_config_sha256": _layout_config_digest(maze_bots_path, layout_config),
                "layout_seed": layout_seed if layout_seed is not None else "per-episode",
```

and add the helper above `main`:

```python
def _layout_config_digest(maze_bots_path: Path, layout_config: str | None) -> str:
    """SHA-256 of the layout config's contents, or "none" when scene defaults are used.

    The layout distribution depends on this file's contents, so the seed alone does not
    identify a training distribution -- without the digest a checkpoint exists whose
    layouts cannot be reconstructed.
    """
    if layout_config is None:
        return "none"
    path = maze_bots_path / "configs" / f"{layout_config}.cfg"
    if not path.is_file():
        return "missing"
    return hashlib.sha256(path.read_bytes()).hexdigest()
```

Add `import hashlib` at the top.

- [ ] **Step 5: Run tests, lint, format, type check**

```bash
cd /Users/sauron/MLProjects && uv run pytest tests/rl_godot/ -q && uv run ruff check rl_godot/ tests/rl_godot/ && uv run black --check rl_godot/ tests/rl_godot/
```

Expected: all PASS.

- [ ] **Step 6: Commit**

```bash
git add rl_godot/ tests/rl_godot/
git commit -m "Expose layout config, layout seed, and base seed on the launchers"
```

---

### Task 11: Forward the layout flags from remote/cli.py

**Repo:** `/Users/sauron/MLProjects`

**Files:**
- Modify: `remote/cli.py`

**Interfaces:**
- Consumes: the CLI flags from Task 10

- [ ] **Step 1: Extend the command builder**

In `remote/cli.py`, extend `_godot_check_command` with a `layout_config: str | None = None` parameter, mirroring the existing `map_name` handling:

```python
    if layout_config is not None:
        command += f" --layout-config {layout_config}"
```

- [ ] **Step 2: Add the option to godot_check and godot_run**

Add to both, next to the existing `map_name` option:

```python
    layout_config: str | None = typer.Option(
        None,
        "--layout-config",
        help="Layout randomization config under maze_bots/configs/, no .cfg extension "
        "(e.g. 'layout_GoStraightTrap') to pass through to the remote "
        "constant_action_check invocation.",
    ),
```

and pass it in both `run_remote(target, _godot_check_command(config, n_steps, rl_config, map_name, layout_config))` call sites.

- [ ] **Step 3: Verify**

```bash
cd /Users/sauron/MLProjects && uv run python -m remote godot check --help && uv run ruff check remote/ && uv run black --check remote/
```

Expected: `--layout-config` present in the help, lint and format clean.

- [ ] **Step 4: Commit**

```bash
git add remote/cli.py
git commit -m "Forward --layout-config to the pod-side interface check"
```

---

### Task 12: Document the feature

**Repo:** `/Users/sauron/MLProjects`

**Files:**
- Modify: `docs/rl_godot_project.md`

- [ ] **Step 1: Add a "Layout randomization" section**

Place it after "Selecting a map". Cover, matching the existing prose density:

- What is randomized per episode: spawn position, spawn facing, goal position, trap position.
- `--layout-config <name>` selects a config under `maze_bots/configs/`; without it, scene defaults apply and `RandomizeLayout` is false, so behaviour is unchanged.
- `--seed` sets the base env seed; worker `p` gets `seed + p`; each episode's layout derives from `(env_seed, episode_index)`.
- `--layout-seed <n>` pins one layout for every episode, for debugging and deterministic playback.
- Held-out evaluation uses a disjoint seed band (train `--seed 0`–`999`, evaluate `--seed 10000+`) against the same `layout_*_eval.cfg` distribution. The train/held-out success-rate gap is the generalization metric.
- MLflow records `seed`, `layout_config`, `layout_config_sha256`, and `layout_seed`; the seed alone does not identify a distribution because the config contents matter.
- The gotcha: `trap_on_path_probability` must stay below 1.0, or an unconditional detour is optimal again.
- The gotcha: layout configs must be flat under `configs/`, because `export_presets.cfg`'s `include_filter` is a non-recursive `configs/*.cfg`.

- [ ] **Step 2: Commit**

```bash
git add docs/rl_godot_project.md
git commit -m "Document layout randomization in the rl_godot project reference"
```

---

## Verification After All Tasks

- [ ] Both maze_bots suites green:

```bash
cd /Users/sauron/GodotProjects/maze_bots && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj && export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && DOTNET_ROLL_FORWARD=LatestMajor dotnet test MazeBots.csproj --settings integration.runsettings
```

- [ ] Python suite, lint, format green:

```bash
cd /Users/sauron/MLProjects && uv run pytest -q && uv run ruff check . && uv run black --check .
```

- [ ] End-to-end visual check — two runs with the same seed must produce identical layouts, and different seeds must differ:

```bash
cd /Users/sauron/MLProjects && uv run python -m rl_godot.constant_action_check \
  --env-path /Users/sauron/GodotProjects/maze_bots/build/macos/MazeBots \
  --map GoStraightTrap --rl-config watch \
  --layout-config layout_GoStraightTrap --layout-seed 7 --n-steps 40
```

- [ ] Confirm the trap channel is non-zero when the agent faces a trap — this is the first real check that the ray-height fix in `c9cd557` works, and it has never been observed.
