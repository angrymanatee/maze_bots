# Local-World Sensor — Design

Date: 2026-08-22
Status: Approved for planning

## Motivation

The RL controller currently observes two absolute world-frame poses: the player's
(`Player.GetObservation`) and the goal's (`Goal.GetObservation`). It cannot perceive terrain at
all. A policy trained on this can only memorise map coordinates — on `GoStraight` it learns "walk
toward $z=-10$", not "walk toward the goal, avoiding walls."

This adds a **local-world sensor**: an egocentric ray fan giving the agent line-of-sight distance
and class information about nearby geometry, plus an egocentric goal bearing replacing the absolute
goal position.

The design doc's open question (`docs/design_doc.md`, Observations) listed "Local map? / Graph
information of nearby enemies? / Pointer to goal? / Navigation Mesh?". This resolves it as: ray
fan + goal pointer, both body-frame. Enemy graph deferred (no enemies exist); nav-mesh rejected
(see Rejected alternatives).

## Scope

In scope:

- `Observation` generalised from a fixed pose struct to a variable-width payload.
- `RayFanSensor` — body-frame 360° ray fan with per-class channels and an `ImmediateMesh` debug
  draw.
- `GoalBearingSensor` — body-frame goal bearing + log-range, replacing `Goal`'s absolute position.
- **Heading actuator** — an explicit rotation action replacing `Player`'s `LookAt`, without which
  body-frame observations are unsound (see Why the heading change is load-bearing).
- `Player` drops `IObservation`; `Goal` drops `IObservation` and moves to a `"goal"` group.

Out of scope (deliberately):

- **Enemy observations.** `enemies/` is empty. The `enemy` class channel is reserved and reads
  zero (see Reserved channels) but no entity encoder is built.
- **Trap observations beyond the class channel.** `terrain/traps/` is empty; the `trap` layer is
  already named in `project.godot` and is picked up automatically once traps exist.
- **BEV occupancy grid.** Rejected for this task; see Rejected alternatives.
- **Proprioception** (own velocity, on-floor). Unnecessary: `Player._PhysicsProcess` rebuilds
  `velocity` from the command every tick, so planar velocity is a deterministic function of the
  last action and carries no extra information. Only `velocity.Y` persists, and it matters only
  for falling, which needs pits to exist first.
- **Recurrent policy / memory.** Target maps are reactive obstacle courses, not maze topologies
  requiring backtracking.
- **Mouse-driven facing.** `IJKL` covers manual aiming for now; mouse-look supplies a desired
  direction through the same path and can be added later without touching the plant.

## Why the heading change is load-bearing

Body-frame observations require body-frame actions — the mixed configuration (body-frame rays,
world-frame actions) is not merely inefficient but **unobservable**: the policy would have to emit
a world-frame vector from a body-frame observation without ever seeing $\theta$.

But `Player._PhysicsProcess` currently derives heading from the movement command:

```csharp
if (command.direction != Vector3.Zero)
    LookAt(Position + command.direction, Vector3.Up);
```

Heading is a pure function of the last nonzero action. Under **world-frame** actions this is
benign — a constant command $d$ yields a constant $\theta=\angle d$ and straight-line travel.
Under **body-frame** actions $a=(a_f,a_s)$ the world command is $d_t = R(\theta_{t-1})a_t$, so

$$\theta_t = \angle\!\big(R(\theta_{t-1})a_t\big) = \theta_{t-1} + \operatorname{atan2}(a_s, a_f)$$

Heading becomes an integrator driven by the action's own bearing. Two failure modes:

1. **Straight-line travel requires $a_s \equiv 0$ exactly.** Exploration noise on the strafe
   channel integrates directly into heading. `sync.gd` defaults `action_repeat = 8`, so
   $a_s/a_f = 0.1$ rotates the agent $8 \times 5.7° \approx 46°$ per agent step.
2. **Near-zero commands are singular.** $\operatorname{atan2}$ of two small noisy values is
   near-uniform, so the whole egocentric observation spins randomly while the agent is nearly
   stationary — exactly when it is deciding what to do.

Net effect: `LookAt` plus body-frame actions silently converts a holonomic planar plant into a
unicycle whose throttle and steering are the same knob. The fix is to give heading its own
actuator, making it proper state with bounded dynamics that persists at rest.

This is independently justified: both attacks are facing-dependent — `BasicRangedAttack.Run`
copies `GlobalTransform` onto the projectile, and the melee `Area3D` sweeps in front of the
player. Under `LookAt`, aiming and moving are the same action, so the agent cannot strafe around
a target while keeping it covered.

