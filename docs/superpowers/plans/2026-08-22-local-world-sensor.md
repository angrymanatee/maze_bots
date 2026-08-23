# Local-World Sensor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give the RL controller egocentric perception of nearby terrain and the goal, and give the player an explicit heading actuator so body-frame observations are sound.

**Architecture:** Two body-frame sensor nodes (`RayFanSensor`, `GoalBearingSensor`) hang off `RLController` and join the existing `"observation"` group, so `RLController.CollectObservations` picks them up unchanged. Heading stops being a side effect of the movement command (`LookAt`) and becomes a rate-limited actuator driven by a third action channel. Absolute world poses are removed from the observation entirely.

**Tech Stack:** Godot 4.7.1 Mono, C# / .NET 10, GdUnit4, `godot_rl_agents` addon, Jolt Physics.

**Design spec:** [`docs/superpowers/specs/2026-08-22-local-world-sensor-design.md`](../specs/2026-08-22-local-world-sensor-design.md). Read it before starting — it carries the rationale this plan does not repeat.

## Global Constraints

- All first-party C# is in the `MazeBots` namespace, file-scoped, one line after the `using`s (`docs/claude/conventions.md`). Vendored `addons/` code is exempt.
- Any test touching a `GodotObject`-derived type gets `[RequireGodotRuntime]` **and** `[TestCategory("Integration")]` directly below it. Tests of plain C# types (e.g. `Command`) get neither.
- Fast lane: `dotnet build && dotnet test MazeBots.csproj`. Integration lane: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings`.
- Comments explain **why**, never what. No docstrings restating a signature.
- Full descriptive variable names — `rayIndex`, not `i` where the meaning is not purely positional.
- Godot forward is $-Z$. Physics layers are 1-based: 1 `world`, 2 `player`, 3 `enemy`, 4 `attack`, 5 `trap`.
- **This project is edited concurrently from the Godot editor.** Re-read `project.godot`, `*.tscn`, and anything under `player/` immediately before editing. Do not assume file state from earlier in the session.
- One commit per task, imperative mood, ≤72-char subject, no trailing period.

## File Structure

**Create:**
- `player/controllers/sensors/RayFanSensor.cs` — body-frame ray fan, class encoding, debug draw.
- `player/controllers/sensors/RayFanSensor.tscn` — scene wrapper so it can be authored into `RLController.tscn`.
- `player/controllers/sensors/GoalBearingSensor.cs` — body-frame goal bearing + log-range.
- `player/controllers/sensors/GoalBearingSensor.tscn`
- `tests/sensors/RayFanSensorTests.cs`, `tests/sensors/GoalBearingSensorTests.cs`

**Modify:**
- `player/controllers/ControllerBase.cs` — `Command` gains `turn`.
- `player/Player.cs` — `MaxTurnRate` export, `LookAt` removed, `RotateY` applied, `IObservation` dropped.
- `player/controllers/ManualController.cs` — `IJKL` aim cluster, `AimToTurnRate`.
- `player/controllers/RLController.cs` — body→world conversion, generalised obs dict.
- `player/controllers/rl_agent.gd` — action space `movement` + `rotation`.
- `player/controllers/IObservation.cs` — `Observation` widened.
- `player/controllers/RLController.tscn` — both sensors added as children.
- `game/Goal.cs` — `IObservation` dropped, `"goal"` group.
- `player/controllers/rewards/DistanceShaping.cs` — goal lookup via `"goal"`.
- `project.godot` — four `aim_*` input actions.
- `tests/PlayerTests.cs`, `tests/GoalTests.cs`, `tests/RLControllerTests.cs`, `tests/DistanceShapingTests.cs`, `tests/RewardShapingIntegrationTests.cs`, `tests/CommandTests.cs`

## Task Order Rationale

Tasks 1–3 change the **plant and action space**; tasks 4–7 change the **observation**. Landing them in that order means a training regression after task 7 has one candidate cause, not two. Task 2 ends with manual play, which is the cheapest possible verification that the new heading dynamics feel right before any RL work depends on them.

---

### Task 1: `Command.turn` and the heading actuator

Replaces the `LookAt` coupling with a rate-limited rotation actuator. See the spec's "Why the heading change is load-bearing" section.

**Files:**
- Modify: `player/controllers/ControllerBase.cs` (the `Command` struct, bottom of file)
- Modify: `player/Player.cs:44-84` (`_PhysicsProcess`)
- Test: `tests/CommandTests.cs`, `tests/PlayerTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `Command.turn` (`float`, normalised $[-1,1]$); `Player.MaxTurnRate` (`float`, rad/s, default `3.0f`). Tasks 2 and 3 both write `Command.turn`.

- [ ] **Step 1: Write the failing `Command` test**

Append to `tests/CommandTests.cs`. No `[RequireGodotRuntime]` — `Command` is a plain struct.

```csharp
    [TestCase]
    public void Constructor_DefaultsTurnToZero()
    {
        var cmd = new Command(direction: Vector3.Right, action: Action.None);

        AssertThat(cmd.turn).IsEqual(0.0f);
    }

    [TestCase]
    public void Constructor_StoresTurn()
    {
        var cmd = new Command(direction: Vector3.Right, action: Action.None, turn: -0.5f);

        AssertThat(cmd.turn).IsEqual(-0.5f);
    }
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test MazeBots.csproj --filter "FullyQualifiedName~CommandTests"`
Expected: compile error — `Command` has no `turn` member and no `turn` parameter.

- [ ] **Step 3: Add `turn` to `Command`**

In `player/controllers/ControllerBase.cs`, replace the `Command` struct with:

```csharp
public struct Command
{
    public Vector3 direction;
    public Action action = Action.None;

    // Normalised turn rate in [-1, 1], scaled by Player.MaxTurnRate. Heading is a
    // separate actuator from movement: deriving it from the movement direction makes
    // it an integrator of the action's own bearing under body-frame actions.
    public float turn = 0.0f;

    public Command(Vector3? direction = null, Action action = Action.None, float turn = 0.0f)
    {
        this.direction = direction ?? Vector3.Zero;
        this.action = action;
        this.turn = turn;
    }
}
```

`turn` is the last parameter with a default, so every existing call site (`RLController.cs:57,63`, `ControllerBase.cs:44`, `ManualController.cs:22`, and the three in `CommandTests.cs`) still compiles unchanged.

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet test MazeBots.csproj --filter "FullyQualifiedName~CommandTests"`
Expected: PASS.

- [ ] **Step 5: Write the failing `Player` heading tests**

Append to `tests/PlayerTests.cs`. Add this private stub class inside the `PlayerTests` class body — `SetController` needs a controller that returns a command we choose:

```csharp
    private partial class FixedCommandController : ControllerBase
    {
        public Command Next;

        public override Command GetCommand() => Next;
    }
