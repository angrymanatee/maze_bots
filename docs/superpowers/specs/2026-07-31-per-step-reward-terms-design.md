# Per-Step Reward Terms — Design

Date: 2026-07-31
Status: Approved for planning

## Motivation

The RL work needs **reward shaping** for goal-reaching — most importantly a potential-based
distance-to-goal term to densify the otherwise-sparse terminal signal. While tuning we want to
mix and match shaping terms (enable/disable, retune weights) without touching plumbing.

Today all reward is event-driven: `Goal.Winner` and the attacks' `Reward` events push deltas via
`player.AccumulateReward` into `ControllerBase.reward`, a bucket drained every step by
`RLController.PopReward` for the RL bridge. What's missing is a place for **per-step** reward terms
(distance potential, step penalty) that must fire every physics step regardless of any event.

## Scope

In scope:

- A poll-only reward-term abstraction (`IReward` + `RewardBase`) for per-step terms.
- Aggregation of enabled terms once per physics step in `ControllerBase`, feeding the existing
  `reward` bucket.
- Two concrete terms: `DistanceShaping` (potential-based) and `StepPenalty`.

Out of scope (deliberately):

- **Event rewards stay as they are.** `Goal.Winner` and the attack `Reward` wiring are untouched.
  Terminal/discrete rewards keep flowing through signals into the same bucket.
- No `RewardContext` struct, no `RewardContainer` node (see Rejected alternatives).
- Geodesic/navmesh distance for shaping — noted as future; first cut is Euclidean.

## Architecture

Two independent reward mechanisms coexist, each with a clean domain, both feeding one bucket
(`ControllerBase.reward`, drained per step by the RL bridge):

- **Discrete happenings** (reached goal, took damage) → signals → `AccumulateReward`. *Unchanged.*
- **Continuous shaping** (distance potential, step penalty) → per-step terms summed by the
  controller → `AccumulateReward`. *New.*

Reward terms are **direct children of the controller** (authored in the controller `.tscn`, e.g.
`RLController.tscn`), where they're added/removed/tuned in the editor. There is no container node
and no shared context object — each term self-serves what it needs.

### Self-served data (no context object)

The controller is rigidly nested under the player with an identity local transform (verified:
nothing sets the controller's transform — `Player.SetController` only `AddChild`s it,
`SpawnMarker.AttachController` sets no transform, the controller `.tscn` roots carry none). So
`controller.GlobalPosition == player.GlobalPosition`, and a term that is a child of the controller
inherits the same, provided it sits at **local origin**. Therefore:

- **Player position/orientation** → the term's own `GlobalPosition` / `GlobalTransform.Basis`
  (same source `Player.GetObservation` uses).
- **Goal position** → the term looks up the `Goal` itself (from the `observation` group in
  `_Ready`, reads its `GlobalPosition` each step).

> Constraint to document at the term level: reward-term nodes must be placed at local origin. An
> offset node's `GlobalPosition` diverges from the player's and silently corrupts distance terms.

### The only cross-cutting signals: `delta` and `done`

These two can't be self-served without re-coupling every term to the game clock/state, so the
controller passes them. That is the entire seam:

```csharp
public interface IReward
{
    // Reward contribution for this physics step. done == true on the step that ends the episode.
    float Evaluate(double delta, bool done);
}
```

Two primitives, no struct. If this ever needs a third field, promote to a struct then — not before.

### `RewardBase`

```csharp
public partial class RewardBase : Node3D, IReward
{
    [Export] public bool Enabled = true;
    public virtual float Evaluate(double delta, bool done) => 0f;
}
```

`Enabled` replaces the group-toggle a container would have given: mix-and-match survives while
tuning by flipping per-term flags. Subclasses look up their own dependencies (e.g. the goal) in
`_Ready`.

### Aggregation loop (`ControllerBase`)

`ControllerBase` gains a `_PhysicsProcess` that sums enabled terms into the bucket:

- In `_Ready`, cache the term list: `GetChildren().OfType<IReward>()` (terms are authored in the
  scene, not added at runtime, so a one-time cache is correct). `RLAgent` and other non-term
  children are naturally excluded by `OfType`.
- Each physics step: `reward += Σ term.Evaluate(delta, done)` for terms with `Enabled == true`,
  via the existing `AccumulateReward`.
