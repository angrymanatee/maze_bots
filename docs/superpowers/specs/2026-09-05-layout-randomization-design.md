# Seeded Layout Randomization — Design

**Date:** 2026-09-05
**Status:** Approved, not yet implemented

## Problem

PPO trained on `GoStraightTrap` learned an open-loop detour: it drifts around the map centre
whether or not a trap is there, and behaves identically on `GoStraight`, which has no trap. The
layout never changes, so memorising one trajectory is optimal and the trap observation channel
carries no gradient.

Two confounds were removed first and are already fixed:

- `RayFanSensor.RayHeight` was 0.5, exactly the height of `SpikeTrap`'s sensor body, so the rays
  were tangent to the trap's top face and the trap channel read zero (commit `c9cd557`).
- `Player` scaled the policy's raw `(strafe, forward)` pair by `MovementSpeed` without clamping,
  so a corner action moved $\sqrt{2}$ times faster than straight ahead and PPO learned to strafe
  for free speed (commit `1c43746`).

Neither has been observed working yet. This design addresses the remaining cause: the layout
itself is constant.

## Goal

Randomise spawn position, spawn facing, goal position, and trap position per episode, driven by a
per-map config, seeded so that any layout is reproducible for debugging and so that a held-out
evaluation distribution is separable from the training distribution.

## Prerequisites

Two pre-existing defects that randomisation would trip immediately. Both must land before the
feature.

### P1 — Reward baseline captured at the wrong position

`GameRunnerBase.Reset()` calls `spawn.AttachController()` (which reaches `ControllerBase.ResetRewards()`
and so `RewardBase.Reset()` on every term) *before* `player.GlobalTransform = spawn.GlobalTransform`.
`DistanceShaping` therefore establishes its potential baseline at the previous episode's spawn
point. Harmless while the spawn never moves; with randomised spawns every episode's shaping term
starts from a stale reference.

**Fix:** set the player's transform before attaching the controller.

### P2 — `SpikeTrap.occupants` retains a freed player

`SpikeTrap` maintains `occupants` purely from `BodyEntered`/`BodyExited` and does not implement
`IResettable`. When the player dies inside the trap, `GoalReachGame.OnPlayerDied` triggers the
reset cascade, which calls `SpawnMarker.ClearPlayer()` → `QueueFree()`. That does not synchronously
fire `BodyExited` (see `docs/claude/bug-history.md` on deferred removal), so the disposed `Player`
stays in `occupants`, `damageTimer` is never stopped, and the next `OnDamageTimerTimeout` calls
`Hit()` on a disposed object.

Rare today. Routine once every episode places a trap somewhere new.

**Fix:** give `SpikeTrap` a `Reset()` that clears `occupants` and stops `damageTimer`, called from
the reset hook before the old player is freed.

## Architecture

Two units. There is deliberately no separate randomiser node: every map is an empty `MapBase`
subclass, `MapBase` already owns the reset ordering and already locates its `Game` and `Terrain`
children, so a third type would add per-map scene wiring for nothing.

### `LayoutSampler` — pure sampling

`public static class`, no Godot node types (`Vector3`, `Aabb`, `System.Random` only), following the
`MapSelection` precedent so it lands in the fast plain test suite.

```csharp
public static LayoutSample Sample(Random rng, LayoutSpec spec);
```

`LayoutSample` is a plain record: spawn position, spawn yaw, goal position, nullable trap position.

**`LayoutSpec` is the config schema.** It is a single record carrying both the geometry and the
policy knobs, and it is the one definition of what a layout config contains — config keys map
one-to-one onto its fields, and `MapBase`'s `[Export]`s populate the same record as defaults. One
schema instead of three copies (config file, scene exports, function signature) that drift apart:

```csharp
public sealed record LayoutSpec(
    Aabb SpawnArea, Aabb GoalArea, Aabb TrapArea,
    float MinSpawnGoalDistance, float TrapHalfExtent,
    bool RandomizeSpawnPosition, bool RandomizeSpawnFacing,
    bool RandomizeGoal, bool RandomizeTrap,
    float TrapOnPathProbability, int MaxSampleAttempts);
```

