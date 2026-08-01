# Per-Step Reward Terms — Design

Date: 2026-07-31
Status: Approved for planning (revised during planning — see Revisions)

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

- A poll-only reward-term abstraction (`IReward` + `RewardBase`) for per-step terms, resettable via
  the codebase's existing `IResettable` contract.
- Aggregation of enabled terms once per physics step in `ControllerBase`, feeding the existing
  `reward` bucket.
- Two concrete terms: `DistanceShaping` (potential-based) and `StepPenalty`.

Out of scope (deliberately):

- **Event rewards stay as they are.** `Goal.Winner` and the attack `Reward` wiring are untouched.
  Terminal/discrete rewards keep flowing through signals into the same bucket.
- No `RewardContext` struct, no `RewardContainer` node (see Rejected alternatives).
- Geodesic/navmesh distance for shaping — noted as future; first cut is Euclidean.
- Exact `Φ(terminal)=0` zeroing for non-goal terminals (timeout/death at nonzero distance) — see
  Terminal handling; deferred as a bounded, minor effect for a goal-reach task.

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
- **Goal position** → the term looks up the `Goal` itself (lazily from the `observation` group on
  first `Evaluate`, caching the reference; reads its `GlobalPosition` each step).

> Constraint to document at the term level: reward-term nodes must be placed at local origin. An
> offset node's `GlobalPosition` diverges from the player's and silently corrupts distance terms.

### The only cross-cutting signal: `delta`

The per-step tick is the one thing a term can't self-serve without coupling to the game clock, so
the controller passes it. That is the entire seam:

```csharp
public interface IReward
{
    // Reward contribution for this physics step.
    float Evaluate(double delta);
}
```

`done` is deliberately **not** in this signature (see Terminal handling below).

### `RewardBase`

```csharp
public partial class RewardBase : Node3D, IReward, IResettable
{
    [Export] public bool Enabled = true;
    public virtual float Evaluate(double delta) => 0f;
    public virtual void Reset() { }
}
```

- `Enabled` replaces the group-toggle a container would have given: mix-and-match survives while
  tuning by flipping per-term flags.
- `Reset` is the codebase's `IResettable` contract (same as `GameRunnerBase`, `TerrainBase`,
  `MapBase`). Terms with per-episode state override it; the base is a no-op.
- Subclasses look up their own dependencies (e.g. the goal) lazily.

### Aggregation loop (`ControllerBase`)

`ControllerBase` gains a `_PhysicsProcess` that sums enabled terms into the bucket:

- In `_Ready`, cache the term list: `GetChildren().OfType<RewardBase>()` (terms are authored in the
  scene, not added at runtime, so a one-time cache is correct). `RLAgent` and other non-term
  children are naturally excluded by `OfType`.
- Each physics step: `reward += Σ term.Evaluate(delta)` for terms with `Enabled == true`, via the
  existing `AccumulateReward`.
- Expose `ResetRewards()` that calls `Reset()` on each cached term.

`ManualController` inherits the loop; with no term children it sums zero — no special-casing.

### Per-episode reset (explicit, via `IResettable`)

Round end cascades `MapBase.GameEndedCallback` → `MapBase.Reset()` → `GameRunnerBase.Reset()`, which
re-spawns each player and re-attaches the persistent controller via `Player.SetController`. That
attach is the per-episode hook. `Player.SetController` calls `controller.ResetRewards()` after the
controller is added, so every term's `Reset()` runs at the start of each episode — explicit and
cascade-driven, no reliance on `_EnterTree` or lifecycle side effects.

## Concrete terms

### `DistanceShaping`

Potential-based shaping (Ng, Harada & Russell 1999), which is policy-invariant for any potential:

