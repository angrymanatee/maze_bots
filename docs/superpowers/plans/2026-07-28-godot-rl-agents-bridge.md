# Godot RL Agents C#/GDScript Bridge Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Wire `RLController` (C#) to the vendored `godot_rl_agents` addon's `AIController3D`/`Sync`
protocol via a small GDScript shim, using Callable injection (mirroring `AIController3D.init()`)
instead of the GDScript child reaching upward into its parent.

**Architecture:** A new GDScript node `rl_agent.gd` (`extends AIController3D`) lives as a child of
`RLController` in `RLController.tscn`. `RLController.cs` injects two `Callable`s into it at
`_Ready()` (`GetObservationVector`, `PopReward`) that `rl_agent.gd`'s `get_obs()`/`get_reward()`
call directly — no `get_parent()` lookup on the GDScript side. The reverse direction (`Sync` →
`set_action` → `RLController.GetCommand()`) is a plain downward call, since `RLController` already
owns the child via the scene tree.

**Tech Stack:** Godot 4.7 (Mono/C#), GDScript, GdUnit4 for tests.

Full design rationale: `docs/superpowers/specs/2026-07-28-godot-rl-agents-integration-design.md`.

## Global Constraints

- First-party C# stays in the `MazeBots` namespace; vendored code under `addons/` is exempt and
  must not be modified (`docs/claude/conventions.md`).
- New gameplay logic gets a GdUnit4 test in `tests/`; tag `[RequireGodotRuntime]` for anything
  touching a `GodotObject`-derived type (`docs/claude/conventions.md`).
- Out of scope (per the design spec): final action-space encoding beyond a `direction` vector,
  observation encoding beyond flattened `Observation.Position`, placing a `Sync` node in a
  level/test scene, and anything Python-side.
- Prefer instantiating `RLController` from its packed scene (`RLController.tscn`) in tests over
  bare `new RLController()` — `RLController` now has scene-defined children (`RLAgent`) that a
  bare `new` bypasses entirely, the same class of bug documented in
  `docs/claude/bug-history.md` under "`Goal.tscn`: `body_entered` connection pointed at the wrong
  method name."

---

### Task 1: `RLController.GetObservationVector()`

**Files:**
- Modify: `player/controllers/RLController.cs`
- Test: `tests/RLControllerTests.cs`

**Interfaces:**
- Consumes: `RLController.CollectObservations()` (existing, `player/controllers/RLController.cs`),
  `Observation` struct with `Vector3 Position` field (`player/controllers/IObservation.cs`).
- Produces: `public float[] GetObservationVector()` on `RLController` — flattens each observation's
  `Position` into `[X, Y, Z]`, concatenated in `CollectObservations()`'s enumeration order.

- [ ] **Step 1: Write the failing test**

Add to `tests/RLControllerTests.cs`:

```csharp
[TestCase]
[RequireGodotRuntime]
public void GetObservationVector_FlattensGoalPosition()
{
    using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
    var goStraight = (Node3D)runner.Scene();
    var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
    var goal = game.GetNode<Goal>("Goal");
    var controller = AutoFree(new RLController());
    game.AddChild(controller);

    var obs = controller.GetObservationVector();

    AssertThat(obs).IsEqual(new float[]
    {
        goal.GlobalPosition.X, goal.GlobalPosition.Y, goal.GlobalPosition.Z,
    });
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter GetObservationVector_FlattensGoalPosition`
Expected: build error — `GetObservationVector` does not exist on `RLController`.

- [ ] **Step 3: Write minimal implementation**

In `player/controllers/RLController.cs`, add alongside `CollectObservations()`:

```csharp
public float[] GetObservationVector() =>
    CollectObservations()
        .SelectMany(observation => new[] { observation.Position.X, observation.Position.Y, observation.Position.Z })
        .ToArray();
```

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter GetObservationVector_FlattensGoalPosition`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add player/controllers/RLController.cs tests/RLControllerTests.cs
git commit -m "Add RLController.GetObservationVector for RL obs flattening"
```

---

### Task 2: `RLController.PopReward()`

**Files:**
- Modify: `player/controllers/RLController.cs`
- Test: `tests/RLControllerTests.cs`

**Interfaces:**
- Consumes: `ControllerBase.reward` field, `ControllerBase.AccumulateReward(float, float)` (existing,
  `player/controllers/ControllerBase.cs`).
- Produces: `public float PopReward()` on `RLController` — returns current `reward`, then zeroes it.

- [ ] **Step 1: Write the failing test**

Add to `tests/RLControllerTests.cs`:

```csharp
[TestCase]
[RequireGodotRuntime]
public void PopReward_ReturnsAccumulatedRewardAndResetsToZero()
{
    var controller = AutoFree(new RLController());
    controller.AccumulateReward(0f, 4.5f);

    var popped = controller.PopReward();

    AssertThat(popped).IsEqual(4.5f);
    AssertThat(controller.reward).IsEqual(0.0f);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter PopReward_ReturnsAccumulatedRewardAndResetsToZero`
Expected: build error — `PopReward` does not exist on `RLController`.

- [ ] **Step 3: Write minimal implementation**

In `player/controllers/RLController.cs`, add:

```csharp
public float PopReward()
{
    float value = reward;
    reward = 0.0f;
    return value;
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter PopReward_ReturnsAccumulatedRewardAndResetsToZero`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add player/controllers/RLController.cs tests/RLControllerTests.cs
git commit -m "Add RLController.PopReward for RL reward bridging"
```

---

### Task 3: `rl_agent.gd` shim + Callable-injected `get_obs`/`get_reward` bridge

**Files:**
- Create: `player/controllers/rl_agent.gd`
- Modify: `player/controllers/RLController.tscn`
- Modify: `player/controllers/RLController.cs`
- Modify: `tests/RLControllerTests.cs`

**Interfaces:**
- Consumes: `RLController.GetObservationVector()` and `RLController.PopReward()` (Tasks 1–2).
- Produces (GDScript, `rl_agent.gd`, `extends AIController3D`):
  - `func init_bridge(get_obs: Callable, pop_reward: Callable) -> void` — stores both as fields.
  - `func get_obs() -> Dictionary` — returns `{"obs": <injected get_obs Callable>.call()}`.
  - `func get_reward() -> float` — returns `<injected pop_reward Callable>.call()`.
- Produces (C#, `RLController.cs`): `private Node rlAgentNode` field, set in a new
  `public override void _Ready()` that also calls `rlAgentNode.Call("init_bridge", ...)`. Later
  tasks (4) read `rlAgentNode`.

- [ ] **Step 1: Update the existing scene-bypassing test and write failing bridge tests**

In `tests/RLControllerTests.cs`, change `CollectObservations_IncludesGoalObservation` to
instantiate from the packed scene instead of `new RLController()` (a bare `new` will not have the
`RLAgent` child this task adds, and `_Ready()` will need it):

```csharp
[TestCase]
[RequireGodotRuntime]
public void CollectObservations_IncludesGoalObservation()
{
    using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
    var goStraight = (Node3D)runner.Scene();
    var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
    var goal = game.GetNode<Goal>("Goal");
    var controller = AutoFree(GD.Load<PackedScene>("res://player/controllers/RLController.tscn").Instantiate<RLController>());
    game.AddChild(controller);

    var observations = controller.CollectObservations().ToList();

    AssertThat(observations).Contains(new Observation(ObservationKind.Goal, goal.GlobalPosition));
}
```

Add two new tests to the same file:

```csharp
[TestCase]
[RequireGodotRuntime]
public void RLAgent_GetObs_ReturnsObservationVectorFromController()
{
    using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
    var goStraight = (Node3D)runner.Scene();
    var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
    var goal = game.GetNode<Goal>("Goal");
    var controller = AutoFree(GD.Load<PackedScene>("res://player/controllers/RLController.tscn").Instantiate<RLController>());
    game.AddChild(controller);
    var rlAgentNode = controller.GetNode("RLAgent");

    var result = (Godot.Collections.Dictionary)rlAgentNode.Call("get_obs");
    var obs = (float[])result["obs"];

    AssertThat(obs).IsEqual(new float[]
    {
        goal.GlobalPosition.X, goal.GlobalPosition.Y, goal.GlobalPosition.Z,
    });
}

[TestCase]
[RequireGodotRuntime]
public void RLAgent_GetReward_ReturnsAndResetsControllerReward()
{
    using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
    var controller = (RLController)runner.Scene();
    controller.AccumulateReward(0f, 2.0f);
    var rlAgentNode = controller.GetNode("RLAgent");

    var result = (float)rlAgentNode.Call("get_reward");

    AssertThat(result).IsEqual(2.0f);
    AssertThat(controller.reward).IsEqual(0.0f);
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "RLAgent_GetObs_ReturnsObservationVectorFromController|RLAgent_GetReward_ReturnsAndResetsControllerReward|CollectObservations_IncludesGoalObservation"`
Expected: FAIL — `RLController.tscn` has no `"RLAgent"` child yet, so `GetNode("RLAgent")` errors
(and once `_Ready()` is added in Step 4 below, every scene-instantiated `RLController` will fail
until the child and script exist — implement Steps 3–4 together before re-running).

- [ ] **Step 3: Create `rl_agent.gd`**

Create `player/controllers/rl_agent.gd`:

```gdscript
extends AIController3D

var _get_obs: Callable
var _pop_reward: Callable


func init_bridge(get_obs: Callable, pop_reward: Callable) -> void:
	_get_obs = get_obs
	_pop_reward = pop_reward


func get_obs() -> Dictionary:
	return {"obs": _get_obs.call()}


func get_reward() -> float:
	return _pop_reward.call()
```

- [ ] **Step 4: Wire `RLController.tscn` and `RLController.cs`**

Update `player/controllers/RLController.tscn`:

```
[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://player/controllers/RLController.cs" id="1"]
[ext_resource type="Script" path="res://player/controllers/rl_agent.gd" id="2"]

[node name="RLController" type="Node3D"]
script = ExtResource("1")

[node name="RLAgent" type="Node3D" parent="."]
script = ExtResource("2")
```

In `player/controllers/RLController.cs`, add a field and `_Ready()` override (before
`CollectObservations()`):

```csharp
private Node rlAgentNode;

public override void _Ready()
{
    base._Ready();
    rlAgentNode = GetNode("RLAgent");
    rlAgentNode.Call("init_bridge", Callable.From(GetObservationVector), Callable.From(PopReward));
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: all tests PASS, including the three touched/added above. Run the full suite (not just
the filtered set) here since `_Ready()` now touches every `RLController` instantiated from its
packed scene, including in other test files.

- [ ] **Step 6: Commit**

```bash
git add player/controllers/rl_agent.gd player/controllers/RLController.tscn player/controllers/RLController.cs tests/RLControllerTests.cs
git commit -m "Bridge RLController obs/reward into godot_rl_agents via Callable injection"
```

---

### Task 4: Action space + `set_action`/`GetCommand` bridge

**Files:**
- Modify: `player/controllers/rl_agent.gd`
- Modify: `player/controllers/RLController.cs`
- Modify: `tests/RLControllerTests.cs`

**Interfaces:**
- Consumes: `rlAgentNode` field (Task 3), `Command` struct with `Vector3 direction` /
  `Action action` (existing, `player/controllers/ControllerBase.cs`).
- Produces (GDScript, `rl_agent.gd`): `var last_action: Dictionary = {}`,
  `func get_action_space() -> Dictionary` (single `"direction"` key, `{"size": 2, "action_type":
  "continuous"}`), `func set_action(action) -> void` (stores into `last_action`),
  `func get_last_action() -> Dictionary` (returns `last_action`).
- Produces (C#, `RLController.cs`): `public override Command GetCommand()` — reads
  `rlAgentNode.Call("get_last_action")`; if the `"direction"` key is absent, returns
  `new Command()`; otherwise builds `new Command(new Vector3(x, 0f, z))` from the two-element
  `direction` array (`x` = index 0, `z` = index 1 — no vertical/attack component yet, per the
  design spec's open action-space TODO).

- [ ] **Step 1: Write the failing tests**

Add to `tests/RLControllerTests.cs`:

```csharp
[TestCase]
[RequireGodotRuntime]
public void GetCommand_WithNoActionSet_ReturnsDefaultCommand()
{
    using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
    var controller = (RLController)runner.Scene();

    var command = controller.GetCommand();

    AssertThat(command.direction).IsEqual(Godot.Vector3.Zero);
    AssertThat(command.action).IsEqual(Action.None);
}

[TestCase]
[RequireGodotRuntime]
public void GetCommand_ReadsDirectionFromRLAgentAction()
{
    using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
    var controller = (RLController)runner.Scene();
    var rlAgentNode = controller.GetNode("RLAgent");
    var action = new Godot.Collections.Dictionary
    {
        ["direction"] = new Godot.Collections.Array { 0.5f, -0.25f },
    };
    rlAgentNode.Call("set_action", action);

    var command = controller.GetCommand();

    AssertThat(command.direction).IsEqual(new Godot.Vector3(0.5f, 0f, -0.25f));
}

[TestCase]
[RequireGodotRuntime]
public void RLAgent_GetActionSpace_ReturnsDirectionContinuousSpace()
{
    using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
    var controller = (RLController)runner.Scene();
    var rlAgentNode = controller.GetNode("RLAgent");

    var actionSpace = (Godot.Collections.Dictionary)rlAgentNode.Call("get_action_space");
    var directionSpace = (Godot.Collections.Dictionary)actionSpace["direction"];

    AssertThat((int)directionSpace["size"]).IsEqual(2);
    AssertThat((string)directionSpace["action_type"]).IsEqual("continuous");
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "GetCommand_WithNoActionSet_ReturnsDefaultCommand|GetCommand_ReadsDirectionFromRLAgentAction|RLAgent_GetActionSpace_ReturnsDirectionContinuousSpace"`
Expected: FAIL — `rl_agent.gd` has no `get_action_space`/`set_action`/`get_last_action` yet
(`AIController3D`'s base implementations `assert(false, ...)`), and `RLController.GetCommand()`
still returns `ControllerBase`'s default `new Command()` unconditionally.

- [ ] **Step 3: Implement `rl_agent.gd` additions**

In `player/controllers/rl_agent.gd`, add:

```gdscript
var last_action: Dictionary = {}


func get_action_space() -> Dictionary:
	return {
		"direction": {"size": 2, "action_type": "continuous"},
	}


func set_action(action) -> void:
	last_action = action


func get_last_action() -> Dictionary:
	return last_action
```

- [ ] **Step 4: Implement `RLController.GetCommand()`**

In `player/controllers/RLController.cs`, add:

```csharp
public override Command GetCommand()
{
    var action = (Godot.Collections.Dictionary)rlAgentNode.Call("get_last_action");
    if (!action.ContainsKey("direction"))
    {
        return new Command();
    }

    var direction = (Godot.Collections.Array)action["direction"];
    float x = (float)direction[0];
    float z = (float)direction[1];
    return new Command(new Vector3(x, 0f, z));
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: all tests PASS (full suite, same rationale as Task 3 Step 5).

- [ ] **Step 6: Commit**

```bash
git add player/controllers/rl_agent.gd player/controllers/RLController.cs tests/RLControllerTests.cs
git commit -m "Bridge RLController action-space and GetCommand into godot_rl_agents"
```
