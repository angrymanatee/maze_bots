# Level Architecture Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the single `GameRunner` class with a `GameRunnerBase`/`GoalReachGame` split, move `Goal`/`Player`/`SpawnMarker` into a direct-children scene-tree structure under the game-mode root instead of nested inside a swappable `Map`, wire reward and episode-end notifications through `Player` to `ControllerBase`, and add a player-health-zero loss condition — per the decisions recorded in `docs/level_architecture.md`.

**Architecture:** `GameRunnerBase` (shared: `Result`, `TimeRemaining`, `GameEnded`, `CountdownTimer`, player-spawning at `SpawnMarker`s, `EndRound` helper) with `GoalReachGame : GameRunnerBase` as the concrete PvE mode (finds its own `Goal` children, "first winner wins," all-players-dead ends the round). `Goal` and `SpawnMarker` become direct children of `GoalReachGame` instead of nested in `Map`; `Map` (`maps/Simple.tscn`) becomes terrain-only. `Player` gains public `Health`/`RangedAttack` properties, an `AccumulateReward`/`OnGameEnded` passthrough to its own `ControllerBase`, and detects its own death via its own `Health.HealthChanged` subscription. `HUD` receives `GameRunnerBase`+`Player` pushed via `Bind()` instead of doing its own tree lookups.