$$F = \gamma\,\Phi(s') - \Phi(s), \qquad \Phi(s) = -\,\lVert \text{pos} - \text{goal} \rVert$$

The core math is a pure static helper (unit-testable without Godot):

```csharp
public static float ShapingDelta(float previousPotential, float currentPotential, float gamma)
    => gamma * currentPotential - previousPotential;
```

Exports: `Gamma` (should match the RL discount), `Weight` (scales the whole term). Euclidean
distance for the first cut; geodesic is future work.

Node behavior (stores `float? previousPotential`):

- `Evaluate`: lazily resolve the goal; compute `potential = -GlobalPosition.DistanceTo(goalPos)`.
  If `previousPotential is null` (first step of the episode) → store it and contribute 0. Otherwise
  contribute `Weight * ShapingDelta(previousPotential, potential, Gamma)`, then store `potential`.
- `Reset`: `previousPotential = null`.

### `StepPenalty`

Constant `-c` per physics step (export `Penalty`) to encourage shortest-path. Minimal reference
term; no per-episode state, no `Reset` override.

## Terminal handling

Potential-based shaping is exactly policy-invariant only with the `Φ(terminal)=0` convention. For a
goal-reach task this is handled **implicitly** and needs no `done` flag:

- Godot emits `Area3D.body_entered` (how `Goal` fires) *after* all `_PhysicsProcess` callbacks in a
  frame. So on the goal-reach frame the reward loop runs while the player is *at* the goal, where
  `Φ(s') = -\lVert pos-goal \rVert ≈ 0` already. The ordinary per-step form `γΦ(s') − Φ(s)` is the
  terminal form to within the goal radius.
- The mid-frame *synchronous* reset (`MapBase` resets the instant `GameEnded` fires — see
  `GoalReachGameTests`) makes any `done` flag set in `OnGameEnded` unobservable by the per-step loop
  without leaking into the next episode. That is why `done` was removed rather than plumbed.

Deferred: exact `Φ=0` zeroing for **non-goal** terminals (timeout/death at nonzero distance). If
wanted later it belongs in a synchronous `OnGameEnded` hook, not the per-step loop. The effect is a
single bounded transition and is negligible for goal-reaching.

## Testing

- **Unit (plain C#, no Godot):** `DistanceShaping.ShapingDelta` — the `γΦ(s') − Φ(s)` formula.
- **Integration (`[RequireGodotRuntime]` + `[TestCategory("Integration")]`, headless):**
  - `StepPenalty.Evaluate` returns `-Penalty`; `Enabled == false` term contributes 0 in the loop.
  - `DistanceShaping` over two steps telescopes as expected, first step contributes 0, and `Reset`
    restores first-step behavior.
  - `ControllerBase` aggregation sums enabled terms into `reward`; `ResetRewards` cascades.

## Files

New (under `player/controllers/rewards/`):

- `IReward.cs`, `RewardBase.cs`, `DistanceShaping.cs`, `StepPenalty.cs`
- Term `.tscn` scenes as needed for editor authoring.

Modified:

- `player/controllers/ControllerBase.cs` — cache terms in `_Ready`, add `_PhysicsProcess`
  aggregation loop, add `ResetRewards()`.
- `player/Player.cs` — `SetController` calls `controller.ResetRewards()` after attach.

## Rejected alternatives

- **Unify event + poll rewards under one framework** (migrate `Goal`/attacks into terms): pure
  churn; event rewards already land in the same bucket. Rejected — keeps working code as-is and
  makes `IReward` poll-only.
- **`RewardContainer` node** grouping terms: the aggregation is ~5 lines and belongs next to the
  `reward` field it mutates; a container only deepens the tree. Its group-toggle value is recovered
  by the per-term `Enabled` flag. Rejected.
- **`RewardContext` struct** passed to terms: everything spatial is self-served via the rigid
  controller↔player nesting, and the only remaining signal is `delta`, passed as a primitive.
  Rejected.
- **`done` flag / `_EnterTree` reset**: `done` is unobservable at loop time given Godot's physics
  ordering and the synchronous mid-frame reset; per-episode reset is instead explicit via
  `IResettable.Reset()` driven from `SetController`. Rejected.

## Revisions

- **2026-07-31 (planning):** Dropped `done` from `IReward.Evaluate` (unobservable/unnecessary given
  physics ordering; terminal handled implicitly). Added `IResettable.Reset()` to `RewardBase` with
  explicit reset cascade from `Player.SetController`, replacing the `_EnterTree` approach.
