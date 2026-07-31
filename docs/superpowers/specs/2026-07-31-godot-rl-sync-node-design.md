# Godot RL Agents: `Sync` node placement — Design

## Goal

Place the vendored `godot_rl_agents` addon's `Sync` node (`addons/godot_rl_agents/sync.gd`) so a
running `godot-mono` instance actually opens the training TCP port and drives the existing
`RLController`/`rl_agent.gd` bridge (built in the prior `godot-rl-agents-bridge` plan). Previously
out of scope, now the specific gap this spec closes.

Out of scope for this design:
- The Python training side — a separate repo (MLProjects) owns that; see its own
  `2026-07-31-rl-godot-interface-check-design.md`.
- Refining the observation/action encoding — unchanged from the existing bridge.
- Any specific map/level design for training — this spec only needs *some* scene to exercise the
  toggle manually; which map is used for the actual interface check is an implementation detail,
  not a design decision.

## Constraint driving the design

`GameRunnerBase` and `GoalReachGame` are related by **C# class inheritance only**
(`GoalReachGame : GameRunnerBase`), not Godot scene inheritance — `GoalReachGame.tscn` is its own
standalone scene file with its own copy of the `CountdownTimer`/`HUD` nodes, it does not
`instance=` `GameRunnerBase.tscn`. So anything added directly to `GameRunnerBase.tscn`'s node tree
would **not** propagate to `GoalReachGame` or any future game type — it would need to be
copy-pasted into every game-type `.tscn` file, exactly the duplication this spec is meant to avoid.

The fix: put the decision in `GameRunnerBase.cs`'s `_Ready()` (C# code, inherited by every
subclass, including `GoalReachGame` today), not in a `.tscn` file. `GoalReachGame` doesn't override
`_Ready()`, so base-class `_Ready()` logic runs for it unchanged.

Separately: `Sync`'s own script is vendored (`addons/`) and per `docs/claude/conventions.md` must
not be modified. Its `_ready()` unconditionally does a pause → 1-second-timer → unpause dance on
every scene start, and there's no constructor/cmdline-arg path to skip that. So the on/off toggle
has to live one layer up, deciding whether a `Sync` node is even instantiated — not inside `Sync`
itself.

## Architecture

- `GameRunnerBase.cs` gets a new field: `[Export] public bool EnableRlSync = false;`.
- New first-party scene `game/Sync.tscn` — a bare `Node` with the vendored
  `res://addons/godot_rl_agents/sync.gd` script attached (`[node name="Sync" type="Node"] script =
  ExtResource("res://addons/godot_rl_agents/sync.gd")`). This exists so `GameRunnerBase.cs` loads
  a first-party `PackedScene` rather than reaching into `addons/` directly from game code, and so
  the `control_mode` export (TRAINING by default) has one canonical place to live/be inspected.
- In `GameRunnerBase._Ready()`, after the existing `Reset()` call: if `EnableRlSync`, load and
  instantiate `game/Sync.tscn` and `AddChild()` it. If false (the default), nothing changes from
  today — no `Sync` node exists, no pause, no connection attempt, existing manual-play maps are
  untouched.
- `EnableRlSync` defaults `false` at the class level, so every existing scene/map keeps working
  exactly as-is with zero edits. A training-oriented scene (or a scene built for the interface
  check) sets `EnableRlSync = true` as a per-instance property override in its own `.tscn` file —
  no shared scene file needs to change.

## Verifying the existing bridge still connects correctly

`rl_agent.gd` (`extends AIController3D`) needs to land in the `"AGENT"` group for `Sync._get_agents()`
to find it. Confirm this is automatic via `AIController3D`'s own `_ready()` (standard
`godot_rl_agents` behavior — the base class typically calls `add_to_group("AGENT")` itself). If it
turns out not to be automatic for some reason, add the group membership in `rl_agent.gd` directly
(first-party file, fine to touch) — but expect this to already work and require no change.

## Known harmless warning

The vendored addon's handshake constants (`sync.gd:26-27`) pin protocol `MAJOR_VERSION="0"`,
`MINOR_VERSION="7"`, one minor behind the `godot-rl==0.8.2` PyPI package MLProjects will use. Per
`sync.gd`'s `_handshake()`, a mismatch only `print()`s a warning — it does not fail the connection.
Expect to see this warning during the interface check; it is not a bug to fix here.

## Testing

- New GdUnit4 test (`[RequireGodotRuntime]`, per `docs/claude/conventions.md`): instantiate a
  `GameRunnerBase`-derived test scene (or `GameRunnerBase.tscn` itself) with `EnableRlSync = true`
  and assert `GetNodeOrNull("Sync")` is non-null; a second case with the default `false` asserts it
  is null. This is fully testable without a live TCP peer — no test attempts an actual socket
  connection.
- No automated test for the live handshake itself (needs a real Python-side TCP peer, out of
  proportion for GdUnit4). Verified manually: run `godot-mono --headless --path .` against a scene
  with `EnableRlSync = true` and confirm the console logs `"performing handshake"` — a Python
  client isn't required to observe this much; `Sync._initialize_training_agents()` calls
  `connect_to_server()` and logs regardless of whether anything is listening on the other end, so
  the "no Python side" case can be confirmed to *reach* the connection attempt without a live
  Python peer. The actual handshake completing (or the "using human controls instead" fallback
  warning if nothing listens) is confirmed separately, once MLProjects's `constant_action_check.py`
  exists, as an integration check across both repos.