```

Then the tests. These call `_PhysicsProcess` directly rather than simulating frames, matching the existing pattern at `tests/PlayerTests.cs:200` — it makes `delta` exact so the expected rotation is not timing-dependent.

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_WithTurnCommand_RotatesAtMaxTurnRate()
    {
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        player.MaxTurnRate = 2.0f;
        var controller = AutoFree(new FixedCommandController());
        player.SetController(controller);
        controller.Next = new Command(turn: 1.0f);
        float startingYaw = player.Rotation.Y;

        player._PhysicsProcess(0.5);

        AssertThat(player.Rotation.Y - startingYaw).IsEqualApprox(1.0f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void PhysicsProcess_WithPureMovementCommand_LeavesHeadingUnchanged()
    {
        // Regression test for the integrator failure mode: heading used to be set by
        // LookAt(movement direction), which under body-frame actions makes theta a running
        // sum of the action's own bearing. Movement must not touch heading.
        using var runner = ISceneRunner.Load("res://player/Player.tscn", true, false);
        var player = (Player)runner.Scene();
        var controller = AutoFree(new FixedCommandController());
        player.SetController(controller);
        controller.Next = new Command(direction: Vector3.Right, turn: 0.0f);
        float startingYaw = player.Rotation.Y;

        player._PhysicsProcess(0.016);
        player._PhysicsProcess(0.016);

        AssertThat(player.Rotation.Y).IsEqualApprox(startingYaw, 0.0001f);
    }
```

- [ ] **Step 6: Run to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~PlayerTests"`
Expected: `RotatesAtMaxTurnRate` fails (no `MaxTurnRate` member — compile error), and once that compiles, `LeavesHeadingUnchanged` fails because `LookAt` snaps the player to face `Vector3.Right`.

- [ ] **Step 7: Add the actuator to `Player`**

In `player/Player.cs`, add the export next to `MovementSpeed`:

```csharp
    [Export] public float MaxTurnRate = 3.0f;
```

In `_PhysicsProcess`, delete this block entirely:

```csharp
            if (command.direction != Vector3.Zero)
            {
                LookAt(Position + command.direction, Vector3.Up);
            }
```

and replace it with:

```csharp
            RotateY(command.turn * MaxTurnRate * (float)delta);
```

- [ ] **Step 8: Run to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~PlayerTests"`
Expected: PASS, including the pre-existing tests in the file.

- [ ] **Step 9: Commit**

```bash
git add player/Player.cs player/controllers/ControllerBase.cs tests/PlayerTests.cs tests/CommandTests.cs
git commit -m "Replace LookAt heading with a rate-limited turn actuator"
```

---

### Task 2: `IJKL` aim cluster for `ManualController`

Manual play is the cheapest verification that the new plant behaves, so this lands before any RL wiring.

**Files:**
- Modify: `project.godot` (the `[input]` section)
- Modify: `player/controllers/ManualController.cs`
- Test: `tests/ManualControllerTests.cs` (create if absent)

**Interfaces:**
- Consumes: `Command.turn` from Task 1.
- Produces: `ManualController.AimToTurnRate(float desiredHeading, float currentHeading, float aimGain)` → `float` in $[-1,1]$. Pure static, no Godot types, so it is fast-lane testable.

- [ ] **Step 1: Add the four input actions**

Re-read `project.godot` first — the editor may have rewritten it. Insert these four entries into the `[input]` section, immediately after `move_right={...}` and before `attack_melee={...}`. Physical keycodes are ASCII uppercase: `I`=73, `J`=74, `K`=75, `L`=76. `Q` (81) and `E` (69) are already taken by `attack_melee`/`attack_ranged`, which is why the aim cluster is `IJKL`.

```
aim_forward={
"deadzone": 0.2,
"events": [Object(InputEventKey,"resource_local_to_scene":false,"resource_name":"","device":-1,"window_id":0,"alt_pressed":false,"shift_pressed":false,"ctrl_pressed":false,"meta_pressed":false,"pressed":false,"keycode":0,"physical_keycode":73,"key_label":0,"unicode":0,"location":0,"echo":false,"script":null)
]
}
aim_back={
"deadzone": 0.2,
"events": [Object(InputEventKey,"resource_local_to_scene":false,"resource_name":"","device":-1,"window_id":0,"alt_pressed":false,"shift_pressed":false,"ctrl_pressed":false,"meta_pressed":false,"pressed":false,"keycode":0,"physical_keycode":75,"key_label":0,"unicode":0,"location":0,"echo":false,"script":null)
]
}
aim_left={
"deadzone": 0.2,
"events": [Object(InputEventKey,"resource_local_to_scene":false,"resource_name":"","device":-1,"window_id":0,"alt_pressed":false,"shift_pressed":false,"ctrl_pressed":false,"meta_pressed":false,"pressed":false,"keycode":0,"physical_keycode":74,"key_label":0,"unicode":0,"location":0,"echo":false,"script":null)
]
}
aim_right={
"deadzone": 0.2,
"events": [Object(InputEventKey,"resource_local_to_scene":false,"resource_name":"","device":-1,"window_id":0,"alt_pressed":false,"shift_pressed":false,"ctrl_pressed":false,"meta_pressed":false,"pressed":false,"keycode":0,"physical_keycode":76,"key_label":0,"unicode":0,"location":0,"echo":false,"script":null)
]
}
```

- [ ] **Step 2: Write the failing `AimToTurnRate` tests**

Create `tests/ManualControllerTests.cs` if it does not exist. No `[RequireGodotRuntime]` — `AimToTurnRate` is pure and static.

```csharp
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ManualControllerTests
{
    [TestCase]
    public void AimToTurnRate_OnTarget_ReturnsZero()
    {
        AssertThat(ManualController.AimToTurnRate(1.0f, 1.0f, 4.0f)).IsEqual(0.0f);
    }

    [TestCase]
    public void AimToTurnRate_SmallErrorEitherSide_HasOppositeSigns()
    {
        float positiveError = ManualController.AimToTurnRate(0.1f, 0.0f, 1.0f);
        float negativeError = ManualController.AimToTurnRate(-0.1f, 0.0f, 1.0f);

        AssertThat(positiveError).IsGreater(0.0f);
        AssertThat(negativeError).IsLess(0.0f);
        AssertThat(positiveError).IsEqualApprox(-negativeError, 0.0001f);
    }

    [TestCase]
    public void AimToTurnRate_LargeError_SaturatesAtUnitMagnitude()
    {
        AssertThat(ManualController.AimToTurnRate(Mathf.Pi * 0.9f, 0.0f, 4.0f)).IsEqual(1.0f);
        AssertThat(ManualController.AimToTurnRate(-Mathf.Pi * 0.9f, 0.0f, 4.0f)).IsEqual(-1.0f);
    }

    [TestCase]
    public void AimToTurnRate_AcrossPiWrap_TakesShortWayRound()
    {
        // Current heading just below +pi, desired just above -pi: the short path is a small
        // positive step across the wrap, not a near-full-circle negative sweep.
        float result = ManualController.AimToTurnRate(-Mathf.Pi + 0.1f, Mathf.Pi - 0.1f, 1.0f);

        AssertThat(result).IsGreater(0.0f);
        AssertThat(result).IsLess(0.5f);
    }
}
```