## Architecture

Four components, each independently testable:

1. **`Observation`** — the wire format. Widened to carry arbitrary-length payloads.
2. **Heading actuator** — `Player` + `Command` + action space. A plant change, not an observation
   change.
3. **`RayFanSensor`** — terrain perception. Child of `RLController`.
4. **`GoalBearingSensor`** — goal perception. Child of `RLController`.

Both sensors join the existing `"observation"` group, so `RLController.CollectObservations` picks
them up with no change to its logic. `rl_agent.gd` derives `obs_space` by iterating dict keys and
measuring array lengths, so it needs no change at all.

Sensors live under `RLController.tscn`, not `Player.tscn`: `RLController` is a `Node3D` parented
to `Player` by `SetController`, so `GlobalTransform` already tracks the player's pose and basis,
while manual play pays no raycast cost.

## Component 1 — `Observation`

`player/controllers/IObservation.cs`:

```csharp
public enum ObservationKind { Rays, GoalBearing }

public struct Observation
{
    public ObservationKind Kind;
    public float[] Values;
}
```

`Player` and `Goal` are removed from the enum along with their `IObservation` implementations
(see Component 4). `RLController.GetObservationDict` collapses to keying `observation.Values` by
the lowercased kind name.

## Component 2 — Heading actuator

**`Command`** gains a normalised turn channel; `direction` stays **world-frame** so
`ManualController` and `Player` are unaffected by the frame change:

```csharp
public struct Command
{
    public Vector3 direction;   // world-frame, unchanged
    public float turn;          // normalised [-1, 1]
    public Action action;
}
```

**`Player`** — remove the `LookAt` call; apply rotation from the command:

```csharp
[Export] public float MaxTurnRate = 3.0f;   // rad/s

RotateY(command.turn * MaxTurnRate * (float)delta);
```

`MaxTurnRate` lives on `Player` alongside `MovementSpeed`: the plant owns its physical limits, and
controllers emit normalised commands.

**Action space** (`rl_agent.gd`):

```gdscript
{
    "movement": {"size": 2, "action_type": "continuous"},   # body-frame (forward, strafe)
    "rotation": {"size": 1, "action_type": "continuous"},
}
```

`direction` is renamed to `movement` because its meaning changes from world-frame to body-frame;
keeping the old name would be actively misleading.

**`RLController.GetCommand`** performs the single body→world conversion. `ControllerBase` is a
`Node3D` child of `Player`, so its basis is the player's:

```csharp
Vector3 worldDirection = GlobalTransform.Basis * new Vector3(strafe, 0f, -forward);
```

(Godot forward is $-Z$.) Confining the rotation to `RLController` keeps `Command` semantics stable
and leaves `ManualController` untouched.

**`ManualController`** becomes twin-stick: `WASD` moves, a new `IJKL` cluster aims. Four input
actions are added to `project.godot` — `aim_forward`/`aim_back`/`aim_left`/`aim_right` (`I`/`K`/`J`/`L`).

The aim cluster is a **desired facing direction**, not a turn rate, and is camera-relative via the
existing `ToCameraRelativeDirection` helper — the same treatment `WASD` already gets. This is
deliberate: the eventual mouse-facing control also supplies an absolute direction, so it slots into
the same path with no change to the plant.

`Command.turn` stays a normalised **rate**, because that is what the plant physically limits. The
manual controller closes the outer loop itself with an exported `AimGain` (default 4.0),
saturating at the rate limit:

```csharp
float headingError = Mathf.Wrap(desiredHeading - currentHeading, -Mathf.Pi, Mathf.Pi);
command.turn = Mathf.Clamp(AimGain * headingError, -1f, 1f);
```

With no aim key held the desired direction is zero, the loop is skipped, and `turn = 0` — heading
simply holds. There is no ill-conditioned bearing to compute from a zero vector.

Keeping the actuator as a rate for both controllers means the human and the agent are subject to
the same `MaxTurnRate`, so manual play is an honest reference for what the policy can do.

Note: with `LookAt` gone the manually-driven player no longer auto-faces its movement direction.
This is the intended consequence of decoupling aiming from movement, not a regression — it is what
makes `IJKL` (and later the mouse) meaningful.

## Component 3 — `RayFanSensor`

`player/controllers/sensors/RayFanSensor.cs`, a `Node3D` implementing `IObservation`.

**Geometry.** A full 360° ring in the XZ plane, cast in **body frame** — ray $i$ at
$\varphi_i = 2\pi i / N$ measured from body forward, i.e. direction
$\texttt{GlobalTransform.Basis} \cdot (\sin\varphi_i, 0, -\cos\varphi_i)$.

