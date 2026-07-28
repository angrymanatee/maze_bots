# Godot RL Agents integration (Godot-side plumbing)

## Goal

Bridge MazeBots' existing `ControllerBase`/`IObservation`/`Command` pattern to the vendored
`godot_rl_agents` addon (`addons/godot_rl_agents/`) so an `RLController`-driven `Player` can be
trained/inferred against via the addon's `Sync` node, without modifying the vendored addon.

Out of scope for this design (tracked separately):

- The concrete observation encoding (today only `ObservationKind.Goal`) and action space (today
  `Command.direction` + `Action.None/Melee/Ranged`) — both are open TODOs in
  `docs/design_doc.md` ("Determine action space" / "Determine Observation space") and aren't
  being resolved here.
- Placing a `Sync` node in a level/test scene.
- The Python training side — a separate repo owns that.

## Constraint driving the design

`AIController3D` (`addons/godot_rl_agents/controller/ai_controller_3d.gd`) is a GDScript
`class_name`. Godot doesn't support a C# class inheriting a GDScript class, so the node `Sync`
actually drives (the one in the `"AGENT"` group, on which it calls `get_obs()` / `get_reward()` /
`get_action_space()` / `set_action()`) must itself be GDScript. `RLController.cs` cannot subclass
`AIController3D` directly.

## Architecture

- New GDScript file `player/controllers/rl_agent.gd`, `extends AIController3D`. This is the node
  `Sync` talks to; it's added to `"AGENT"` group for free via `AIController3D._ready()`.
- `rl_agent.gd` is added as a child of `RLController` at `_Ready()` time (`RLController.tscn` gets
  an instanced child node, or `RLController.cs` loads/instantiates it in code — implementation
  plan decides which is simpler given Godot 4.7 C#/GDScript scene-loading conventions).
- `RLController.cs` remains the `ControllerBase` subclass `Player` talks to; all MazeBots-specific
  glue (translating `IObservation` collection into a flat obs vector, translating a GDScript action
  `Dictionary` into a `Command`) lives there, not in `rl_agent.gd`.

## Cross-language bridge: Callable injection

Mirrors the pattern the addon itself already uses — `AIController3D.init(player: Node3D)` sets
`_player` via an injected reference rather than the child reaching upward with `get_parent()`.
Signals were considered (child emits, parent's synchronously-connected handler responds) — Godot
signal dispatch is synchronous by default so it would work, since `Sync._get_obs_from_agents()`
calls `get_obs()` and needs the `Dictionary` back inline (no `await`), but it adds an implicit
"connections here happen to run synchronously" invariant for no real benefit over just injecting
callables. Callable injection gives the same decoupling (`rl_agent.gd` never references
`RLController` as a type) with a plain function call.

`RLController.cs`, right after instantiating/adding `rl_agent.gd`, calls:

```csharp
rlAgentNode.Call("init_bridge",
    Callable.From<float[]>(GetObservationVector),
    Callable.From<float>(PopReward));
```

`rl_agent.gd` stores these as fields and calls them directly inside its overrides:

```gdscript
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

The `set_action` direction is a plain downward call — no injection needed, since the parent
(`RLController.cs`) already owns the child via the scene tree and calling down into children is
the normal, unremarkable direction in Godot (same as `Player.cs` calling `GetNode<Timer>(...)`
directly today):

```gdscript
var last_action: Dictionary = {}

func set_action(action) -> void:
	last_action = action
```

```csharp
public override Command GetCommand()
{
    var action = (Godot.Collections.Dictionary)rlAgentNode.Call("get_last_action");
    // ... translate action into a Command
}
```

(Pseudocode — the actual accessor may be a plain `get_last_action()` GDScript method returning
`last_action`.)

## Data flow per `AIController3D` hook

| Hook | Direction | Implementation |
|---|---|---|
| `get_obs()` | `rl_agent.gd` → `RLController.cs` | via injected `_get_obs` Callable → `RLController.GetObservationVector()`, which flattens `CollectObservations()` |
| `get_reward()` | `rl_agent.gd` → `RLController.cs` | via injected `_pop_reward` Callable → `RLController.PopReward()`, reads and zeroes `ControllerBase.reward` |
| `get_action_space()` | pure GDScript | stubbed against today's `Command` shape; revisit once action space is decided |
| `set_action(action)` | `Sync` → `rl_agent.gd` | stored on `rl_agent.gd`, pulled by `RLController.GetCommand()` each physics frame |

## Testing

Per `docs/claude/conventions.md`: GdUnit4 tests in `tests/` for the C# side
(`RLController.GetObservationVector()`, `PopReward()`, `GetCommand()` reading a stubbed action from
a fake/stub child), tagged `[RequireGodotRuntime]` since they touch `GodotObject`-derived types.
No dedicated test planned for `rl_agent.gd` itself — it's thin delegation to the injected
Callables; covered indirectly by the C#-side tests plus a manual smoke check that `Sync` can
complete one training-mode handshake against it.