`LayoutSpec.FromConfig(ConfigSource config, LayoutSpec defaults)` overlays a layout config over the
scene-export defaults, so a missing key falls back rather than zeroing a region.

Passing the whole spec rather than loose arguments also keeps the internal helpers from growing
long repeated parameter lists as more randomisable quantities are added.

**Draw order is part of the contract.** The seed→layout mapping depends on it, so reordering draws
silently invalidates every previously recorded layout. Documented and asserted in tests:

1. Goal position — uniform in `GoalArea`.
2. Spawn position — uniform in `SpawnArea`, rejected until $\lVert \text{spawn} - \text{goal} \rVert \ge \texttt{MinSpawnGoalDistance}$.
3. Spawn yaw — uniform on $[0, 2\pi)$, independent of the goal bearing, so "face the goal at $t=0$"
   is never learnable.
4. Trap position — with probability `trap_on_path_probability`, a point sampled uniformly along
   the spawn→goal segment and offset perpendicular to it by a uniform draw on
   $(-h, h)$, where $h$ is the trap's XZ half-extent. The open interval matters: at
   $\lvert \text{offset} \rvert = h$ the trap is merely tangent to the path, so the strict bound is
   what guarantees it actually blocks the direct route. Otherwise uniform in `TrapArea`. Either way
   rejected if it overlaps the spawn or goal footprint.

The mixed trap placement is deliberate. If the trap always blocked the direct route, "always
detour" would remain optimal and the policy could still ignore the trap channel — the current
failure in a new costume. Detouring unconditionally must cost distance on the episodes where the
trap is irrelevant.

Rejection loops are bounded by `MaxSampleAttempts`. Exhaustion throws rather than returning a
degenerate layout: a `MinSpawnGoalDistance` exceeding the map diagonal should fail on episode 1,
not produce quietly bad episodes forever.

The geometric primitives are separate deterministic functions taking no RNG, so they are asserted
against exact expected values rather than statistically:

```csharp
public static Vector3 SampleInAabb(Random rng, Aabb area);
public static Vector3 PointOnSegment(Vector3 start, Vector3 end, float t, float perpendicularOffset);
```

`PointOnSegment` is the whole on-path placement rule: `t = 0.5, offset = 0` is the midpoint,
`offset = h` lands exactly `h` along the segment's left normal in the XZ plane. Testing that needs
no sampling at all.

### `MapBase` — scene binding

`MapBase` gains the `[Export]` geometry defaults, the episode counter, the RNG, and the call into
`LayoutSampler`; it then writes the resulting transforms onto the `SpawnMarker`, `Goal`, and
`SpikeTrap` nodes it already reaches. `RandomizeLayout = false` is the off switch, and it is the
default, so `GoStraight` and every existing scene behave exactly as today.

### `ConfigSource` — generalised config loading

`RLConfig` is currently a static singleton over one `ConfigFile` with a hardcoded `--rl-config=`
argument prefix. Extract an instance-based `ConfigSource` (file handle, path resolution, typed
getters); `RLConfig` and the new `LayoutConfig` become two instances of it.

`ConfigSource` gains `GetAabb` and `GetVector3` alongside the existing bool/int/float getters.
Godot's `ConfigFile` round-trips `Variant` types natively, so no string parsing is required.

## Configuration

Two homes, with the scene providing defaults and the config overriding them — matching the existing
`RayFanSensor._Ready()` idiom.

| Home | Holds | Role |
|---|---|---|
| Scene `[Export]` on `MapBase` | `SpawnArea`, `GoalArea`, `TrapArea` (one `Aabb` each), `MinSpawnGoalDistance` | Geometry defaults. A map is self-sufficient with no config file. |
| `configs/layout_<Map>.cfg` | The areas, plus `enabled`, `randomize_spawn_position`, `randomize_spawn_facing`, `randomize_goal`, `randomize_trap`, `trap_on_path_probability`, `max_sample_attempts` | Per-run override, swappable from the CLI. |