A full ring rather than a forward cone: the plant is holonomic (the agent strafes and reverses at
full speed), so a cone would leave a blind spot it can move straight into.

**Exports:** `NumRays` (16), `RayLength` (10 m), `RayHeight` (0.25 m above the node origin — high
enough to clear the floor, low enough to sit strictly inside a flat hazard's 0.5 m sensor body
rather than tangent to its top face, which silently zeroed the trap channel), `ClassLayers`,
`DebugDraw` (false).

`ClassLayers` is a `Godot.Collections.Array<int>` of **1-based physics layer numbers**, matching
`project.godot`'s `layer_1`..`layer_5`. An ordered array rather than a `PropertyHint.Flags`
bitmask: a bitmask carries no ordering, so channel indices would depend on bit-iteration order
rather than on anything the author controls. Array position *is* the channel index — a stable,
inspectable contract. Reordering the array permutes the observation and invalidates checkpoints,
which is exactly the sort of change that should require an explicit edit.

There is no separate `CollisionMask` export. The ray mask is derived as the bitwise OR of
`ClassLayers`, so a layer cannot be an occluder without also being classifiable — one source of
truth, no configuration that silently encodes a hit as a miss.

**Encoding.** For each ray and each class layer $c$, emit

$$
o_{i,c} = \begin{cases}
1 - d_i / L & \text{ray } i \text{ hit a body on layer } c \\
0 & \text{otherwise}
\end{cases}
$$

Bounded in $[0,1]$, with "nothing in range" mapping to the neutral $0$ and "touching" to $1$. This
matches the addon's `_get_raycast_distance` convention and the ML-Agents ray-sensor convention.

Queries go through `GetWorld3D().DirectSpaceState.IntersectRay(...)` with the player's own RID
excluded.

**Reserved channels.** `ClassLayers` defaults to `{1, 3, 5}` — `world`, `enemy`, `trap`. All three
are already named in `project.godot`, but only `world` is populated. Widening the observation later
invalidates every trained checkpoint, so the 32 always-zero floats are cheaper than a forced
retrain. Width: $16 \times 3 = 48$.

**Debug draw.** The vendored `RaycastSensor3D.gd` has a `debug_draw` flag that draws nothing of its
own — `_create_debug_lines()` exists but its call site is commented out; the flag only leaves the
`RayCast3D` nodes enabled so they appear under the engine's *Visible Collision Shapes* rendering.
The C# implementation draws properly:

- A child `MeshInstance3D` + `ImmediateMesh`, rebuilt each physics tick **from the ray results
  already computed** — no second set of queries.
- **`TopLevel = true` on the `MeshInstance3D`.** `ImmediateMesh` vertices are mesh-local, but the
  sensor is a descendant of `Player`, which now rotates under `RotateY`. A child-space mesh would
  counter-rotate against the world-space hit points and the fan would shear off the true ray
  directions. `TopLevel` detaches it from the parent transform so world-space points can be fed
  in directly.
- **`StandardMaterial3D` with `ShadingMode = Unshaded` and `VertexColorUseAsAlbedo = true`.**
  Without the second flag per-vertex colours are silently discarded and every ray draws white.
- **Colour by outcome.** Miss: dim grey to full `RayLength`. Hit: drawn to the contact point,
  tinted by class (`world` white, `trap` red, `enemy` orange) so the class encoding entering the
  observation is directly visible rather than inferred.
- Toggling the export off frees the `MeshInstance3D`; toggling on recreates it.

Runtime-only, **not `[Tool]`**: C# tool scripts need editor assembly reloads and can take the
editor down on an exception, and `CLAUDE.md` warns this project is edited concurrently from the
Godot editor. The sensor is centred on the player, so there is nothing to preview-position.

`DebugDraw` defaults false, so headless training allocates no mesh and does no draw work.

## Component 4 — `GoalBearingSensor`

`player/controllers/sensors/GoalBearingSensor.cs`, a `Node3D` implementing `IObservation`.

Emits the goal in body frame, 3 floats:

$$(\cos\theta_{\text{rel}},\; \sin\theta_{\text{rel}},\; \log(1+d))$$

where $\theta_{\text{rel}}$ is the bearing from body forward to the goal, projected onto XZ, and
$d$ is the planar range. $(\cos,\sin)$ avoids the wrap discontinuity of a raw angle; $\log(1+d)$
compresses range so the signal stays informative both near and far.

