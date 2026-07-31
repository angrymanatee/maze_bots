# Godot RL Agents: `Sync` Node Placement — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development
> (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give the existing `RLController`/`rl_agent.gd` bridge an actual `Sync` node to talk to,
placed once at the `GameRunnerBase` level with an opt-in toggle, so manual-play maps are unaffected
and no `.tscn` file needs the node copy-pasted into it.

Full design rationale: `docs/superpowers/specs/2026-07-31-godot-rl-sync-node-design.md`.

## Global Constraints

- First-party C#/GDScript only; do not modify anything under `addons/`
  (`docs/claude/conventions.md`).
- New gameplay logic gets a GdUnit4 test in `tests/`, tagged `[RequireGodotRuntime]` for anything
  touching a `GodotObject`-derived type.
- `GameRunnerBase.tscn` and `GoalReachGame.tscn` are related by C# class inheritance only, not
  Godot scene inheritance — the toggle must live in `GameRunnerBase.cs`'s `_Ready()`, not in a
  `.tscn` file, or it won't reach `GoalReachGame` (see design spec's "Constraint driving the
  design").
- Out of scope (per the design spec): Python-side anything, observation/action encoding changes.

---

### Task 1: `game/Sync.tscn` first-party wrapper scene

**Files:**
- Create: `game/Sync.tscn`

**Interfaces:**
- Produces: a loadable `PackedScene` at `res://game/Sync.tscn` — a bare `Node` named `Sync` with
  script `res://addons/godot_rl_agents/sync.gd` attached, `control_mode` left at its script
  default (`TRAINING`, per `sync.gd`'s `@export var control_mode: ControlModes = ControlModes.TRAINING`).

This is not testable in isolation (it's a scene file with no first-party logic) — no dedicated
test. Its correctness is exercised by Task 2's tests, which load it as a child.

- [ ] **Step 1: Create the scene**

```
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://addons/godot_rl_agents/sync.gd" id="1"]

[node name="Sync" type="Node"]
script = ExtResource("1")
```

- [ ] **Step 2: Sanity-check it loads**

Open the project in the Godot Mono editor (or `godot-mono --headless --path . --quit-after 1`) and
confirm no parse errors are printed for `game/Sync.tscn`.

- [ ] **Step 3: Commit**

```bash
git add game/Sync.tscn
git commit -m "Add first-party Sync node wrapper scene"
```

---

### Task 2: `GameRunnerBase.EnableRlSync` toggle

**Files:**
- Modify: `game/GameRunnerBase.cs`
- Test: `tests/GameRunnerBaseTests.cs`

**Interfaces:**
- Consumes: `game/Sync.tscn` (Task 1).
- Produces: `[Export] public bool EnableRlSync = false;` on `GameRunnerBase`. In `_Ready()`, after
  the existing `Reset()` call: if `EnableRlSync`, load `res://game/Sync.tscn` and `AddChild()` an
  instance of it, named `"Sync"`.

- [ ] **Step 1: Write the failing tests**

Add to `tests/GameRunnerBaseTests.cs`:

```csharp
[TestCase]
[RequireGodotRuntime]
public void Ready_WithRlSyncDisabled_HasNoSyncChild()
{
    var gameRunner = AutoFree(
        GD.Load<PackedScene>("res://game/GameRunnerBase.tscn").Instantiate<GameRunnerBase>());

    // EnableRlSync defaults false; instantiating via ISceneRunner triggers _Ready().
    using var runner = ISceneRunner.Load(gameRunner);

    AssertThat(gameRunner.GetNodeOrNull("Sync")).IsNull();
}

[TestCase]
[RequireGodotRuntime]
public void Ready_WithRlSyncEnabled_AddsSyncChild()
{
    var gameRunner = AutoFree(
        GD.Load<PackedScene>("res://game/GameRunnerBase.tscn").Instantiate<GameRunnerBase>());
    gameRunner.EnableRlSync = true;

    using var runner = ISceneRunner.Load(gameRunner);

    AssertThat(gameRunner.GetNodeOrNull("Sync")).IsNotNull();
}
```

Note: `ISceneRunner.Load` may only accept a resource path, not an already-instantiated node, in
this GdUnit4 version — if so, set `EnableRlSync` via a second packed scene variant, or instantiate
and `AddChild` onto an already-loaded runner scene directly (matching how
`RLControllerTests.cs`'s `game.AddChild(controller)` pattern sets up a controller before its
`_Ready()` fires). Resolve against whatever actually compiles in Step 2 below — this is exactly
the kind of API detail the "run it and see" step exists to catch.

- [ ] **Step 2: Run tests to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --filter "Ready_WithRlSyncDisabled_HasNoSyncChild|Ready_WithRlSyncEnabled_AddsSyncChild"`
Expected: build error or failure — `EnableRlSync` doesn't exist on `GameRunnerBase` yet.

- [ ] **Step 3: Write minimal implementation**

In `game/GameRunnerBase.cs`:

```csharp
[Export] public bool EnableRlSync = false;
```

In `_Ready()`, after `Reset();`:

```csharp
if (EnableRlSync)
{
    var sync = GD.Load<PackedScene>("res://game/Sync.tscn").Instantiate();
    sync.Name = "Sync";
    AddChild(sync);
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj`
Expected: all tests PASS (full suite — `_Ready()` now runs for every `GameRunnerBase`/`GoalReachGame`
instance across the existing test files).

- [ ] **Step 5: Commit**

```bash
git add game/GameRunnerBase.cs tests/GameRunnerBaseTests.cs
git commit -m "Add GameRunnerBase.EnableRlSync toggle for the Sync node"
```

---

### Task 3: Training-variant map + manual end-to-end verification

**Files:**
- Create: `maps/GoStraightTraining.tscn`

**Interfaces:**
- Produces: a copy of `maps/GoStraight.tscn` with two changes: the `SpawnMarker`'s
  `ControllerScene` points at `res://player/controllers/RLController.tscn` instead of
  `ManualController.tscn`, and the `GoalReachGame` node has `EnableRlSync = true` set as a property
  override (same pattern as the existing `PlayerScene = ExtResource(...)` override in
  `GoStraight.tscn`).

This task has no new automated test — it's a scene composition, and the thing it enables (a live
TCP handshake) needs a real peer to verify meaningfully. Two manual checks below cover it.

- [ ] **Step 1: Verify `rl_agent.gd` already joins the `"AGENT"` group**

Confirmed already via source read: `addons/godot_rl_agents/controller/ai_controller_3d.gd:45` calls
`add_to_group("AGENT")` in its own `_ready()`, and `rl_agent.gd extends AIController3D` doesn't
override `_ready()`, so this is automatic. No code change — this step is just closing the design
spec's open verification item. If a future addon version changes this, `Sync._get_agents()`
finding zero agents in the `"AGENT"` group would be the symptom to watch for.

- [ ] **Step 2: Create `maps/GoStraightTraining.tscn`**

Duplicate `maps/GoStraight.tscn`, changing only:
```
[node name="SpawnMarker" parent="GoalReachGame" ...]
ControllerScene = ExtResource("<RLController.tscn's ext_resource id>")
```
and adding the ext_resource entry for `res://player/controllers/RLController.tscn`, plus:
```
[node name="GoalReachGame" parent="." unique_id=997214067 instance=ExtResource("2_ex8tq")]
EnableRlSync = true
```

- [ ] **Step 3: Manual verification — connection attempt without a Python peer**

Run:
```bash
godot-mono --headless --path . maps/GoStraightTraining.tscn --quit-after 180
```
Expected console output includes `"Waiting for one second to allow server to start"`, `"trying to
connect to server"`, and (since nothing is listening) the fallback warning from
`_initialize_training_agents()`'s `else` branch (`"Couldn't connect to Python server, using human
controls instead. ..."`), not a crash. This confirms the `Sync` node is present, active, and
attempting the handshake — the actual successful handshake is confirmed in the MLProjects-side
`constant_action_check.py` check (separate repo, separate spec), once a Python client is actually
listening on the other end.

- [ ] **Step 4: Commit**

```bash
git add maps/GoStraightTraining.tscn
git commit -m "Add GoStraightTraining map wired for RL training"
```
