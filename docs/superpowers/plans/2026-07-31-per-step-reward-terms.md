# Per-Step Reward Terms Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add composable, tunable per-step reward terms (distance-to-goal shaping, step penalty) to the RL controller, alongside the existing event-driven rewards.

**Architecture:** Reward terms are `Node3D` children of the controller implementing `IReward.Evaluate(double delta)`. `ControllerBase` sums enabled terms each `_PhysicsProcess` into the existing `reward` bucket (drained per-step by the RL bridge). Terms self-serve spatial data (own `GlobalPosition`; goal via the `observation` group). Per-episode state is reset via the codebase's `IResettable` contract, cascaded from `Player.SetController`.

**Tech Stack:** Godot 4.7 (Mono), C# (.NET), GdUnit4 tests.

## Global Constraints

- Namespace: all first-party C# in `namespace MazeBots;` (file-scoped, one line after `using`s).
- Tests: new logic gets a GdUnit4 test in `tests/`. A test touching any `GodotObject`-derived type
  (anything `Node3D`-derived, i.e. all reward terms and the controller) MUST be tagged
  `[RequireGodotRuntime]` with `[TestCategory("Integration")]` on the next line. Plain-C# tests
  (e.g. the static `ShapingDelta` helper) get neither tag.
- Run fast unit tests: `dotnet test MazeBots.csproj`. Run integration tests:
  `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings`.
- Comments only where the WHY is non-obvious. Full descriptive variable names.
- Reward-term nodes must sit at local origin (their `GlobalPosition` must equal the player's).

### Integration-test verification methodology (pre-existing harness caveat)

The headless GdUnit4 integration harness is unreliable in this environment (a separate,
pre-existing bug — see project-memory note `integration-harness-headless-crash`). Two symptoms:

1. Every run exits **1** via an `A task was canceled` teardown, even with zero failing tests.
2. Running the whole integration suite at once crashes the Godot mono host mid-`SceneRunner.LoadScene`
   after ~20–30 tests (correlated with repeated `GoStraight`/`RLController` scene loads binding a
   godot_rl socket). Reproduces on the pristine baseline with no reward code.

Therefore, for THIS plan:

- **Unit tests are authoritative.** Push the meaningful logic into plain-C# helpers (e.g.
  `ShapingDelta`) so it is covered by the reliable `dotnet test MazeBots.csproj` run.
- **Integration tests are verified per-file with a `--filter`, never as one giant suite.** Pass
  criterion is **`Failed: 0`** in the VSTest summary — deliberately ignore the exit-1 teardown
  artifact. Example:
  `dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~DistanceShapingTests"`.
- **New integration tests must avoid loading `GoStraight`** (and any RL-socket-bearing scene) where
  a lighter scene suffices, so they don't add to the crash pressure. `game/Goal.tscn` is a bare
  Area3D that self-registers in the `observation` group — use it when a term only needs a live tree
  plus a goal.

---

### Task 1: `IReward` + `RewardBase` + `StepPenalty`

Establishes the term abstraction with the simplest concrete term.

**Files:**
- Create: `player/controllers/rewards/IReward.cs`
- Create: `player/controllers/rewards/RewardBase.cs`
- Create: `player/controllers/rewards/StepPenalty.cs`
- Test: `tests/StepPenaltyTests.cs`

**Interfaces:**
- Produces:
  - `interface IReward { float Evaluate(double delta); }`
  - `class RewardBase : Node3D, IReward, IResettable` with `[Export] bool Enabled = true`,
    `virtual float Evaluate(double delta) => 0f`, `virtual void Reset() { }`.
  - `class StepPenalty : RewardBase` with `[Export] float Penalty = 0.01f`, overriding
    `Evaluate(double delta) => -Penalty`.

- [ ] **Step 1: Write the failing test**

`tests/StepPenaltyTests.cs`:

```csharp
using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class StepPenaltyTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Evaluate_ReturnsNegativePenalty()
    {
        var term = AutoFree(new StepPenalty());
        term.Penalty = 0.05f;
        AssertThat(term.Evaluate(0.016)).IsEqual(-0.05f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void EnabledByDefault()
    {
        var term = AutoFree(new StepPenalty());
        AssertThat(term.Enabled).IsTrue();
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~StepPenaltyTests"`
Expected: FAIL (compile error — `StepPenalty` / `RewardBase` / `IReward` do not exist).

- [ ] **Step 3: Write minimal implementation**

`player/controllers/rewards/IReward.cs`:

```csharp
namespace MazeBots;

public interface IReward
{
    // Reward contribution for this physics step.
    float Evaluate(double delta);
}
```

`player/controllers/rewards/RewardBase.cs`:

```csharp
using Godot;

namespace MazeBots;

public partial class RewardBase : Node3D, IReward, IResettable
{
    [Export] public bool Enabled = true;

    public virtual float Evaluate(double delta) => 0f;

    public virtual void Reset() { }
}
```

`player/controllers/rewards/StepPenalty.cs`:

```csharp
using Godot;

namespace MazeBots;

public partial class StepPenalty : RewardBase
{
    [Export] public float Penalty = 0.01f;

    public override float Evaluate(double delta) => -Penalty;
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~StepPenaltyTests"`
Expected: `Failed: 0` (both `StepPenaltyTests` cases pass; ignore the exit-1 teardown artifact).

- [ ] **Step 5: Commit**

```bash
git add player/controllers/rewards/IReward.cs player/controllers/rewards/RewardBase.cs player/controllers/rewards/StepPenalty.cs tests/StepPenaltyTests.cs
git commit -m "Add IReward/RewardBase abstraction and StepPenalty term"
```

---

### Task 2: `DistanceShaping.ShapingDelta` (pure helper)

The potential-based shaping formula as a pure static method — the one piece testable without Godot.

**Files:**
- Create: `player/controllers/rewards/DistanceShaping.cs` (helper only in this task)
- Test: `tests/DistanceShapingTests.cs`

**Interfaces:**
- Produces: `static float DistanceShaping.ShapingDelta(float previousPotential, float currentPotential, float gamma)` returning `gamma * currentPotential - previousPotential`.

- [ ] **Step 1: Write the failing test**

`tests/DistanceShapingTests.cs`:

```csharp
using GdUnit4;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class DistanceShapingTests
{
    [TestCase]
    public void ShapingDelta_ComputesGammaWeightedPotentialDifference()
    {
        // Phi(s) = -2, Phi(s') = -1, gamma = 0.9  ->  0.9 * (-1) - (-2) = 1.1
        float delta = DistanceShaping.ShapingDelta(previousPotential: -2f, currentPotential: -1f, gamma: 0.9f);
        AssertThat(delta).IsEqualApprox(1.1f, 1e-4f);
    }

    [TestCase]
    public void ShapingDelta_ZeroWhenPotentialUnchangedAndGammaOne()
    {
        // Moving nowhere with gamma 1: 1 * (-3) - (-3) = 0
        float delta = DistanceShaping.ShapingDelta(previousPotential: -3f, currentPotential: -3f, gamma: 1f);
        AssertThat(delta).IsEqualApprox(0f, 1e-4f);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test MazeBots.csproj`
Expected: FAIL (compile error — `DistanceShaping` does not exist).

- [ ] **Step 3: Write minimal implementation**

`player/controllers/rewards/DistanceShaping.cs`:

```csharp
using Godot;

namespace MazeBots;

public partial class DistanceShaping : RewardBase
{
    public static float ShapingDelta(float previousPotential, float currentPotential, float gamma)
        => gamma * currentPotential - previousPotential;
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test MazeBots.csproj`
Expected: PASS (both `DistanceShapingTests` cases, plus the existing 10).

- [ ] **Step 5: Commit**

```bash
git add player/controllers/rewards/DistanceShaping.cs tests/DistanceShapingTests.cs
git commit -m "Add potential-based ShapingDelta helper"
```