- [ ] **Step 3: Run to verify it fails**

Run: `dotnet test MazeBots.csproj --filter "FullyQualifiedName~ManualControllerTests"`
Expected: compile error — `AimToTurnRate` does not exist.

- [ ] **Step 4: Implement the aim loop**

In `player/controllers/ManualController.cs`, add the export, the static helper, and the wiring:

```csharp
    [Export] public float AimGain = 4.0f;

    // The plant rate-limits heading, so aiming is an outer loop closing on heading error
    // and saturating at that limit -- which also keeps the human and the policy subject to
    // the same MaxTurnRate. A mouse-driven desired heading slots into the same path later.
    public static float AimToTurnRate(float desiredHeading, float currentHeading, float aimGain)
    {
        float headingError = Mathf.Wrap(desiredHeading - currentHeading, -Mathf.Pi, Mathf.Pi);
        return Mathf.Clamp(aimGain * headingError, -1.0f, 1.0f);
    }
```

Then in `GetCommand`, after the existing `direction` and `action` blocks, compute the turn and pass it through:

```csharp
        Vector2 aim2d = Input.GetVector("aim_left", "aim_right", "aim_forward", "aim_back");
        Vector3 aimDirection = ToCameraRelativeDirection(aim2d);

        float turn = 0.0f;
        if (aimDirection != Vector3.Zero)
        {
            float desiredHeading = Mathf.Atan2(-aimDirection.X, -aimDirection.Z);
            turn = AimToTurnRate(desiredHeading, GlobalRotation.Y, AimGain);
        }

        return new Command(direction, action, turn);
```

`Atan2(-x, -z)` is the yaw whose $-Z$ forward axis points along `aimDirection`, matching Godot's forward convention and `Node3D.Rotation.Y`. With no aim key held `aimDirection` is zero, the loop is skipped, and heading simply holds — there is no bearing computed from a zero vector.

Delete the now-unused `return new Command(direction, action);` line it replaces.

- [ ] **Step 5: Run to verify it passes**

Run: `dotnet build && dotnet test MazeBots.csproj --filter "FullyQualifiedName~ManualControllerTests"`
Expected: PASS.

- [ ] **Step 6: Verify in the running game**

Run: `godot-mono --path .`

Confirm: `WASD` moves without changing facing; `IJKL` rotates the player toward the pressed direction and it holds when released; the turn is smooth and rate-limited rather than snapping. Both attacks now fire along the `IJKL`-chosen facing, independent of movement.

- [ ] **Step 7: Commit**

```bash
git add project.godot player/controllers/ManualController.cs tests/ManualControllerTests.cs
git commit -m "Add IJKL aim cluster driving the heading actuator"
```

---

### Task 3: Body-frame RL action space

**Files:**
- Modify: `player/controllers/rl_agent.gd:37-41` (`get_action_space`)
- Modify: `player/controllers/RLController.cs:52-64` (`GetCommand`)
- Test: `tests/RLControllerTests.cs`

**Interfaces:**
- Consumes: `Command.turn` from Task 1.
- Produces: action keys `movement` (size 2, continuous) and `rotation` (size 1, continuous). `RLController.GetCommand` converts body→world.

- [ ] **Step 1: Write the failing tests**

In `tests/RLControllerTests.cs`, replace `GetCommand_ReadsDirectionFromRLAgentAction` and `RLAgent_GetActionSpace_ReturnsDirectionContinuousSpace` with:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCommand_ConvertsBodyFrameMovementToWorldFrame()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        controller.Rotation = new Vector3(0f, Mathf.Pi / 2f, 0f);
        var rlAgentNode = controller.GetNode("RLAgent");
        var action = new Godot.Collections.Dictionary
        {
            ["movement"] = new Godot.Collections.Array { 1.0f, 0.0f },
            ["rotation"] = new Godot.Collections.Array { 0.0f },
        };
        rlAgentNode.Call("set_action", action);

        var command = controller.GetCommand();

        // Body forward is -Z. Yawed +90 degrees about Y, that maps to world -X.
        AssertThat(command.direction.X).IsEqualApprox(-1.0f, 0.001f);
        AssertThat(command.direction.Z).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetCommand_ReadsRotationIntoTurn()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var rlAgentNode = controller.GetNode("RLAgent");
        var action = new Godot.Collections.Dictionary
        {
            ["movement"] = new Godot.Collections.Array { 0.0f, 0.0f },
            ["rotation"] = new Godot.Collections.Array { -0.75f },
        };
        rlAgentNode.Call("set_action", action);

        var command = controller.GetCommand();

        AssertThat(command.turn).IsEqualApprox(-0.75f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RLAgent_GetActionSpace_DeclaresMovementAndRotation()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/RLController.tscn", true, false);
        var controller = (RLController)runner.Scene();
        var rlAgentNode = controller.GetNode("RLAgent");

        var actionSpace = (Godot.Collections.Dictionary)rlAgentNode.Call("get_action_space");
        var movementSpace = (Godot.Collections.Dictionary)actionSpace["movement"];
        var rotationSpace = (Godot.Collections.Dictionary)actionSpace["rotation"];

        AssertThat((int)movementSpace["size"]).IsEqual(2);
        AssertThat((string)movementSpace["action_type"]).IsEqual("continuous");
        AssertThat((int)rotationSpace["size"]).IsEqual(1);
        AssertThat((string)rotationSpace["action_type"]).IsEqual("continuous");
    }
```

Leave `GetCommand_WithNoActionSet_ReturnsDefaultCommand` as it is — it still passes and guards the empty-action path.

- [ ] **Step 2: Run to verify they fail**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RLControllerTests"`
Expected: the three new tests fail — the action space still declares `direction`, and `GetCommand` reads no `movement` key.

- [ ] **Step 3: Update the action space**

In `player/controllers/rl_agent.gd`, replace `get_action_space`:

```gdscript
func get_action_space() -> Dictionary:
	return {
		"movement": {"size": 2, "action_type": "continuous"},
		"rotation": {"size": 1, "action_type": "continuous"},
	}
```

The rename from `direction` is deliberate: the channel changes from world-frame to body-frame, and keeping the old name would make a semantic change invisible at the call site.

- [ ] **Step 4: Update `GetCommand`**

In `player/controllers/RLController.cs`, replace the whole `GetCommand` override:

```csharp
    public override Command GetCommand()
    {
        var action = (Godot.Collections.Dictionary)rlAgentNode.Call("get_last_action");
        if (!action.ContainsKey("movement"))
        {
            return new Command();
        }

        var movement = (Godot.Collections.Array)action["movement"];
        float forward = (float)movement[0];
        float strafe = (float)movement[1];

        // The controller is a child of Player, so its basis is the player's. Godot forward
        // is -Z. This is the single body->world conversion in the codebase: Command.direction
        // stays world-frame so ManualController and Player are untouched by the frame change.
        Vector3 worldDirection = GlobalTransform.Basis * new Vector3(strafe, 0f, -forward);

        float turn = 0.0f;
        if (action.ContainsKey("rotation"))
        {
            turn = (float)((Godot.Collections.Array)action["rotation"])[0];
        }

        return new Command(worldDirection, Action.None, turn);
    }
```