- `done` must be readable by the base loop. It is currently private to `RLController` (set in
  `OnGameEnded`, drained by `PopDone`). Lift the terminal flag into `ControllerBase` (e.g. a
  protected `bool episodeDone` set in a base `OnGameEnded`), so the loop reads it without
  disturbing `PopDone`'s drain semantics for the bridge.

`ManualController` inherits the loop; with no term children it sums zero — no special-casing.

## Concrete terms

### `DistanceShaping`

Potential-based shaping (Ng, Harada & Russell 1999), which is policy-invariant for any potential:

$$F = \gamma\,\Phi(s') - \Phi(s), \qquad \Phi(s) = -\,\lVert \text{pos} - \text{goal} \rVert$$

Exports: `Gamma` (should match the RL discount), `Weight` (scales the whole term). Euclidean
distance for the first cut; geodesic is future work.

State and reset (terms persist across episodes — the controller instance is reused on reset, so
`_Ready` runs once; per-episode reset must be internal and is driven by `done`):

- Store `previousPotential` as nullable.
- First `Evaluate` of an episode: `previousPotential` is null → contribute 0, then set it.
- Subsequent steps: contribute `Weight * (Gamma * Φ(s') - previousPotential)`, then store `Φ(s')`.
- When `done == true`: treat the terminal as absorbing, `Φ(s') = 0` (consistent with the value
  bootstrap), contribute `Weight * (0 - previousPotential)`, then reset `previousPotential` to
  null so the next episode reinitializes cleanly. At the goal this is ≈ the natural value since
  `Φ(goal) ≈ 0`; the explicit zero matters for non-goal terminals (timeout/death at nonzero
  distance), avoiding a spurious terminal shaping value.

### `StepPenalty`

Constant `-c` per physics step (export `Penalty`) to encourage shortest-path. Minimal reference
term; ignores `done`.

## Terminal-step ordering (the one detail to pin down)

On the terminating step, three things happen in one physics frame: the event path adds the terminal
bonus (e.g. goal), `episodeDone` is set via `OnGameEnded`, and the aggregation loop computes shaping
with `Φ(terminal)=0`. All land in the same bucket; the RL bridge (Sync node) drains reward and done
together after `_PhysicsProcess`. The risk is intra-frame callback order: the loop must observe
`episodeDone == true` on the same frame the bridge reports done.

Mitigation, in order of preference:

1. Set the controller's process priority so its reward loop runs after physics/signal resolution
   for the frame, guaranteeing `episodeDone` is visible.
2. Verify with a headless integration test (below) that the terminal step's reward matches the
   expected `bonus + Weight * (0 - Φ(s_prev)) - c`.

This is the single item to confirm empirically during implementation.

## Testing

- **Unit (plain C#, no Godot):** factor the shaping math into pure helpers where possible and test
  `F = γΦ(s') - Φ(s)` including the first-step (0) and `done` (Φ'=0, reset) cases; test
  `StepPenalty` returns `-c`; test `Enabled == false` contributes 0.
- **Integration (`[RequireGodotRuntime]`, headless):** with a `DistanceShaping` child on the
  controller, step the player toward a goal and assert the per-step drained reward telescopes as
  expected, and that the terminal step matches the ordering expectation above.

## Files

New:

- `player/controllers/rewards/IReward.cs`
- `player/controllers/rewards/RewardBase.cs`
- `player/controllers/rewards/DistanceShaping.cs`
- `player/controllers/rewards/StepPenalty.cs`
- Corresponding `.tscn` term scenes as needed for editor authoring.

Modified:

- `player/controllers/ControllerBase.cs` — cache terms in `_Ready`, add `_PhysicsProcess`
  aggregation loop, lift `episodeDone` into the base and set it in `OnGameEnded`.
- `player/controllers/RLController.cs` — use the base `episodeDone` instead of its private `done`
  (keep `PopDone` drain semantics for the bridge).

## Rejected alternatives

- **Unify event + poll rewards under one framework** (migrate `Goal`/attacks into terms): pure
  churn; event rewards already land in the same bucket. Rejected — keeps working code as-is and
  makes `IReward` poll-only (no event buffering).
- **`RewardContainer` node** grouping terms: the aggregation is ~5 lines and belongs next to the
  `reward` field it mutates; a container only deepens the tree. Its group-toggle value is recovered
  by the per-term `Enabled` flag. Rejected.
- **`RewardContext` struct** passed to terms: everything spatial is self-served via the rigid
  controller↔player nesting; only `delta` and `done` remain, passed as primitives. Rejected until
  a third field justifies it.