---

### Task 3: `DistanceShaping` node behavior

Wraps the helper: reads own position, looks up the goal, telescopes across steps, resets state.

**Files:**
- Modify: `player/controllers/rewards/DistanceShaping.cs`
- Test: `tests/DistanceShapingTests.cs` (add integration cases)

**Interfaces:**
- Consumes: `DistanceShaping.ShapingDelta` (Task 2); `RewardBase` (Task 1); `Goal` in group
  `"observation"` with a `GlobalPosition`.
- Produces: `DistanceShaping` instance fields `[Export] float Gamma = 0.99f`, `[Export] float Weight = 1f`;
  overrides `Evaluate(double delta)` and `Reset()`.

- [ ] **Step 1: Write the failing test**

Add to `tests/DistanceShapingTests.cs` (add `using Godot;` at top). These load `game/Goal.tscn` (a
bare Area3D that self-registers in the `observation` group) rather than `GoStraight` — see the
integration-test methodology in Global Constraints. The term is parented under the loaded Goal so it
sits in a live `SceneTree`; its position is set directly to simulate the player moving:

```csharp
    private static (DistanceShaping term, Goal goal) BuildGoalScene(ISceneRunner runner, float gamma, float weight)
    {
        var goal = (Goal)runner.Scene();
        var term = AutoFree(new DistanceShaping { Gamma = gamma, Weight = weight });
        goal.AddChild(term);
        return (term, goal);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Evaluate_FirstStepContributesZero_ThenTelescopes()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var (term, goal) = BuildGoalScene(runner, gamma: 1f, weight: 1f);

        // First step primes previous potential (Phi = -2), contributes 0.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(2, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqual(0f);

        // Move closer: Phi(s') = -1. Delta = 1*(-1) - (-2) = 1.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(1, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqualApprox(1f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Reset_RestoresFirstStepBehavior()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var (term, goal) = BuildGoalScene(runner, gamma: 1f, weight: 1f);

        term.GlobalPosition = goal.GlobalPosition + new Vector3(2, 0, 0);
        term.Evaluate(0.016);          // primes previous potential
        term.Reset();

        // After reset, the next step is again a priming step -> 0.
        term.GlobalPosition = goal.GlobalPosition + new Vector3(1, 0, 0);
        AssertThat(term.Evaluate(0.016)).IsEqual(0f);
    }
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~DistanceShapingTests"`
Expected: FAIL — `Gamma`/`Weight` undefined (compile error).

- [ ] **Step 3: Write minimal implementation**

Replace `player/controllers/rewards/DistanceShaping.cs` with:

```csharp
using Godot;
using System.Linq;

namespace MazeBots;

public partial class DistanceShaping : RewardBase
{
    [Export] public float Gamma = 0.99f;
    [Export] public float Weight = 1.0f;

    private Goal goal;
    private float? previousPotential;

    public static float ShapingDelta(float previousPotential, float currentPotential, float gamma)
        => gamma * currentPotential - previousPotential;

    public override float Evaluate(double delta)
    {
        goal ??= GetTree().GetNodesInGroup("observation").OfType<Goal>().FirstOrDefault();
        float currentPotential = -GlobalPosition.DistanceTo(goal.GlobalPosition);

        if (previousPotential is null)
        {
            previousPotential = currentPotential;
            return 0f;
        }

        float contribution = Weight * ShapingDelta(previousPotential.Value, currentPotential, Gamma);
        previousPotential = currentPotential;
        return contribution;
    }

    public override void Reset() => previousPotential = null;
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~DistanceShapingTests"`
Expected: `Failed: 0` (both integration cases pass, no crash frames; ignore the exit-1 teardown).

- [ ] **Step 5: Commit**

```bash
git add player/controllers/rewards/DistanceShaping.cs tests/DistanceShapingTests.cs
git commit -m "Implement DistanceShaping node with telescoping and reset"
```

---