- [ ] **Step 5: Run to verify they pass**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RLControllerTests"`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add player/controllers/rl_agent.gd player/controllers/RLController.cs tests/RLControllerTests.cs
git commit -m "Move the RL action space to body-frame movement plus rotation"
```

---

### Task 4: Generalise `Observation`, drop absolute poses

This task deliberately leaves the observation dict **empty** — the sensors that refill it arrive in Tasks 5 and 6. That is a valid intermediate state and the tests assert it.

**Files:**
- Modify: `player/controllers/IObservation.cs`
- Modify: `player/controllers/RLController.cs` (`GetObservationDict`)
- Modify: `player/Player.cs` (drop `IObservation`, drop the group join)
- Modify: `game/Goal.cs` (drop `IObservation`, join `"goal"`)
- Modify: `player/controllers/rewards/DistanceShaping.cs:22`
- Test: `tests/PlayerTests.cs`, `tests/GoalTests.cs`, `tests/RLControllerTests.cs`, `tests/DistanceShapingTests.cs`, `tests/RewardShapingIntegrationTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `ObservationKind { Rays, GoalBearing }`; `Observation { ObservationKind Kind; float[] Values; }` with constructor `Observation(ObservationKind kind, float[] values)`. Tasks 5 and 6 both construct one. `Goal` is in the `"goal"` group.

- [ ] **Step 1: Rewrite `Observation`**

Replace the whole body of `player/controllers/IObservation.cs`:

```csharp
namespace MazeBots;

public interface IObservation
{
    Observation GetObservation();
}

public enum ObservationKind
{
    Rays,
    GoalBearing,
}

public struct Observation
{
    public ObservationKind Kind;

    /// Variable-width payload, keyed into the RL bridge dict by the lowercased kind name.
    /// Width is fixed per kind but differs between kinds, which is why this is not a pose.
    public float[] Values;

    public Observation(ObservationKind kind, float[] values)
    {
        Kind = kind;
        Values = values;
    }
}
```

The `using Godot;` at the top is no longer needed — this file now references no Godot types. Remove it.

- [ ] **Step 2: Simplify `GetObservationDict`**

In `player/controllers/RLController.cs`:

```csharp
    public Godot.Collections.Dictionary GetObservationDict()
    {
        var dict = new Godot.Collections.Dictionary();
        foreach (Observation observation in CollectObservations())
        {
            dict[observation.Kind.ToString().ToLowerInvariant()] = observation.Values;
        }
        return dict;
    }
```

- [ ] **Step 3: Strip the absolute poses**

In `player/Player.cs`: remove `IObservation` from the class declaration (leaving `: CharacterBody3D, IDamageable`), delete the `GetObservation` method, and delete the `AddToGroup("observation");` line from `_Ready`.

In `game/Goal.cs`: remove `IObservation` from the class declaration (leaving `: Area3D`), delete the `GetObservation` method, and change the `_Ready` group join to `AddToGroup("goal");`.

In `player/controllers/rewards/DistanceShaping.cs`, change the lookup and its comment:

```csharp
        // This term lives in the shared controller scene, which can be instantiated before or
        // without a goal in the tree (e.g. controller-only tests). No goal -> no shaping.
        goal ??= GetTree().GetNodesInGroup("goal").OfType<Goal>().FirstOrDefault();
```

- [ ] **Step 4: Update the affected tests**

- `tests/PlayerTests.cs` — delete `Ready_JoinsObservationGroup` and `GetObservation_ReturnsPlayerKindPositionAndForwardOrientation`.
- `tests/GoalTests.cs` — delete `GetObservation_ReturnsGoalKindAndPosition`; change `Ready_JoinsObservationGroup` to assert the new group and rename it:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Ready_JoinsGoalGroup()
    {
        using var runner = ISceneRunner.Load("res://game/Goal.tscn", true, false);
        var goal = (Goal)runner.Scene();

        AssertThat(goal.IsInGroup("goal")).IsTrue();
    }
```

(Keep whatever scene path the existing test already uses — re-read the file rather than trusting this path.)
- `tests/RLControllerTests.cs` — delete `CollectObservations_IncludesGoalObservation`, `CollectObservations_IncludesPlayerObservation`, `GetObservationDict_GroupsEachObservationByKindName`, `RLAgent_GetObs_ReturnsObservationDictFromController`, and `RLAgent_GetObsSpace_DeclaresSizePerObservationKey`. Tasks 5 and 6 reintroduce equivalents against the real sensors. Keep `CollectObservations_WithNoObservationNodes_ReturnsEmpty`.
- `tests/DistanceShapingTests.cs` and `tests/RewardShapingIntegrationTests.cs` — these load real scenes and only *describe* the group in comments (`DistanceShapingTests.cs:26`, `RewardShapingIntegrationTests.cs:12`). Update those comments to say `"goal"`. If any test constructs a bare goal and adds it to `"observation"` manually, change it to `"goal"`.

- [ ] **Step 5: Run the full suite**

Run: `dotnet build && dotnet test MazeBots.csproj`
Then: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings`
Expected: both PASS. `DistanceShaping` tests passing here is the real signal — it proves the `"goal"` group rewire works end to end.

- [ ] **Step 6: Commit**

```bash
git add player/controllers/IObservation.cs player/controllers/RLController.cs player/Player.cs game/Goal.cs player/controllers/rewards/DistanceShaping.cs tests/
git commit -m "Widen Observation payload and drop absolute pose observations"
```

---

### Task 5: `GoalBearingSensor`

**Files:**
- Create: `player/controllers/sensors/GoalBearingSensor.cs`, `player/controllers/sensors/GoalBearingSensor.tscn`
- Modify: `player/controllers/RLController.tscn`
- Test: `tests/sensors/GoalBearingSensorTests.cs`

**Interfaces:**
- Consumes: `Observation`, `ObservationKind.GoalBearing`, the `"goal"` group (Task 4).
- Produces: `GoalBearingSensor.Encode(Vector3 bodyFrameOffset)` → `float[3]`. Observation key `goalbearing`, width 3.

- [ ] **Step 1: Write the failing `Encode` tests**

Create `tests/sensors/GoalBearingSensorTests.cs`. `Encode` is static and takes only a `Vector3` (a struct, not a `GodotObject`), so these are fast-lane.