Policy knobs live in the layout config rather than `rl_config.cfg` because training and evaluation
configs will want different values for them; splitting them across two files would be arbitrary.

**Flat filenames, not `configs/layouts/`.** `export_presets.cfg`'s `include_filter` is
`configs/*.cfg`, a flat glob that does not descend into subdirectories. A file that fails to ship
falls back to defaults with only a log line — this exact failure has already occurred once in this
project. Either keep the files flat or widen the filter; this design keeps them flat.

### Selection

- `--map GoStraightTrap` auto-loads `configs/layout_GoStraightTrap.cfg` when present, else scene
  exports. The common case needs no new flag.
- `--layout-config layout_GoStraightTrap_eval` overrides explicitly, for variants. Like
  `--rl-config`, the value is a name with no `.cfg` extension, resolved to
  `res://configs/<name>.cfg`.

Each layout config carries a `map = GoStraightTrap` key, validated at load. Passing one map's layout
config to another map fails at startup rather than sampling from a region that does not fit.

### Usable bounds

Computed from `Simple.tscn` wall placements, wall thickness, and the player's 0.25 m collision
radius:

- Player centre: $X \in [-4.5, 4.5]$, $Z \in [-9.5, 9.5]$
- Goal footprint (radius 0.5): $X \in [-4.25, 4.25]$, $Z \in [-9.25, 9.25]$
- Trap footprint (2×2 default): $X \in [-3.75, 3.75]$, $Z \in [-8.75, 8.75]$

These are the scene `[Export]` defaults for `Simple.tscn`-based maps.

## Seed architecture

`sync.gd` reads `--env_seed` once at startup and calls Godot's global `seed()`. That stream then
advances across episodes by an amount depending on whatever else consumed randomness, so a layout
drawn from it is not reproducible from `env_seed` alone.

The randomiser therefore ignores the global RNG entirely. It reads `--env_seed` itself from
`OS.GetCmdlineArgs()` — note this is an engine argument placed *before* the `--` separator, unlike
`--rl-config` and `--map`, which are user arguments after it — and reseeds per episode:

```csharp
rng = new Random(HashCode.Combine(envSeed, episodeIndex));
```

Consequences:

- `StableBaselinesGodotEnv` already launches worker $p$ with `seed = base + p`, so parallel workers
  draw disjoint layout sequences without further work.
- Episode $k$ of worker $p$ is reproducible in isolation. A bad layout can be replayed directly
  rather than by re-running the episodes before it.
- `--layout-seed <n>` pins the RNG to a single fixed value for every episode, producing one
  unchanging layout. For debugging and for deterministic playback.

There is no way to reseed a running Godot process: `StableBaselinesGodotEnv.seed()` raises
`NotImplementedError` and `GodotEnv.reset(seed=...)` accepts the argument and ignores it. Seed is
construction-time only, which is why the episode counter rather than a per-reset message carries
the variation.

## Reproducibility and evaluation

A layout is fully determined by `(layout config contents, env_seed, episode_index)`.

**Held-out evaluation** uses disjoint seed bands rather than a persisted layout set. Training draws
from a low band (base seed 0–999); evaluation uses a high band (10000+). Because the per-episode
seed is a hash, the resulting layout streams are effectively disjoint, and no layout inventory has
to be generated, stored, or version-controlled.

Reporting success rate on training seeds against held-out seeds is the generalisation metric. The
gap between them is what distinguishes a policy that perceives the trap from one that has memorised
a distribution of detours.

**MLflow must record the layout config name and a hash of its contents** as run parameters, plus the
base seed. The layout now depends on file contents, so a run is no longer replayable from the seed
alone; without this a checkpoint exists whose training distribution cannot be reconstructed.

## Reset ordering

`MapBase.Reset()` currently runs `Game.Reset(); Terrain.Reset();`. Randomisation must precede both,
because `GameRunnerBase.Reset()` reads `spawn.GlobalTransform` to place the player — anything later
is a frame too late.

```csharp
public void Reset()
{
    ApplyLayout(++episodeIndex);   // sample and commit transforms before any player exists
    trap?.Reset();                 // P2: clear occupants before the old player is freed
    Game.Reset();
    Terrain.Reset();
}
```