**Tech Stack:** Godot 4.7.1 (Mono/C#), .NET, GdUnit4 for tests.

## Global Constraints

- Namespace: all first-party C# in `namespace MazeBots;` (file-scoped, one line after usings) — see `docs/claude/conventions.md`.
- Tests: GdUnit4, `[RequireGodotRuntime]` on any test touching a `GodotObject`-derived type; omit it for plain C# (see `docs/claude/conventions.md`).
- Build: `dotnet build`. Tests: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`. Headless smoke test: `godot-mono --headless --path . --quit-after 2`.
- New/moved `.tscn` files: do not hand-fabricate `uid=` attributes for brand-new files (omit them — Godot self-heals this on next editor scan, already validated behavior in this project). Where an `ext_resource` references an *existing* file that already has a known `uid`, include that exact `uid` (copy it from the file being referenced).
- This codebase does not use Godot's scene-inheritance feature anywhere (verified: `ManualController.tscn` is a fresh independent scene, not inherited from `ControllerBase.tscn`). Do not introduce scene inheritance in this plan — write each new `.tscn` as a fresh, independently-authored scene, matching that convention.
- Every task ends with `dotnet build` succeeding and the full test suite passing before commit.

---

### Task 1: Add `Team.None`

**Files:**
- Modify: `player/Player.cs:5-8`
- Test: `tests/PlayerTests.cs`

**Interfaces:**
- Produces: `Team.None` (new enum member, value `0`), `Team.NEUTRAL` remains but is no longer treated as a sentinel anywhere after this plan completes.

- [ ] **Step 1: Write the failing test**

Add to `tests/PlayerTests.cs` (inside the `PlayerTests` class):

```csharp
    [TestCase]
    public void Team_None_IsTheDefaultEnumValue()
    {
        AssertThat(default(Team)).IsEqual(Team.None);
    }
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "FullyQualifiedName~Team_None_IsTheDefaultEnumValue"`
Expected: FAIL (build error — `Team.None` does not exist yet)

- [ ] **Step 3: Add `Team.None`**

In `player/Player.cs`, change:

```csharp
public enum Team
{
    NEUTRAL, A, B, C, D
}
```

to:

```csharp
public enum Team
{
    None, NEUTRAL, A, B, C, D
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: PASS, all tests green (this only adds an enum member before existing ones that are referenced by name elsewhere, not by numeric value, so nothing else breaks)

- [ ] **Step 5: Commit**

```bash
git add player/Player.cs tests/PlayerTests.cs
git commit -m "Add Team.None as the real unset sentinel"
```

---

### Task 2: `GameResult` enum + `ControllerBase.OnGameEnded`/`AccumulateReward(float)`

**Files:**
- Create: `game/GameRunnerBase.cs` (enum only in this task; class body added in Task 6)
- Modify: `player/controllers/ControllerBase.cs`
- Modify: `game/GameRunner.cs:61-66` (remove a now-duplicate enum — see Step 1a; this file is fully deleted in Task 6, this is a transitional fix only)
- Test: `tests/ControllerBaseTests.cs`

**Interfaces:**
- Produces: `public enum GameResult { InProgress, Won, TimedOut, Died }` (namespace `MazeBots`); `ControllerBase.OnGameEnded(GameResult result, Player winner)` (virtual, no-op default); `ControllerBase.AccumulateReward(float delta)` (new overload).
- Consumes: `Player` (existing type, `player/Player.cs`).

- [ ] **Step 1: Create the `GameResult` enum**

Create `game/GameRunnerBase.cs`:

```csharp
namespace MazeBots;

public enum GameResult
{
    InProgress,
    Won,
    TimedOut,
    Died,
}
```

- [ ] **Step 1a: Remove the now-duplicate `GameResult` enum from the old `game/GameRunner.cs`**

At the time this task is executed, `game/GameRunner.cs` (the pre-Task-6 class this whole plan replaces) still exists on `main` and defines its own `enum GameResult { InProgress, Won, TimedOut }` at the bottom of the file. Step 1 just introduced a second, conflicting definition of the same name in the same namespace — `dotnet build` will fail with `CS0101: the namespace 'MazeBots' already contains a definition for 'GameResult'` if you don't remove the old one.

In `game/GameRunner.cs`, delete these lines from the end of the file:

```csharp
public enum GameResult
{
    InProgress,
    Won,
    TimedOut,
}
```

Leave the rest of `game/GameRunner.cs` (the `GameRunner` class itself) untouched — its `GameResult.InProgress`/`Won`/`TimedOut` references resolve to the new shared enum from Step 1, which is a strict superset of values, so its behavior is unchanged. This file is deleted entirely in Task 6 Step 6; this is a narrow, transitional unblock, not a redesign of it.

- [ ] **Step 2: Write the failing tests**

Add to `tests/ControllerBaseTests.cs` (check the file first — if it doesn't exist yet, create it with this full content; if it exists, add these two `[TestCase]` methods inside the existing `ControllerBaseTests` class):

```csharp
using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ControllerBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AccumulateReward_SingleArg_AddsDeltaToReward()
    {
        var controller = AutoFree(new ControllerBase());
        controller.reward = 5.0f;

        controller.AccumulateReward(2.5f);

        AssertThat(controller.reward).IsEqual(7.5f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OnGameEnded_DefaultImplementation_DoesNotThrow()
    {
        var controller = AutoFree(new ControllerBase());
        var player = AutoFree(GD.Load<PackedScene>("res://player/Player.tscn").Instantiate<Player>());

        controller.OnGameEnded(GameResult.Won, player);
    }
}
```

Note: `OnGameEnded_DefaultImplementation_DoesNotThrow` needs `using Godot;` at the top of the file for `GD.Load`/`PackedScene` — if the file doesn't already have it, add `using Godot;` as the first line.

- [ ] **Step 3: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "FullyQualifiedName~ControllerBaseTests"`
Expected: FAIL with a build error (`AccumulateReward(float)` and `OnGameEnded` don't exist yet)

- [ ] **Step 4: Implement**

In `player/controllers/ControllerBase.cs`, add two members to the `ControllerBase` class (after the existing `AccumulateReward(float oldReward, float newReward)` method):

```csharp
    public void AccumulateReward(float delta) => AccumulateReward(reward, reward + delta);

    public virtual void OnGameEnded(GameResult result, Player winner) { }
```

The full class should now read:

```csharp
using Godot;

namespace MazeBots;

public partial class ControllerBase : Node3D
{
    [Export] public float reward;

    public override void _Ready()
    {
        base._Ready();
        Reinitialize();
    }

    public virtual Command GetCommand() => new Command();

    public void Reinitialize()
    {
        reward = 0.0f;
    }

    public void AccumulateReward(float oldReward, float newReward)
    {
        reward += newReward - oldReward;
    }

    public void AccumulateReward(float delta) => AccumulateReward(reward, reward + delta);

    public virtual void OnGameEnded(GameResult result, Player winner) { }
}

public enum Action
{
    None,
    Melee,
    Ranged,
}

public struct Command
{

    public Vector3 direction;
    public Action action = Action.None;

    public Command(Vector3? direction = null, Action action = Action.None)
    {
        this.direction = direction ?? Vector3.Zero;
        this.action = action;
    }

}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: PASS, all tests green

- [ ] **Step 6: Commit**

```bash
git add game/GameRunnerBase.cs game/GameRunner.cs player/controllers/ControllerBase.cs tests/ControllerBaseTests.cs
git commit -m "$(cat <<'EOF'
Add GameResult enum and ControllerBase RL hooks

game/GameRunner.cs's own GameResult enum removed as part of this commit
(duplicate definition, same namespace) -- it now uses the shared one from
GameRunnerBase.cs. GameRunner.cs itself is unaffected and is deleted
entirely in Task 6.
EOF
)"
```

---

### Task 3: `Player` exposes `Health`/`RangedAttack`, gains `AccumulateReward` passthrough

**Files:**
- Modify: `player/Player.cs`
- Test: `tests/PlayerTests.cs`

**Interfaces:**
- Consumes: `ControllerBase.AccumulateReward(float delta)` (Task 2).
- Produces: `Player.Health` (public `Health` property), `Player.RangedAttack` (public `BasicRangedAttack` property), `Player.AccumulateReward(float amount)`.

- [ ] **Step 1: Write the failing tests**

Add to `tests/PlayerTests.cs`:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    public void Health_ExposesTheSameInstanceAsTheHealthChildNode()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.Health).IsEqual(player.GetNode<Health>("Health"));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RangedAttack_ExposesTheSameInstanceAsTheChildNode()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        AssertThat(player.RangedAttack).IsEqual(player.GetNode<BasicRangedAttack>("BasicRangedAttack"));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AccumulateReward_ForwardsToOwnController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = player.GetNode<ControllerBase>("Controller");

        player.AccumulateReward(3.0f);

        AssertThat(controller.reward).IsEqual(3.0f);
    }
```

This requires `using GdUnit4;` (for `ISceneRunner`) — confirm it's already imported at the top of `tests/PlayerTests.cs`; if not, add it.

- [ ] **Step 2: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "FullyQualifiedName~PlayerTests"`
Expected: FAIL with a build error (`Player.Health`, `Player.RangedAttack`, `Player.AccumulateReward` don't exist yet)

- [ ] **Step 3: Implement**

In `player/Player.cs`, add two public properties right after the private field declarations (after `private BasicRangedAttack rangedAttack;`, before `public override void _Ready()`):

```csharp
    public Health Health => health;
    public BasicRangedAttack RangedAttack => rangedAttack;
```

Add a public method after `Hit()`:

```csharp
    public void AccumulateReward(float amount) => controller.AccumulateReward(amount);
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: PASS, all tests green

- [ ] **Step 5: Commit**

```bash
git add player/Player.cs tests/PlayerTests.cs
git commit -m "Expose Player.Health/RangedAttack and add reward passthrough"
```

---

### Task 4: `Player` detects its own death (`Died` signal + `OnGameEnded` passthrough)

**Files:**
- Modify: `player/Player.cs`
- Test: `tests/PlayerTests.cs`

**Interfaces:**
- Consumes: `Health.HealthChanged(float current, float max)` (existing signal), `ControllerBase.OnGameEnded(GameResult, Player)` (Task 2).
- Produces: `Player.Died` signal (`[Signal] public delegate void DiedEventHandler(Player player);`), `Player.OnGameEnded(GameResult result, Player winner)` (public passthrough, also used by `GameRunnerBase` in Task 6).

- [ ] **Step 1: Write the failing tests**

Add to `tests/PlayerTests.cs`:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    public void HealthReachesZero_EmitsDied()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        Player capturedPlayer = null;
        player.Died += (Player p) => capturedPlayer = p;

        player.Health.CurrentHealth = 0f;

        AssertThat(capturedPlayer).IsEqual(player);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HealthReachesZero_OnlyEmitsDiedOnce()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        int emitCount = 0;
        player.Died += (Player p) => emitCount++;

        player.Health.CurrentHealth = 0f;
        player.Health.CurrentHealth = 0f;

        AssertThat(emitCount).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HealthAboveZero_DoesNotEmitDied()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        bool diedFired = false;
        player.Died += (Player p) => diedFired = true;

        player.Health.CurrentHealth = 5f;

        AssertThat(diedFired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OnGameEnded_ForwardsToOwnController()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();

        // Confirms this doesn't throw and is callable -- the default ControllerBase
        // implementation is a no-op, so there's no further observable state to assert
        // beyond "calling it doesn't crash" (see ControllerBaseTests for the no-op itself).
        player.OnGameEnded(GameResult.TimedOut, null);
    }
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "FullyQualifiedName~PlayerTests"`
Expected: FAIL with a build error (`Player.Died`, `Player.OnGameEnded` don't exist yet)

- [ ] **Step 3: Implement**

In `player/Player.cs`, add the signal declaration after the `Team` enum, before `public partial class Player`:

```csharp
public partial class Player : CharacterBody3D, IDamageable
{
    [Signal] public delegate void DiedEventHandler(Player player);

    [Export] public Team Team = Team.A;
```

Add a private field after the other private fields:

```csharp
    private bool hasDied;
```

Update `_Ready()` to subscribe to the Player's own `Health.HealthChanged`:

```csharp
    public override void _Ready()
    {
        base._Ready();
        controller = GetNode<ControllerBase>("Controller");
        cooldownTimer = GetNode<Timer>("CooldownTimer");
        health = GetNode<Health>("Health");
        meleeAttack = GetNode<BasicMeleeAttack>("BasicMeleeAttack");
        rangedAttack = GetNode<BasicRangedAttack>("BasicRangedAttack");
        meleeAttack.Reward += controller.AccumulateReward;
        rangedAttack.Reward += controller.AccumulateReward;
        health.HealthChanged += OnHealthChanged;
    }
```

Add two methods after `AccumulateReward` (added in Task 3):

```csharp
    public void OnGameEnded(GameResult result, Player winner) => controller.OnGameEnded(result, winner);

    private void OnHealthChanged(float current, float max)
    {
        if (hasDied || current > 0) return;
        hasDied = true;
        OnGameEnded(GameResult.Died, null);
        EmitSignal(SignalName.Died, this);
    }
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: PASS, all tests green

- [ ] **Step 5: Commit**

```bash
git add player/Player.cs tests/PlayerTests.cs
git commit -m "Player detects its own death and notifies its controller"
```

---

### Task 5: Create `SpawnMarker`

**Files:**
- Create: `game/SpawnMarker.cs`
- Create: `game/SpawnMarker.tscn`

**Interfaces:**
- Produces: `SpawnMarker` (a `Marker3D` subclass, no behavior — its `GlobalTransform` is read by `GameRunnerBase` in Task 6).

No test needed — this is a marker type with zero logic (matches project convention: tests cover behavior, not the mere existence of a type). Its correctness is exercised indirectly by Task 7's `GoalReachGameTests.Ready_SpawnsOnePlayerAtSpawnMarkerPosition`.

- [ ] **Step 1: Create the script**

Create `game/SpawnMarker.cs`:

```csharp
using Godot;

namespace MazeBots;

public partial class SpawnMarker : Marker3D
{
}
```

- [ ] **Step 2: Create the scene**

Create `game/SpawnMarker.tscn`:

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://game/SpawnMarker.cs" id="1"]

[node name="SpawnMarker" type="Marker3D"]
script = ExtResource("1")
```

- [ ] **Step 3: Verify it builds**

Run: `dotnet build`
Expected: `Build succeeded`, 0 errors

- [ ] **Step 4: Commit**

```bash
git add game/SpawnMarker.cs game/SpawnMarker.tscn
git commit -m "Add SpawnMarker"
```

---

### Task 6: Create `GameRunnerBase`, update `HUD` to match

**Files:**
- Modify: `game/GameRunnerBase.cs` (created in Task 2 with just the enum; add the class body)
- Create: `game/GameRunnerBase.tscn`
- Modify: `ui/HUD.cs`
- Test: `tests/GameRunnerBaseTests.cs` (new)

**Interfaces:**
- Consumes: `SpawnMarker` (Task 5), `Player.Health`/`Player.RangedAttack`/`Player.OnGameEnded` (Tasks 3-4).
- Produces: `GameRunnerBase.Result` (`GameResult`, public get), `GameRunnerBase.TimeRemaining` (`float`, public get), `GameRunnerBase.GameEnded` signal (`GameResult result, Player winner`), `GameRunnerBase.Players` (`protected List<Player>`, for `GoalReachGame` in Task 7 to use), `GameRunnerBase.EndRound(GameResult, Player)` (`protected`, for `GoalReachGame` in Task 7 to call), `HUD.Bind(GameRunnerBase runner, Player player)` (replaces the old `Bind(GameRunner runner)`).

- [ ] **Step 1: Write the failing tests**

Create `tests/GameRunnerBaseTests.cs`:

```csharp
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GameRunnerBaseTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void Result_InitialState_IsInProgress()
    {
        using var runner = ISceneRunner.Load("res://game/GameRunnerBase.tscn", true, false);
        var gameRunner = (GameRunnerBase)runner.Scene();

        AssertThat(gameRunner.Result).IsEqual(GameResult.InProgress);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CountdownTimerFiring_TransitionsResultToTimedOut()
    {
        using var runner = ISceneRunner.Load("res://game/GameRunnerBase.tscn", true, false);
        var gameRunner = (GameRunnerBase)runner.Scene();

        var countdownTimer = gameRunner.GetNode<Timer>("CountdownTimer");
        countdownTimer.Stop();
        countdownTimer.WaitTime = 0.05;
        countdownTimer.Start();

        GameResult capturedResult = GameResult.InProgress;
        gameRunner.GameEnded += (result, winner) => capturedResult = result;

        await runner.SimulateFrames(10, 20);

        AssertThat(gameRunner.Result).IsEqual(GameResult.TimedOut);
        AssertThat(capturedResult).IsEqual(GameResult.TimedOut);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CountdownTimerFiringTwice_OnlyEndsRoundOnce()
    {
        using var runner = ISceneRunner.Load("res://game/GameRunnerBase.tscn", true, false);
        var gameRunner = (GameRunnerBase)runner.Scene();

        var countdownTimer = gameRunner.GetNode<Timer>("CountdownTimer");
        countdownTimer.Stop();
        countdownTimer.WaitTime = 0.05;
        countdownTimer.OneShot = false;
        countdownTimer.Start();

        int emitCount = 0;
        gameRunner.GameEnded += (result, winner) => emitCount++;

        await runner.SimulateFrames(20, 20);

        AssertThat(emitCount).IsEqual(1);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "FullyQualifiedName~GameRunnerBaseTests"`
Expected: FAIL — `res://game/GameRunnerBase.tscn` doesn't exist yet, and `GameRunnerBase` has no class body yet

- [ ] **Step 3: Implement `GameRunnerBase`**

Replace the full contents of `game/GameRunnerBase.cs` with:

```csharp
using Godot;
using System.Collections.Generic;
using System.Linq;

namespace MazeBots;

public partial class GameRunnerBase : Node3D
{
    [Export] public float TimeLimitSeconds = 60.0f;
    [Export] public PackedScene PlayerScene;

    [Signal] public delegate void GameEndedEventHandler(GameResult result, Player winner);

    public GameResult Result { get; private set; } = GameResult.InProgress;

    public float TimeRemaining => (float)countdownTimer.TimeLeft;

    protected List<Player> Players { get; } = new();

    private Timer countdownTimer;

    public override void _Ready()
    {
        base._Ready();

        countdownTimer = GetNode<Timer>("CountdownTimer");
        countdownTimer.WaitTime = TimeLimitSeconds;
        countdownTimer.Timeout += OnCountdownTimeout;
        countdownTimer.Start();

        foreach (SpawnMarker spawn in GetChildren().OfType<SpawnMarker>())
        {
            if (PlayerScene == null)
            {
                GD.PushError("GameRunnerBase has SpawnMarker children but no PlayerScene assigned.");
                break;
            }
            Player player = PlayerScene.Instantiate<Player>();
            AddChild(player);
            player.GlobalTransform = spawn.GlobalTransform;
            Players.Add(player);
        }

        if (Players.Count == 0)
        {
            GD.PushError("GameRunnerBase found no SpawnMarker children; no Player was spawned.");
        }

        GetNode<HUD>("HUD").Bind(this, Players.Count > 0 ? Players[0] : null);
    }

    protected void EndRound(GameResult result, Player winner)
    {
        if (Result != GameResult.InProgress) return;
        Result = result;
        countdownTimer.Stop();
        foreach (Player player in Players)
        {
            player.OnGameEnded(result, winner);
        }
        EmitSignal(SignalName.GameEnded, Variant.From(result), winner);
    }

    private void OnCountdownTimeout()
    {
        EndRound(GameResult.TimedOut, null);
    }
}

public enum GameResult
{
    InProgress,
    Won,
    TimedOut,
    Died,
}
```

- [ ] **Step 4: Create `game/GameRunnerBase.tscn`**

```
[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://game/GameRunnerBase.cs" id="1_script"]
[ext_resource type="PackedScene" uid="uid://damv8sxblkofg" path="res://ui/HUD.tscn" id="2_hud"]

[node name="GameRunnerBase" type="Node3D"]
script = ExtResource("1_script")

[node name="CountdownTimer" type="Timer" parent="."]
one_shot = true

[node name="HUD" parent="." instance=ExtResource("2_hud")]
```

- [ ] **Step 5: Update `HUD.Bind()`**

Replace the full contents of `ui/HUD.cs` with:

```csharp
using System;
using Godot;

namespace MazeBots;

public partial class HUD : CanvasLayer
{
    private GameRunnerBase gameRunner;
    private Health health;
    private BasicRangedAttack rangedAttack;

    private Label timeLabel;
    private Label healthLabel;
    private Label ammoLabel;
    private Label resultLabel;

    private int lastDisplayedSeconds = -1;

    public override void _Ready()
    {
        base._Ready();

        timeLabel = GetNode<Label>("Margin/VBox/TimeLabel");
        healthLabel = GetNode<Label>("Margin/VBox/HealthLabel");
        ammoLabel = GetNode<Label>("Margin/VBox/AmmoLabel");
        resultLabel = GetNode<Label>("Margin/VBox/ResultLabel");
    }

    // Called by GameRunnerBase._Ready() once its Player(s) are spawned. GameRunnerBase
    // owns discovering/spawning Player, so it pushes the reference in rather than HUD
    // searching for it -- and it has to be pushed rather than read in HUD's own _Ready(),
    // since HUD's _Ready() (a child of GameRunnerBase) runs before GameRunnerBase's own
    // _Ready() (Godot runs children's _Ready() before their parent's).
    public void Bind(GameRunnerBase runner, Player player)
    {
        gameRunner = runner;
        gameRunner.GameEnded += OnGameEnded;

        if (player == null)
        {
            GD.PushError("HUD.Bind() called with a null Player; health/ammo display will stay blank.");
            return;
        }
        health = player.Health;
        rangedAttack = player.RangedAttack;

        health.HealthChanged += OnHealthChanged;
        rangedAttack.AmmoChanged += OnAmmoChanged;

        // Signals only fire on change, so read the current values directly once up front.
        OnHealthChanged(health.CurrentHealth, health.MaxHealth);
        OnAmmoChanged(rangedAttack.CurrentAmmo, rangedAttack.MaxAmmo);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (gameRunner == null || gameRunner.Result != GameResult.InProgress) return;
        UpdateTimeLabel(gameRunner.TimeRemaining);
    }

    private void UpdateTimeLabel(float secondsRemaining)
    {
        int wholeSeconds = Math.Max(0, (int)Math.Floor(secondsRemaining));
        if (wholeSeconds == lastDisplayedSeconds) return;
        lastDisplayedSeconds = wholeSeconds;
        timeLabel.Text = FormatTime(secondsRemaining);
    }

    private void OnHealthChanged(float current, float max)
    {
        healthLabel.Text = $"Health: {Health.FormatHealthText(current, max)}";
    }

    private void OnAmmoChanged(int current, int max)
    {
        ammoLabel.Text = $"Ammo: {current}/{max}";
    }

    private void OnGameEnded(GameResult result, Player winner)
    {
        resultLabel.Text = result switch
        {
            GameResult.Won => "You win!",
            GameResult.TimedOut => "Time's up!",
            GameResult.Died => "You died!",
            _ => "",
        };
        resultLabel.Visible = true;
    }

    // No Godot engine calls here (plain System.Math), so this is unit-testable
    // without a running Godot runtime.
    public static string FormatTime(float secondsRemaining)
    {
        float clamped = Math.Max(secondsRemaining, 0f);
        int totalSeconds = (int)Math.Floor(clamped);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes}:{seconds:00}";
    }
}
```

Note: `tests/HUDTests.cs` needs no changes in this task — its `FormatTime` tests are unaffected, and `Bind()`'s new two-argument behavior is exercised end-to-end by `GoalReachGameTests` in Task 7 (there's no production `GameRunnerBase`+`Player` combination to bind against until then).

At this point, nothing in the project references `game/GameRunner.cs`/`GameRunner.tscn` (the old class) for compilation purposes yet except `Main.tscn`, which is a scene-file reference, not a C# compile dependency — `dotnet build` will still succeed. `game/GameRunner.cs`'s old `HUD.Bind(GameRunner)` call is now a compile error since `HUD.Bind` takes `GameRunnerBase` — this is expected and gets resolved in Task 7 when the old file is deleted.

- [ ] **Step 6: Delete the now-broken old `GameRunner.cs`/`.tscn`/tests (superseded by this task and Task 7)**

```bash
git rm game/GameRunner.cs game/GameRunner.cs.uid game/GameRunner.tscn tests/GameRunnerTests.cs
```

- [ ] **Step 7: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: PASS, all tests green (note: `Main.tscn` now points at a deleted file — this does not affect `dotnet build`/`dotnet test`, only a headless scene load. That's resolved in Task 7. Do not run the headless smoke test yet.)

- [ ] **Step 8: Commit**

```bash
git add game/GameRunnerBase.cs game/GameRunnerBase.tscn ui/HUD.cs tests/GameRunnerBaseTests.cs
git commit -m "Add GameRunnerBase; update HUD.Bind() to match; remove old GameRunner"
```

---

### Task 7: Cutover — `Goal` moves and changes signature, `GoalReachGame`, scene wiring

**Files:**
- Move + Modify: `terrain/Goal.cs` → `game/Goal.cs`
- Move + Modify: `terrain/Goal.tscn` → `game/Goal.tscn`
- Move: `terrain/Goal.cs.uid` → `game/Goal.cs.uid`
- Create: `game/GoalReachGame.cs`
- Create: `game/GoalReachGame.tscn`
- Modify: `maps/Simple.tscn`
- Modify: `Main.tscn`
- Modify: `player/Player.tscn`
- Modify: `tests/GoalTests.cs`
- Create: `tests/GoalReachGameTests.cs`

**Interfaces:**
- Consumes: `GameRunnerBase.Players`/`EndRound` (Task 6, `protected`), `Player.AccumulateReward`/`Died` (Tasks 3-4), `SpawnMarker` (Task 5).
- Produces: `Goal.Winner(Player player)` (changed from `Winner(Team team)`), `Goal.RewardValue` (`[Export] float`), `GoalReachGame : GameRunnerBase`.

- [ ] **Step 1: Move and update `Goal`**

```bash
git mv terrain/Goal.cs game/Goal.cs
git mv terrain/Goal.tscn game/Goal.tscn
git mv terrain/Goal.cs.uid game/Goal.cs.uid
```

Replace the full contents of `game/Goal.cs` with:

```csharp
using Godot;

namespace MazeBots;

public partial class Goal : Area3D
{
    [Export] public float RewardValue = 1.0f;

    [Signal] public delegate void WinnerEventHandler(Player player);

    private void OnBodyEntered(Node3D body)
    {
        if (body is not Player player) return;
        EmitSignal(SignalName.Winner, player);
    }
}
```

Replace the full contents of `game/Goal.tscn` with (same `uid`s as before — only the `path` changes since the file moved, and the `groups=["Goal"]` tag is removed since nothing does a group lookup for `Goal` anymore, per the decisions in `docs/level_architecture.md`):

```
[gd_scene format=3 uid="uid://d0bn4n1qhcclw"]

[ext_resource type="Script" uid="uid://bdruro55yddyx" path="res://game/Goal.cs" id="1_n34sw"]

[sub_resource type="CylinderShape3D" id="CylinderShape3D_cm816"]
height = 1.5

[sub_resource type="StandardMaterial3D" id="StandardMaterial3D_doese"]
transparency = 1
albedo_color = Color(0.050980393, 0.8784314, 0.12156863, 0.62352943)
disable_receive_shadows = true

[sub_resource type="TorusMesh" id="TorusMesh_cm816"]
material = SubResource("StandardMaterial3D_doese")
inner_radius = 0.4
outer_radius = 0.5

[node name="Goal" type="Area3D" unique_id=1049222619]
collision_layer = 0
collision_mask = 2
script = ExtResource("1_n34sw")

[node name="CollisionShape3D" type="CollisionShape3D" parent="." unique_id=415285890]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0.001, 1, 0)
shape = SubResource("CylinderShape3D_cm816")

[node name="MeshInstance3D" type="MeshInstance3D" parent="." unique_id=944415749]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0.25, 0)
mesh = SubResource("TorusMesh_cm816")

[connection signal="body_entered" from="." to="." method="OnBodyEntered"]
```

- [ ] **Step 2: Update `tests/GoalTests.cs`**

Replace the full contents of `tests/GoalTests.cs` with:

```csharp
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void BodyEntered_ViaSceneWiring_FiresWinnerWithPlayer()
    {
        var goal = AutoFree(GD.Load<PackedScene>("res://game/Goal.tscn").Instantiate<Goal>());
        var player = AutoFree(GD.Load<PackedScene>("res://player/Player.tscn").Instantiate<Player>());

        Player capturedPlayer = null;
        goal.Winner += (Player p) => capturedPlayer = p;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        AssertThat(capturedPlayer).IsEqual(player);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BodyEntered_NonPlayerBody_DoesNotFireWinner()
    {
        var goal = AutoFree(GD.Load<PackedScene>("res://game/Goal.tscn").Instantiate<Goal>());
        var notPlayer = AutoFree(new Node3D());

        bool winnerFired = false;
        goal.Winner += (Player p) => winnerFired = true;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, notPlayer);

        AssertThat(winnerFired).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RewardValue_DefaultsToOne()
    {
        var goal = AutoFree(new Goal());
        AssertThat(goal.RewardValue).IsEqual(1.0f);
    }
}
```

- [ ] **Step 3: Run tests to verify the build breaks as expected**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: FAIL to build — nothing else references `Goal` yet at this point in the task, so this should actually only fail if there's a stray reference; if it fails to build citing a missing `res://terrain/Goal.tscn` reference elsewhere, that's `maps/Simple.tscn` (a scene file, not a compile error) — proceed to the next step regardless of whether `dotnet build` is clean here, since the full picture isn't wired until Step 6.

- [ ] **Step 4: Create `GoalReachGame`**

Create `game/GoalReachGame.cs`:

```csharp
using Godot;
using System.Linq;

namespace MazeBots;

public partial class GoalReachGame : GameRunnerBase
{
    private int aliveCount;

    public override void _Ready()
    {
        base._Ready();

        aliveCount = Players.Count;
        foreach (Player player in Players)
        {
            player.Died += OnPlayerDied;
        }

        foreach (Goal goal in GetChildren().OfType<Goal>())
        {
            goal.Winner += (Player player) => OnGoalWinner(player, goal.RewardValue);
        }
    }

    private void OnGoalWinner(Player player, float rewardValue)
    {
        if (Result != GameResult.InProgress) return;
        player.AccumulateReward(rewardValue);
        EndRound(GameResult.Won, player);
    }

    private void OnPlayerDied(Player player)
    {
        aliveCount -= 1;
        if (aliveCount > 0) return;
        EndRound(GameResult.Died, null);
    }
}
```

- [ ] **Step 5: Remove `Goal`/`Player` from `maps/Simple.tscn`**

Replace the full contents of `maps/Simple.tscn` with:

```
[gd_scene format=3 uid="uid://fj5juqu6ns8n"]

[ext_resource type="PackedScene" uid="uid://byu3p35qtfdor" path="res://terrain/Floor.tscn" id="1_1f5yx"]
[ext_resource type="PackedScene" uid="uid://bww8atp8dlr3m" path="res://terrain/Wall.tscn" id="1_1q8xr"]
[ext_resource type="PackedScene" uid="uid://l7xlm8wv7mh8" path="res://ui/Camera.tscn" id="4_camera"]

[node name="Simple" type="Node3D" unique_id=1001734314]

[node name="DirectionalLight3D" type="DirectionalLight3D" parent="." unique_id=780630016]
transform = Transform3D(-4.371139e-08, -0.9659258, 0.25881907, 0, 0.25881907, 0.9659258, -1, 4.222196e-08, -1.1313341e-08, 0, 10, 0)

[node name="Camera" parent="." unique_id=145321463 instance=ExtResource("4_camera")]

[node name="Floor" parent="." unique_id=2019905251 instance=ExtResource("1_1f5yx")]

[node name="Wall" parent="." unique_id=922787377 instance=ExtResource("1_1q8xr")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, -5, 0, 0)
Size = Vector3(0.5, 3, 20)

[node name="Wall2" parent="." unique_id=1610061225 instance=ExtResource("1_1q8xr")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 5, 0, 0)
Size = Vector3(0.5, 3, 20)

[node name="Wall3" parent="." unique_id=847879264 instance=ExtResource("1_1q8xr")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, -10)
Size = Vector3(10, 3, 0.5)

[node name="Wall4" parent="." unique_id=631542677 instance=ExtResource("1_1q8xr")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 10)
Size = Vector3(10, 3, 0.5)
```

(Removed the `Player` and `Goal` `ext_resource` entries and their `[node]` blocks; `DirectionalLight3D` and `Camera` stay — they're scene-dressing, not "goals, spawns, or players," and moving them wasn't part of any decision made this session.)

- [ ] **Step 6: Remove the now-unused `"Player"` group tag from `player/Player.tscn`**

In `player/Player.tscn`, change:

```
[node name="Player" type="CharacterBody3D" groups=["Player"] unique_id=1058307672]
```

to:

```
[node name="Player" type="CharacterBody3D" unique_id=1058307672]
```

- [ ] **Step 7: Create `game/GoalReachGame.tscn`**

```
[gd_scene load_steps=6 format=3]

[ext_resource type="Script" path="res://game/GoalReachGame.cs" id="1_script"]
[ext_resource type="PackedScene" uid="uid://damv8sxblkofg" path="res://ui/HUD.tscn" id="2_hud"]
[ext_resource type="PackedScene" uid="uid://fj5juqu6ns8n" path="res://maps/Simple.tscn" id="3_map"]
[ext_resource type="PackedScene" path="res://game/Goal.tscn" id="4_goal"]
[ext_resource type="PackedScene" path="res://game/SpawnMarker.tscn" id="5_spawn"]
[ext_resource type="PackedScene" uid="uid://csu5p2bxjpd0q" path="res://player/Player.tscn" id="6_player"]

[node name="GoalReachGame" type="Node3D"]
script = ExtResource("1_script")
PlayerScene = ExtResource("6_player")

[node name="CountdownTimer" type="Timer" parent="."]
one_shot = true

[node name="HUD" parent="." instance=ExtResource("2_hud")]

[node name="Map" parent="." instance=ExtResource("3_map")]

[node name="Goal" parent="." instance=ExtResource("4_goal")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, -8)

[node name="SpawnMarker" parent="." instance=ExtResource("5_spawn")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0.5, 5)
```

(The `Goal` and `SpawnMarker` transforms match exactly where `Goal` and `Player` used to sit in `maps/Simple.tscn` — same maze, same validated positions, just moved up a level in the tree.)

- [ ] **Step 8: Repoint `Main.tscn`**

Replace the full contents of `Main.tscn` with:

```
[gd_scene format=3 uid="uid://duy4bm3r1o7w4"]

[ext_resource type="PackedScene" path="res://game/GoalReachGame.tscn" id="1_gamerunner"]

[node name="Main" type="Node3D" unique_id=230690417]

[node name="GoalReachGame" parent="." unique_id=1001734314 instance=ExtResource("1_gamerunner")]
```

- [ ] **Step 9: Write the failing `GoalReachGame` tests**

Create `tests/GoalReachGameTests.cs`:

```csharp
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalReachGameTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void Ready_SpawnsOnePlayerAtSpawnMarkerPosition()
    {
        using var runner = ISceneRunner.Load("res://game/GoalReachGame.tscn", true, false);
        var game = (GoalReachGame)runner.Scene();

        var spawnMarker = game.GetNode<SpawnMarker>("SpawnMarker");
        var player = game.GetNode<Player>("Player");

        AssertThat(player).IsNotNull();
        AssertThat(player.GlobalPosition).IsEqual(spawnMarker.GlobalPosition);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GoalReached_TransitionsResultToWon_AndGrantsReward()
    {
        using var runner = ISceneRunner.Load("res://game/GoalReachGame.tscn", true, false);
        var game = (GoalReachGame)runner.Scene();
        var goal = game.GetNode<Goal>("Goal");
        var player = game.GetNode<Player>("Player");
        var controller = player.GetNode<ControllerBase>("Controller");

        float rewardBefore = controller.reward;

        goal.EmitSignal(Area3D.SignalName.BodyEntered, player);

        AssertThat(game.Result).IsEqual(GameResult.Won);
        AssertThat(controller.reward).IsEqual(rewardBefore + goal.RewardValue);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AllPlayersDead_TransitionsResultToDied()
    {
        using var runner = ISceneRunner.Load("res://game/GoalReachGame.tscn", true, false);
        var game = (GoalReachGame)runner.Scene();
        var player = game.GetNode<Player>("Player");

        player.Health.CurrentHealth = 0f;

        AssertThat(game.Result).IsEqual(GameResult.Died);
    }
}
```

- [ ] **Step 10: Run the full test suite**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: PASS, all tests green (this now includes `GoalTests`, `GoalReachGameTests`, and every earlier task's tests)

- [ ] **Step 11: Run the headless smoke test**

Run: `godot-mono --headless --path . --quit-after 2`
Expected: clean run, no scene-parse or `_Ready()` errors (a `WARNING: ... invalid UID ... using text path instead` for the brand-new `.tscn` files is expected and harmless — it self-resolves on next load, same as observed earlier in this project's history; that is not a failure)

- [ ] **Step 12: Commit**

```bash
git add game/Goal.cs game/Goal.tscn game/Goal.cs.uid game/GoalReachGame.cs game/GoalReachGame.tscn \
        maps/Simple.tscn Main.tscn player/Player.tscn tests/GoalTests.cs tests/GoalReachGameTests.cs
git commit -m "Move Goal under game/, add GoalReachGame, rewire the scene tree"
```

---

## Self-Review Notes

- **Spec coverage:** All four resolved open questions from `docs/level_architecture.md` are covered — `GameRunnerBase`/`GoalReachGame` split (Tasks 6-7), multi-`Goal`/`SpawnMarker` via typed children (Task 7), player-health-zero via `Player.Died` + `GoalReachGame`'s all-dead aggregate (Tasks 4, 7), `Team.None`/nullable-`Player`-on-win-signals (Tasks 1, 7). The reward-routing three-way split (`Goal` owns value, `GameRunner` routes, `Player` passes through) is covered across Tasks 3 and 7. The `Player`-notifies-`Controller`-directly design (not via `GameRunner`↔RL) is covered in Tasks 2 and 4, consumed by Task 6's `EndRound`.
- **Not in this plan, by design:** the future level-swapping config (explicitly "not designed, don't build yet" per the design doc), `terrain/traps/` (no traps exist yet — nothing to move), any actual RL policy/training loop (only the `ControllerBase` hooks it would use).
- **Type consistency check:** `Player.OnGameEnded(GameResult, Player)` (Task 4) matches the call site in `GameRunnerBase.EndRound` (Task 6). `Goal.Winner(Player)` (Task 7) matches the subscription in `GoalReachGame._Ready()` (Task 7, same task). `HUD.Bind(GameRunnerBase, Player)` (Task 6) matches the call site in `GameRunnerBase._Ready()` (Task 6, same task). `SpawnMarker` (Task 5) is referenced by type in `GameRunnerBase._Ready()` (Task 6) — verified consistent.
- **Correction made during execution:** the original version of Task 2 didn't account for `game/GameRunner.cs` (the pre-existing class this plan replaces) still defining its own `GameResult` enum until Task 6 deletes it — introducing the new shared enum in Task 2 collided with it (`CS0101` duplicate definition). Fixed by adding Task 2 Step 1a (remove just the old enum block from `game/GameRunner.cs`, leaving the rest of that file untouched until its full deletion in Task 6). Caught by the agent executing Task 2, who correctly stopped and asked rather than guessing past a scope boundary — flagging here in case any other task has a similar blind spot the same way.