```csharp
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class GoalBearingSensorTests
{
    [TestCase]
    public void Encode_GoalDirectlyAhead_ReturnsZeroBearing()
    {
        // Body forward is -Z, so a goal straight ahead sits at negative Z.
        float[] encoded = GoalBearingSensor.Encode(new Vector3(0f, 0f, -5f));

        AssertThat(encoded.Length).IsEqual(3);
        AssertThat(encoded[0]).IsEqualApprox(1.0f, 0.001f);
        AssertThat(encoded[1]).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    public void Encode_BearingIsUnitLength()
    {
        float[] encoded = GoalBearingSensor.Encode(new Vector3(3f, 0f, -4f));

        AssertThat(encoded[0] * encoded[0] + encoded[1] * encoded[1]).IsEqualApprox(1.0f, 0.001f);
    }

    [TestCase]
    public void Encode_LeftAndRightGoalsHaveOppositeSinSign()
    {
        float[] left = GoalBearingSensor.Encode(new Vector3(-5f, 0f, 0f));
        float[] right = GoalBearingSensor.Encode(new Vector3(5f, 0f, 0f));

        AssertThat(left[1]).IsEqualApprox(-right[1], 0.001f);
        AssertThat(Mathf.Abs(left[1])).IsGreater(0.9f);
    }

    [TestCase]
    public void Encode_RangeIsLogCompressedAndIgnoresHeight()
    {
        float[] near = GoalBearingSensor.Encode(new Vector3(0f, 0f, -1f));
        float[] far = GoalBearingSensor.Encode(new Vector3(0f, 0f, -100f));
        float[] elevated = GoalBearingSensor.Encode(new Vector3(0f, 50f, -1f));

        AssertThat(near[2]).IsEqualApprox(Mathf.Log(2.0f), 0.001f);
        AssertThat(far[2]).IsGreater(near[2]);
        AssertThat(elevated[2]).IsEqualApprox(near[2], 0.001f);
    }

    [TestCase]
    public void Encode_AtGoal_ReturnsFiniteValues()
    {
        // Degenerate case: the sensor sits exactly on the goal, so the bearing is undefined.
        float[] encoded = GoalBearingSensor.Encode(Vector3.Zero);

        AssertThat(float.IsFinite(encoded[0])).IsTrue();
        AssertThat(float.IsFinite(encoded[1])).IsTrue();
        AssertThat(encoded[2]).IsEqualApprox(0.0f, 0.001f);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test MazeBots.csproj --filter "FullyQualifiedName~GoalBearingSensorTests"`
Expected: compile error — `GoalBearingSensor` does not exist.

- [ ] **Step 3: Implement the sensor**

Create `player/controllers/sensors/GoalBearingSensor.cs`:

```csharp
using Godot;
using System.Linq;

namespace MazeBots;

public partial class GoalBearingSensor : Node3D, IObservation
{
    private Goal goal;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("observation");
    }

    /// Encodes a goal offset already expressed in the sensor's body frame as
    /// (cos, sin, log(1+range)). The (cos, sin) pair avoids the wrap discontinuity of a raw
    /// angle; log compresses range so the signal stays informative near and far. Height is
    /// dropped -- the task is planar.
    public static float[] Encode(Vector3 bodyFrameOffset)
    {
        var planar = new Vector2(bodyFrameOffset.X, -bodyFrameOffset.Z);
        float range = planar.Length();

        // Standing exactly on the goal leaves the bearing undefined; report straight ahead.
        Vector2 bearing = range > 0.0001f ? planar / range : new Vector2(0f, 1f);

        return new float[] { bearing.Y, bearing.X, Mathf.Log(1.0f + range) };
    }

    public Observation GetObservation()
    {
        // Mirrors DistanceShaping: the controller scene can be instantiated without a goal
        // in the tree (controller-only tests), so a missing goal is not an error.
        goal ??= GetTree().GetNodesInGroup("goal").OfType<Goal>().FirstOrDefault();
        if (goal is null)
        {
            return new Observation(ObservationKind.GoalBearing, new float[3]);
        }

        Vector3 bodyFrameOffset = GlobalTransform.Basis.Inverse() * (goal.GlobalPosition - GlobalPosition);
        return new Observation(ObservationKind.GoalBearing, Encode(bodyFrameOffset));
    }
}
```

`planar` is $(x, -z)$ so that $+y$ of the 2-vector is body forward; `bearing.Y` is therefore $\cos\theta_{\text{rel}}$ and `bearing.X` is $\sin\theta_{\text{rel}}$, with positive meaning to the right.

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet build && dotnet test MazeBots.csproj --filter "FullyQualifiedName~GoalBearingSensorTests"`
Expected: PASS.

- [ ] **Step 5: Create the scene and wire it in**

Create `player/controllers/sensors/GoalBearingSensor.tscn` — a single `Node3D` named `GoalBearingSensor` with the script attached. Easiest correct route is the Godot editor (`godot-mono -e --path .`): new scene, root `Node3D`, attach `GoalBearingSensor.cs`, save to that path. Then open `player/controllers/RLController.tscn` and add it as a child of the `RLController` root, alongside `RLAgent` and `DistanceShaping`.

Godot generates a `.uid` file for the new script. Commit it — see commit `7b5b2d3`, which exists because those were previously missed.

- [ ] **Step 6: Write and run the integration test**

Append to `tests/sensors/GoalBearingSensorTests.cs`:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_WithNoGoalInTree_ReturnsZeros()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/sensors/GoalBearingSensor.tscn", true, false);
        var sensor = (GoalBearingSensor)runner.Scene();

        Observation observation = sensor.GetObservation();

        AssertThat(observation.Kind).IsEqual(ObservationKind.GoalBearing);
        AssertThat(observation.Values).IsEqual(new float[] { 0f, 0f, 0f });
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_IsRelativeToSensorHeading()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var goal = game.GetNode<Goal>("Goal");
        var sensor = AutoFree(new GoalBearingSensor());
        game.AddChild(sensor);
        sensor.GlobalPosition = goal.GlobalPosition + new Vector3(0f, 0f, 10f);
        sensor.LookAt(goal.GlobalPosition, Vector3.Up);

        Observation facingGoal = sensor.GetObservation();
        sensor.RotateY(Mathf.Pi);
        Observation facingAway = sensor.GetObservation();

        AssertThat(facingGoal.Values[0]).IsEqualApprox(1.0f, 0.01f);
        AssertThat(facingAway.Values[0]).IsEqualApprox(-1.0f, 0.01f);
        AssertThat(facingGoal.Values[2]).IsEqualApprox(facingAway.Values[2], 0.001f);
    }
```

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~GoalBearingSensorTests"`
Expected: PASS. Range unchanged under rotation is the body-frame property: turning in place must not change how far away the goal is.

- [ ] **Step 7: Commit**

```bash
git add player/controllers/sensors/ player/controllers/RLController.tscn tests/sensors/GoalBearingSensorTests.cs
git commit -m "Add body-frame goal bearing sensor"
```

---

### Task 6: `RayFanSensor` core

Debug drawing is Task 7 — this task ships the observation only.

**Files:**
- Create: `player/controllers/sensors/RayFanSensor.cs`, `player/controllers/sensors/RayFanSensor.tscn`
- Modify: `player/controllers/RLController.tscn`
- Test: `tests/sensors/RayFanSensorTests.cs`