**The first episode needs explicit handling.** Godot readies children before parents, so
`GameRunnerBase._Ready()` — which calls `Reset()` and spawns the first player — runs *before*
`MapBase._Ready()`. Episode 0 would therefore use the scene-authored layout while every later
episode is randomised, which is both wrong and the kind of off-by-one that hides for weeks.
`MapBase._Ready()` must call its own `Reset()` once after wiring, re-spawning the player at a
randomised position. The redundant first spawn is worth the simplicity of having exactly one code
path that produces a layout.

The whole cascade runs synchronously inside the signal handler that triggered it, so the new
transforms are committed before any `_PhysicsProcess` runs. This does not race the
`Sync.ProcessPhysicsPriority = 100` ordering, which governs callback order *within* a physics frame.
Repositioning must stay synchronous — a `CallDeferred` would land after the player is placed.

## Python-side plumbing

`--layout-config` follows the path `--map` already took, sharing the same `--` separator:

- `rl_godot/env_launch.py` — `build_launch_cmd` appends it to `user_args`.
- `rl_godot/constant_action_check.py`, `rl_godot/simple_ppo_train.py`, `rl_godot/play_model.py` —
  new option, requires `--env-path` like its siblings.
- `remote/cli.py` — `godot check` / `godot run` forward it to the pod-side invocation.

`--layout-seed` follows the same path, and is most useful on `play_model`, where pinning one
layout is what makes a policy's behaviour comparable across runs.

`simple_ppo_train` additionally gains `--seed`, currently never passed at all, so every run to date
has implicitly used base seed 0. It is a plain `StableBaselinesGodotEnv(seed=...)` kwarg, distinct
from `--layout-seed`: `--seed` sets the base that workers offset from, while `--layout-seed`
overrides the per-episode derivation entirely.

## Testing

The unit split follows the architectural seam.

**Plain suite** (`LayoutSampler`, no Godot runtime):

Deterministic geometry, asserted against exact values — no sampling involved:

- `PointOnSegment` at `t = 0`, `0.5`, `1` with zero offset returns start, midpoint, end.
- `PointOnSegment` with offset `h` lands exactly `h` from the segment along its XZ normal.
- `SampleInAabb` returns a point inside the box for the extremes of the RNG's range.

Composed sampling, the feature's core contract:

- Determinism: one seed produces one layout, repeatably. This is the reproducibility promise the
  whole feature rests on, and it belongs in the suite that runs by default.
- Distinct seeds produce distinct layouts — guards against a seed that is silently ignored, which
  is the failure mode that would make every other guarantee vacuous.
- Bounds: sampled positions lie within their configured `Aabb`.
- Separation: spawn→goal distance always meets `MinSpawnGoalDistance`.
- Disabled axes do not move: with `RandomizeGoal = false` the goal stays at its scene position
  while the rest still varies.
- Exhausted `MaxSampleAttempts` throws.

`LayoutSpec.FromConfig` overlay behaviour: a key present in the config wins, a key absent falls
back to the scene default rather than zeroing the field.

**Integration suite** (`[RequireGodotRuntime]` + `[TestCategory("Integration")]`):

- Sampled transforms actually land on the `SpawnMarker`, `Goal`, and `SpikeTrap` nodes.
- The player spawns at the randomised position, not the scene-authored one — the P1/ordering
  regression test.
- `SpikeTrap.Reset()` clears occupants; dying inside a trap does not leave a stale reference.
- `RandomizeLayout = false` reproduces today's fixed-layout behaviour exactly.

Note the suite currently cannot run without `DOTNET_ROLL_FORWARD=LatestMajor`, since the project
targets net8.0 and only .NET 10 is installed.

## Out of scope

- Procedural wall/maze generation. Only the placement of existing nodes is randomised.
- Curriculum schedules that widen ranges over training. The config makes them expressible later;
  no schedule is built.
- Randomising trap count, trap size, or enemy placement. The sampler's shape admits them; this
  design does not add them.
- ONNX export and in-editor policy playback.