**Goal lookup and grouping.** `Goal` currently implements `IObservation` and joins the
`"observation"` group, and `DistanceShaping` finds it via
`GetNodesInGroup("observation").OfType<Goal>()` — a lookup that does not actually care about
observations. Since `Goal` must stop emitting its absolute position (that is the generalisation
poison this change exists to remove), it drops `IObservation` and moves to a dedicated `"goal"`
group. `DistanceShaping` and `GoalBearingSensor` both resolve through `"goal"`.

Both follow `DistanceShaping`'s existing null-tolerant pattern — the controller scene can be
instantiated without a goal in the tree (controller-only tests), so the sensor caches with `??=`
and emits zeros when no goal exists.

**`Player` drops `IObservation`** and its `AddToGroup("observation")` call. Absolute position and
heading carry no transferable signal for reactive courses and let the policy memorise map
coordinates, defeating the rotation equivariance this change is built for.

**Existing test fallout.** Five files touch the observation API or the `"observation"` group and
will need updating alongside this change: `tests/PlayerTests.cs`, `tests/GoalTests.cs`,
`tests/RLControllerTests.cs`, `tests/DistanceShapingTests.cs`, and
`tests/RewardShapingIntegrationTests.cs`. The last two only need their goal fixtures moved to the
`"goal"` group.

## Resulting observation space

| Key | Width | Contents |
|---|---|---|
| `rays` | 48 | $16$ rays $\times$ $\{$world, enemy, trap$\}$ |
| `goalbearing` | 3 | $\cos\theta_{\text{rel}}, \sin\theta_{\text{rel}}, \log(1+d)$ |

Total 51 floats, all in $[-1,1]$ except $\log(1+d)$. Action space grows from 2 to 3.

## Rejected alternatives

**BEV occupancy grid.** The literature standard for tasks needing *mapping* — ML-Agents
`GridSensor`, Neural Map (Parisotto & Salakhutdinov 2018), CMP (Gupta et al. 2017), Active Neural
SLAM (Chaplot et al. 2020). It is not a strict upgrade over a ray fan: it pays off when the policy
must integrate observations over time into a map, which reactive obstacle courses do not require.
It also needs a CNN, and the vendored `GridSensor3D.gd` explicitly cannot see `StaticBody3D`
("add an area to static bodies to detect them"), so every `Wall` and trap would need an `Area3D`.

**Reusing the vendored `RayCastSensor3D`.** Free code, but splits the observation pipeline across
two languages and two mechanisms (C# `IObservation` group plus a GDScript node), `@tool` GDScript
is awkward to cover in the fast test lane, and its debug draw does not actually draw.

**World-frame rays.** Simpler, and adequate for reactive courses, but forfeits rotation
equivariance — the policy relearns the same obstacle geometry once per map orientation.

**Nav-mesh waypoint observations.** Nearly free and would trivially solve routing, but hands the
agent the global plan and leaves nothing interesting to learn.

**First-person RGB/depth.** Most general, worst sample efficiency, and unnecessary for a task
whose relevant structure is planar.

## Testing

**Fast lane** (`dotnet test MazeBots.csproj`) — pure static functions, no Godot runtime:

- `RayFanSensor.RayDirections(numRays)` returns unit vectors at the expected angles.
- `RayFanSensor.EncodeHit(distance, rayLength, hitLayer, classLayers)` — the per-ray channel
  block: `classLayers.Length` values in $[0,1]$, a miss encodes all-zero, a hit at distance 0
  encodes 1 in exactly the matching class channel and 0 in the rest.
- Assembled observation width equals `numRays * classLayers.Length` for any export combination.
- `GoalBearingSensor.Encode(relativePosition)` — $\cos^2+\sin^2 = 1$, bearing sign convention,
  monotonicity of $\log(1+d)$.
- `ManualController.AimToTurnRate(desiredHeading, currentHeading)` — output in $[-1,1]$, correct
  sign either side of the target, and takes the short way round across the $\pm\pi$ wrap.

**Integration lane** (`--settings integration.runsettings`):

- Sensor in a scene with a `Wall` at a known offset: the ray aimed at it reads the expected
  normalised distance in the `world` channel and zero elsewhere.
- Rotating the player rotates which ray index sees the wall — the body-frame property.
- `GoalBearingSensor` with no goal in the tree emits zeros rather than throwing.
- Toggling `DebugDraw` creates and frees the child `MeshInstance3D`.
- `Player` under a constant `turn` command rotates at `MaxTurnRate` and does not change heading
  under a pure-forward command — the regression test for the integrator failure mode.

Debug-draw visuals are not unit-tested beyond node lifecycle; correctness there is eyeball
verification under `godot-mono --path .`.