**Interfaces:**
- Consumes: `Observation`, `ObservationKind.Rays` (Task 4).
- Produces: `RayFanSensor.RayDirections(int numRays)` → `Vector3[]`; `RayFanSensor.EncodeHit(float distance, float rayLength, int hitLayerNumber, int[] classLayers)` → `float[]` of length `classLayers.Length`. Observation key `rays`, width `NumRays * ClassLayers.Count`.

- [ ] **Step 1: Write the failing pure-function tests**

Create `tests/sensors/RayFanSensorTests.cs`. Both helpers are static and take only primitives and `Vector3`, so fast-lane.

```csharp
using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class RayFanSensorTests
{
    [TestCase]
    public void RayDirections_ReturnsRequestedCountOfUnitVectorsInThePlane()
    {
        Vector3[] directions = RayFanSensor.RayDirections(16);

        AssertThat(directions.Length).IsEqual(16);
        foreach (Vector3 direction in directions)
        {
            AssertThat(direction.Length()).IsEqualApprox(1.0f, 0.001f);
            AssertThat(direction.Y).IsEqualApprox(0.0f, 0.001f);
        }
    }

    [TestCase]
    public void RayDirections_FirstRayPointsBodyForward()
    {
        Vector3[] directions = RayFanSensor.RayDirections(4);

        AssertThat(directions[0].Z).IsEqualApprox(-1.0f, 0.001f);
        AssertThat(directions[0].X).IsEqualApprox(0.0f, 0.001f);
    }

    [TestCase]
    public void RayDirections_SpansAFullRing()
    {
        Vector3[] directions = RayFanSensor.RayDirections(4);

        // Quarter turn clockwise from forward is +X (to the right).
        AssertThat(directions[1].X).IsEqualApprox(1.0f, 0.001f);
        AssertThat(directions[2].Z).IsEqualApprox(1.0f, 0.001f);
        AssertThat(directions[3].X).IsEqualApprox(-1.0f, 0.001f);
    }

    [TestCase]
    public void EncodeHit_Miss_IsAllZero()
    {
        float[] encoded = RayFanSensor.EncodeHit(0f, 10f, 0, new int[] { 1, 3, 5 });

        AssertThat(encoded).IsEqual(new float[] { 0f, 0f, 0f });
    }

    [TestCase]
    public void EncodeHit_TouchingHit_IsOneInTheMatchingChannelOnly()
    {
        float[] encoded = RayFanSensor.EncodeHit(0f, 10f, 3, new int[] { 1, 3, 5 });

        AssertThat(encoded).IsEqual(new float[] { 0f, 1f, 0f });
    }

    [TestCase]
    public void EncodeHit_ProximityIsOneMinusNormalisedDistance()
    {
        float[] encoded = RayFanSensor.EncodeHit(2.5f, 10f, 1, new int[] { 1, 3, 5 });

        AssertThat(encoded[0]).IsEqualApprox(0.75f, 0.001f);
        AssertThat(encoded[1]).IsEqual(0f);
        AssertThat(encoded[2]).IsEqual(0f);
    }

    [TestCase]
    public void EncodeHit_UnlistedLayer_IsAllZero()
    {
        float[] encoded = RayFanSensor.EncodeHit(1f, 10f, 2, new int[] { 1, 3, 5 });

        AssertThat(encoded).IsEqual(new float[] { 0f, 0f, 0f });
    }

    [TestCase]
    public void EncodeHit_AlwaysReturnsOneValuePerClassLayer()
    {
        AssertThat(RayFanSensor.EncodeHit(1f, 10f, 1, new int[] { 1 }).Length).IsEqual(1);
        AssertThat(RayFanSensor.EncodeHit(1f, 10f, 1, new int[] { 1, 3, 5 }).Length).IsEqual(3);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test MazeBots.csproj --filter "FullyQualifiedName~RayFanSensorTests"`
Expected: compile error — `RayFanSensor` does not exist.

- [ ] **Step 3: Implement the sensor**

Create `player/controllers/sensors/RayFanSensor.cs`:

```csharp
using Godot;
using System.Linq;

namespace MazeBots;

public partial class RayFanSensor : Node3D, IObservation
{
    [Export] public int NumRays = 16;
    [Export] public float RayLength = 10.0f;

    /// Cast height above the node origin, so rays clear the floor collider.
    [Export] public float RayHeight = 0.5f;

    /// 1-based physics layer numbers, one observation channel each. Array position IS the
    /// channel index, so reordering permutes the observation and invalidates checkpoints.
    /// Defaults to world, enemy, trap -- the latter two are reserved and read zero until
    /// those layers are populated, because widening the observation later forces a retrain.
    [Export] public Godot.Collections.Array<int> ClassLayers = new() { 1, 3, 5 };

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("observation");
    }

    /// Unit directions for a full ring in the XZ plane, ray 0 along body forward (-Z) and
    /// advancing clockwise. A ring rather than a cone: the plant is holonomic, so a forward
    /// cone would leave a blind spot the agent can move straight into.
    public static Vector3[] RayDirections(int numRays)
    {
        var directions = new Vector3[numRays];
        for (int rayIndex = 0; rayIndex < numRays; rayIndex++)
        {
            float angle = Mathf.Tau * rayIndex / numRays;
            directions[rayIndex] = new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
        }
        return directions;
    }

    /// One channel per class layer: proximity in [0,1] in the channel matching the hit layer,
    /// zero elsewhere. A miss (hitLayerNumber 0) is all-zero, which is the neutral input.
    public static float[] EncodeHit(float distance, float rayLength, int hitLayerNumber, int[] classLayers)
    {
        var encoded = new float[classLayers.Length];
        if (hitLayerNumber == 0)
        {
            return encoded;
        }

        int channel = System.Array.IndexOf(classLayers, hitLayerNumber);
        if (channel < 0)
        {
            return encoded;
        }

        encoded[channel] = 1.0f - Mathf.Clamp(distance / rayLength, 0.0f, 1.0f);
        return encoded;
    }

    public Observation GetObservation()
    {
        int[] classLayers = ClassLayers.ToArray();
        uint collisionMask = CollisionMaskFor(classLayers);
        var values = new float[NumRays * classLayers.Length];

        Vector3 origin = GlobalPosition + Vector3.Up * RayHeight;
        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        Vector3[] directions = RayDirections(NumRays);

        for (int rayIndex = 0; rayIndex < directions.Length; rayIndex++)
        {
            Vector3 worldDirection = GlobalTransform.Basis * directions[rayIndex];
            var query = PhysicsRayQueryParameters3D.Create(
                origin, origin + worldDirection * RayLength, collisionMask);
            Godot.Collections.Dictionary hit = spaceState.IntersectRay(query);

            float[] encoded = hit.Count == 0
                ? new float[classLayers.Length]
                : EncodeHit(
                    origin.DistanceTo((Vector3)hit["position"]),
                    RayLength,
                    LayerNumberOf(hit, classLayers),
                    classLayers);

            encoded.CopyTo(values, rayIndex * classLayers.Length);
        }

        return new Observation(ObservationKind.Rays, values);
    }

    private static uint CollisionMaskFor(int[] classLayers)
    {
        uint mask = 0;
        foreach (int layerNumber in classLayers)
        {
            mask |= 1u << (layerNumber - 1);
        }
        return mask;
    }

    private static int LayerNumberOf(Godot.Collections.Dictionary hit, int[] classLayers)
    {
        var collider = hit["collider"].As<CollisionObject3D>();
        if (collider is null)
        {
            return 0;
        }

        // First matching class wins, so a body on several classified layers encodes
        // deterministically rather than depending on bit order.
        foreach (int layerNumber in classLayers)
        {
            if ((collider.CollisionLayer & (1u << (layerNumber - 1))) != 0)
            {
                return layerNumber;
            }
        }
        return 0;
    }
}
```