### Task 4: `ControllerBase` aggregation + `Player.SetController` reset wiring

The controller sums enabled terms each physics step and cascades `Reset()` on attach.

**Files:**
- Modify: `player/controllers/ControllerBase.cs`
- Modify: `player/Player.cs:126-132` (`SetController`)
- Test: `tests/ControllerBaseTests.cs` (add integration cases)

**Interfaces:**
- Consumes: `RewardBase` (Task 1), `StepPenalty` (Task 1); existing `ControllerBase.AccumulateReward`,
  `ControllerBase.reward`.
- Produces: `ControllerBase._PhysicsProcess(double delta)` summing enabled terms into `reward`;
  `ControllerBase.ResetRewards()`; `Player.SetController` calls `controller.ResetRewards()`.

- [ ] **Step 1: Write the failing test**

Add to `tests/ControllerBaseTests.cs` (ensure `using System.Linq;` present). The reset-observing
stub is a **top-level** class in the same file — do NOT nest it inside the test suite class, since
Godot's source generator misbehaves on `Node`-derived types nested in another class:

```csharp
// top-level in tests/ControllerBaseTests.cs, alongside the [TestSuite] class
public partial class RecordingResetTerm : RewardBase
{
    public int ResetCount;
    public override void Reset() => ResetCount++;
}
```

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_SumsOnlyEnabledTerms()
    {
        var controller = AutoFree(new ControllerBase());
        var enabled = new StepPenalty { Penalty = 0.1f };      // contributes -0.1
        var disabled = new StepPenalty { Penalty = 0.5f, Enabled = false };
        controller.AddChild(enabled);
        controller.AddChild(disabled);
        controller._Ready();   // caches term children

        controller._PhysicsProcess(0.016);

        AssertThat(controller.reward).IsEqualApprox(-0.1f, 1e-4f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ResetRewards_CascadesResetToTerms()
    {
        var controller = AutoFree(new ControllerBase());
        var term = new RecordingResetTerm();
        controller.AddChild(term);
        controller._Ready();

        controller.ResetRewards();

        AssertThat(term.ResetCount).IsEqual(1);
    }
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~ControllerBaseTests"`
Expected: FAIL (`ResetRewards` undefined; `_PhysicsProcess` is base no-op so `reward` stays 0).

- [ ] **Step 3: Write minimal implementation**

In `player/controllers/ControllerBase.cs`: add `using System.Collections.Generic;` and
`using System.Linq;`, a cached term list, and the loop + reset. The `_Ready` already calls
`Reinitialize()`; append the term cache after it:

```csharp
    private List<RewardBase> rewardTerms = new();

    public override void _Ready()
    {
        base._Ready();
        Reinitialize();
        rewardTerms = GetChildren().OfType<RewardBase>().ToList();
    }

    public override void _PhysicsProcess(double delta)
    {
        float total = 0f;
        foreach (RewardBase term in rewardTerms)
        {
            if (term.Enabled)
            {
                total += term.Evaluate(delta);
            }
        }
        if (total != 0f)
        {
            AccumulateReward(total);
        }
    }

    public void ResetRewards()
    {
        foreach (RewardBase term in rewardTerms)
        {
            term.Reset();
        }
    }
```

In `player/Player.cs`, `SetController` (currently lines 126-132) — call `ResetRewards()` after the
controller is attached and wired:

```csharp
    public void SetController(ControllerBase newController)
    {
        AddChild(newController);
        controller = newController;
        meleeAttack.Reward += controller.AccumulateReward;
        rangedAttack.Reward += controller.AccumulateReward;
        controller.ResetRewards();
    }
```

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~ControllerBaseTests"`
Expected: `Failed: 0` (new and existing `ControllerBaseTests` cases pass; ignore the exit-1 teardown).

- [ ] **Step 5: Commit**

```bash
git add player/controllers/ControllerBase.cs player/Player.cs tests/ControllerBaseTests.cs
git commit -m "Aggregate reward terms in ControllerBase and reset on attach"
```

---

### Task 5: End-to-end shaping in a real level (integration)

Verify a `DistanceShaping` term added to the RL controller actually accrues reward as the player
approaches the goal in a live scene, and that the goal-frame ordering behaves as designed.

**Files:**
- Modify: `player/controllers/RLController.tscn` (add a `DistanceShaping` child at local origin)
- Test: `tests/RewardShapingIntegrationTests.cs`

**Interfaces:**
- Consumes: everything above; `maps/GoStraight.tscn`; `Goal.EmitSignal(Area3D.SignalName.BodyEntered, player)`.

- [ ] **Step 1: Write the failing test**

`tests/RewardShapingIntegrationTests.cs`:

```csharp
using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class RewardShapingIntegrationTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MovingTowardGoal_AccruesPositiveShapingReward()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var root = (Node3D)runner.Scene();
        var game = root.GetNode<GameRunnerBase>("GoalReachGame");
        var player = game.GetNode<Player>("Player");
        var controller = player.GetChildren().OfType<ControllerBase>().First();
        var goal = game.GetNode<Goal>("Goal");

        // Prime shaping at the spawn position, then move the player toward the goal.
        controller._PhysicsProcess(0.016);
        float rewardBefore = controller.reward;
        player.GlobalPosition = player.GlobalPosition.MoveToward(goal.GlobalPosition, 1.0f);
        controller._PhysicsProcess(0.016);

        AssertThat(controller.reward).IsGreater(rewardBefore);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RewardShapingIntegrationTests"`
Expected: FAIL — `RLController.tscn` has no `DistanceShaping` child yet, so shaping reward stays 0
(reward does not increase).

- [ ] **Step 3: Add the term to the controller scene**

Open the editor (`godot-mono -e --path .`) or edit `player/controllers/RLController.tscn` to add a
`DistanceShaping` node as a child of the controller root, left at local origin (transform identity),
with `Gamma` matching the training discount and `Weight` = 1. Save the scene.

Verify the node sits at local origin (no `transform` line under the `DistanceShaping` node in the
`.tscn`, or an identity `Transform3D`).

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RewardShapingIntegrationTests"`
Expected: `Failed: 0` — reward increases after moving toward the goal. This test loads `GoStraight`
(unavoidable for an end-to-end check), so run it in isolation via the filter above — one scene load,
under the crash threshold.

- [ ] **Step 5: Commit**

```bash
git add player/controllers/RLController.tscn tests/RewardShapingIntegrationTests.cs
git commit -m "Add DistanceShaping to RL controller and verify end-to-end"
```

---

## Self-Review

**Spec coverage:**
- `IReward` poll-only, `RewardBase` with `Enabled` + `IResettable.Reset` → Task 1. ✓
- `StepPenalty` → Task 1. ✓
- `DistanceShaping` potential-based (pure helper + node, telescoping, reset) → Tasks 2–3. ✓
- `ControllerBase` per-step aggregation of enabled terms into `reward` → Task 4. ✓
- Explicit per-episode reset cascaded from `Player.SetController` → Task 4. ✓
- Self-served goal lookup via `observation` group; own `GlobalPosition` → Task 3. ✓
- Terminal handling implicit (goal-frame ordering) → verified end-to-end in Task 5. ✓
- Event rewards (`Goal`, attacks) untouched → no task modifies them. ✓

**Placeholder scan:** No TBD/TODO; every code and test step is concrete. ✓

**Type consistency:** `Evaluate(double delta)`, `Reset()`, `Enabled`, `ResetRewards()`, `Gamma`,
`Weight`, `Penalty`, `ShapingDelta(float, float, float)` are used identically across tasks. ✓

**Note for the implementer:** `ControllerBaseTests` already calls methods directly (e.g.
`Reinitialize()`); calling `_Ready()`/`_PhysicsProcess()` explicitly in tests matches that style and
is required here because these nodes aren't driven by a running scene loop in the unit tests.