Note the sensor's own body must not be hit: `CollisionMaskFor` omits layer 2 (`player`) because `ClassLayers` does not list it, so no exclusion list is needed. If `player` is ever added to `ClassLayers`, add `query.Exclude` with the player's RID.

- [ ] **Step 4: Run to verify the pure tests pass**

Run: `dotnet build && dotnet test MazeBots.csproj --filter "FullyQualifiedName~RayFanSensorTests"`
Expected: PASS.

- [ ] **Step 5: Create the scene and wire it in**

Create `player/controllers/sensors/RayFanSensor.tscn` in the editor (`godot-mono -e --path .`): new scene, root `Node3D` named `RayFanSensor`, attach `RayFanSensor.cs`, save. Add it as a child of the `RLController` root in `player/controllers/RLController.tscn`. Commit the generated `.uid`.

- [ ] **Step 6: Write and run the integration tests**

Append to `tests/sensors/RayFanSensorTests.cs`:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_WidthIsRaysTimesClassLayers()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/sensors/RayFanSensor.tscn", true, false);
        var sensor = (RayFanSensor)runner.Scene();

        Observation observation = sensor.GetObservation();

        AssertThat(observation.Kind).IsEqual(ObservationKind.Rays);
        AssertThat(observation.Values.Length).IsEqual(sensor.NumRays * sensor.ClassLayers.Count);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_DetectsAWallInTheWorldChannel()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var sensor = AutoFree(new RayFanSensor());
        goStraight.AddChild(sensor);
        sensor.GlobalPosition = Vector3.Zero;

        Observation observation = sensor.GetObservation();

        // GoStraight is walled, so at the origin at least one ray must hit something on the
        // world channel (channel 0), and nothing may land in the reserved enemy/trap channels.
        int channelCount = sensor.ClassLayers.Count;
        var worldChannel = observation.Values.Where((_, index) => index % channelCount == 0);
        var reservedChannels = observation.Values.Where((_, index) => index % channelCount != 0);

        AssertThat(worldChannel.Max()).IsGreater(0.0f);
        AssertThat(reservedChannels.Max()).IsEqual(0.0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void GetObservation_RotatingTheSensorRotatesWhichRaySeesTheWall()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var sensor = AutoFree(new RayFanSensor());
        goStraight.AddChild(sensor);
        sensor.GlobalPosition = Vector3.Zero;
        sensor.NumRays = 4;

        float[] before = sensor.GetObservation().Values;
        sensor.RotateY(Mathf.Pi / 2f);
        float[] after = sensor.GetObservation().Values;

        // Body-frame property: rays are cast through the sensor basis, so a +90 degree yaw
        // permutes the readings. RotateY(+pi/2) maps body forward (0,0,-1) to world (-1,0,0),
        // which is where ray 3 pointed before -- so after[k] must equal before[(k + 3) % 4].
        int channelCount = sensor.ClassLayers.Count;
        for (int rayIndex = 0; rayIndex < 4; rayIndex++)
        {
            int source = ((rayIndex + 3) % 4) * channelCount;
            AssertThat(after[rayIndex * channelCount]).IsEqualApprox(before[source], 0.01f);
        }
    }
```

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RayFanSensorTests"`
Expected: PASS.

If the permutation test fails, do not adjust the expected permutation to match — that hides the bug. Re-derive it: `RayDirections` must satisfy the unit tests in Step 1 (ray 0 along $-Z$, ray 1 along $+X$ for `numRays = 4`), and `GlobalTransform.Basis * direction` must be the only place the body-to-world rotation happens. A failure here means one of those two is wrong.

- [ ] **Step 7: Confirm the observation reaches Python**

Append to `tests/RLControllerTests.cs`:

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void RLAgent_GetObsSpace_DeclaresRaysAndGoalBearing()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var game = goStraight.GetNode<GoalReachGame>("GoalReachGame");
        var controller = AutoFree(GD.Load<PackedScene>("res://player/controllers/RLController.tscn").Instantiate<RLController>());
        game.AddChild(controller);
        var rlAgentNode = controller.GetNode("RLAgent");

        var obsSpace = (Godot.Collections.Dictionary)rlAgentNode.Call("get_obs_space");
        var raysSpace = (Godot.Collections.Dictionary)obsSpace["rays"];
        var bearingSpace = (Godot.Collections.Dictionary)obsSpace["goalbearing"];

        AssertThat((int)((Godot.Collections.Array)raysSpace["size"])[0]).IsEqual(48);
        AssertThat((int)((Godot.Collections.Array)bearingSpace["size"])[0]).IsEqual(3);
    }
```

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings`
Expected: full integration suite PASS. This is the end-to-end check that `rl_agent.gd` derives the space correctly from the new payloads with no changes of its own.

- [ ] **Step 8: Commit**

```bash
git add player/controllers/sensors/ player/controllers/RLController.tscn tests/
git commit -m "Add body-frame ray fan sensor with per-class channels"
```

---

### Task 7: `RayFanSensor` debug draw

**Files:**
- Modify: `player/controllers/sensors/RayFanSensor.cs`
- Test: `tests/sensors/RayFanSensorTests.cs`

**Interfaces:**
- Consumes: everything from Task 6.
- Produces: `RayFanSensor.DebugDraw` (`bool`, default `false`).

- [ ] **Step 1: Write the failing lifecycle test**

Append to `tests/sensors/RayFanSensorTests.cs`. Visuals are not unit-testable; node lifecycle is.

```csharp
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void DebugDraw_TogglingCreatesAndFreesTheMesh()
    {
        using var runner = ISceneRunner.Load("res://maps/GoStraight.tscn", true, false);
        var goStraight = (Node3D)runner.Scene();
        var sensor = AutoFree(new RayFanSensor());
        goStraight.AddChild(sensor);

        AssertThat(sensor.GetChildren().OfType<MeshInstance3D>().Any()).IsFalse();

        sensor.DebugDraw = true;
        sensor.GetObservation();
        AssertThat(sensor.GetChildren().OfType<MeshInstance3D>().Any()).IsTrue();

        sensor.DebugDraw = false;
        sensor.GetObservation();
        AssertThat(sensor.GetChildren().OfType<MeshInstance3D>().Any()).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void DebugDraw_DisabledByDefault()
    {
        using var runner = ISceneRunner.Load("res://player/controllers/sensors/RayFanSensor.tscn", true, false);
        var sensor = (RayFanSensor)runner.Scene();

        AssertThat(sensor.DebugDraw).IsFalse();
    }
```

- [ ] **Step 2: Run to verify it fails**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RayFanSensorTests"`
Expected: compile error — no `DebugDraw` member.

- [ ] **Step 3: Implement the debug draw**

Add to `player/controllers/sensors/RayFanSensor.cs`. Note the vendored `RaycastSensor3D.gd`'s `debug_draw` draws nothing of its own — this is a real implementation, not a port.

```csharp
    /// Runtime-only, and not [Tool]: C# tool scripts need editor assembly reloads and can
    /// take the editor down on an exception, and this project is edited from the editor
    /// concurrently. Defaults false so headless training allocates no mesh.
    [Export] public bool DebugDraw = false;

    private MeshInstance3D debugMesh;

    private static readonly Color MissColour = new(0.3f, 0.3f, 0.3f, 0.35f);
    private static readonly Color[] ClassColours =
    {
        new(1f, 1f, 1f),        // world
        new(1f, 0.55f, 0.1f),   // enemy
        new(1f, 0.2f, 0.2f),    // trap
    };

    private MeshInstance3D EnsureDebugMesh()
    {
        if (debugMesh is not null)
        {
            return debugMesh;
        }

        debugMesh = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            // ImmediateMesh vertices are mesh-local, but this sensor rotates with the player.
            // TopLevel detaches the mesh from the parent transform so world-space hit points
            // can be fed straight in, instead of counter-rotating against the rays.
            TopLevel = true,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                // Without this the per-vertex colours are discarded and every ray draws white.
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(debugMesh);
        debugMesh.GlobalTransform = Transform3D.Identity;
        return debugMesh;
    }

    private void DrawDebugFan(Vector3 origin, Vector3[] worldDirections, float[] hitDistances, int[] hitChannels)
    {
        var mesh = (ImmediateMesh)EnsureDebugMesh().Mesh;
        mesh.ClearSurfaces();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (int rayIndex = 0; rayIndex < worldDirections.Length; rayIndex++)
        {
            bool isHit = hitChannels[rayIndex] >= 0;
            float length = isHit ? hitDistances[rayIndex] : RayLength;
            Color colour = isHit
                ? ClassColours[hitChannels[rayIndex] % ClassColours.Length]
                : MissColour;

            mesh.SurfaceSetColor(colour);
            mesh.SurfaceAddVertex(origin);
            mesh.SurfaceSetColor(colour);
            mesh.SurfaceAddVertex(origin + worldDirections[rayIndex] * length);
        }
        mesh.SurfaceEnd();
    }

    private void ClearDebugMesh()
    {
        if (debugMesh is null)
        {
            return;
        }
        debugMesh.QueueFree();
        debugMesh = null;
    }
```

Then replace `GetObservation` wholesale. The draw data is accumulated inside the existing loop, reusing results already computed — there is no second set of queries:

```csharp
    public Observation GetObservation()
    {
        int[] classLayers = ClassLayers.ToArray();
        uint collisionMask = CollisionMaskFor(classLayers);
        var values = new float[NumRays * classLayers.Length];

        Vector3 origin = GlobalPosition + Vector3.Up * RayHeight;
        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        Vector3[] directions = RayDirections(NumRays);

        var worldDirections = new Vector3[NumRays];
        var hitDistances = new float[NumRays];
        var hitChannels = new int[NumRays];

        for (int rayIndex = 0; rayIndex < directions.Length; rayIndex++)
        {
            Vector3 worldDirection = GlobalTransform.Basis * directions[rayIndex];
            worldDirections[rayIndex] = worldDirection;
            hitChannels[rayIndex] = -1;

            var query = PhysicsRayQueryParameters3D.Create(
                origin, origin + worldDirection * RayLength, collisionMask);
            Godot.Collections.Dictionary hit = spaceState.IntersectRay(query);

            // values is zero-initialised, so a miss needs no write -- all-zero is the encoding.
            if (hit.Count == 0)
            {
                continue;
            }

            float distance = origin.DistanceTo((Vector3)hit["position"]);
            int layerNumber = LayerNumberOf(hit, classLayers);
            EncodeHit(distance, RayLength, layerNumber, classLayers)
                .CopyTo(values, rayIndex * classLayers.Length);

            hitDistances[rayIndex] = distance;
            hitChannels[rayIndex] = System.Array.IndexOf(classLayers, layerNumber);
        }

        if (DebugDraw)
        {
            DrawDebugFan(origin, worldDirections, hitDistances, hitChannels);
        }
        else
        {
            ClearDebugMesh();
        }

        return new Observation(ObservationKind.Rays, values);
    }
```

`hitChannels[rayIndex]` is the channel index, or `-1` for a miss — which is what `DrawDebugFan` branches on.

- [ ] **Step 4: Run to verify it passes**

Run: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings --filter "FullyQualifiedName~RayFanSensorTests"`
Expected: PASS, including the Task 6 tests.

- [ ] **Step 5: Verify the visuals**

Temporarily attach `RLController.tscn` as the player's controller in `game/GoalReachGame.tscn` (or set `DebugDraw = true` on the sensor in `RLController.tscn` and load a scene that instantiates it), then run `godot-mono --path .`.

Confirm: 16 lines radiate from the player; lines that reach a wall are white and stop at the wall surface; lines into open space are dim grey and run the full 10 m; **the fan rotates with the player when you press `IJKL`**, which is the visual proof the rays are body-frame. Revert any temporary scene change before committing.

- [ ] **Step 6: Run the full suite and commit**

Run: `dotnet build && dotnet test MazeBots.csproj`
Then: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings`
Expected: both PASS.

```bash
git add player/controllers/sensors/RayFanSensor.cs tests/sensors/RayFanSensorTests.cs
git commit -m "Draw the ray fan with per-class colouring when DebugDraw is set"
```

---

## Final Verification

- [ ] `dotnet build` clean, no warnings introduced.
- [ ] `dotnet test MazeBots.csproj` passes (fast lane).
- [ ] `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj --settings integration.runsettings` passes.
- [ ] `godot-mono --path .` — manual play works: `WASD` moves, `IJKL` aims, attacks fire along the aimed heading.
- [ ] `grep -rn "ObservationKind.Player\|ObservationKind.Goal" --include=*.cs .` returns nothing outside `addons/`.
- [ ] `grep -rn '"observation"' game/ player/` returns exactly three lines: the `GetNodesInGroup` lookup in `RLController.cs` and the `AddToGroup` call in each of the two sensors. Nothing in `Player.cs` or `Goal.cs`.
- [ ] Observation space is `rays` (48) + `goalbearing` (3); action space is `movement` (2) + `rotation` (1).
- [ ] All new `.uid` files are committed (see commit `7b5b2d3` for why this is called out).
- [ ] Update `docs/design_doc.md`: tick the Observations and Actions checkboxes under "Reinforcement Learning" and record what was chosen.
