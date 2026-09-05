# Level Architecture Design Doc

Tracks decisions about how a playable level/round is structured: `GameRunner`, `Goal`, `Player`,
the HUD, and the eventual RL interface. Seeded from questions the code review on 2026-07-21 raised
and deliberately left unresolved rather than guessing at during that fix pass — see commit `a69e051`
and the session that produced it for the concrete findings. This doc is the live scratchpad for the
design session working through them; update it as decisions land rather than treating it as a final
spec written after the fact.

## Current shape (as of 2026-07-21, post `a69e051`)

- `GameRunner` (`game/GameRunner.cs` + `.tscn`) wraps a `Map` (currently always `maps/Simple.tscn`),
  a `CountdownTimer`, and a `HUD`. It finds `Goal` via `GetTree().GetFirstNodeInGroup("Goal")` —
  first match, not validated-unique — and subscribes to its `Winner` signal. It pushes itself into
  `HUD` via `HUD.Bind(this)` rather than `HUD` looking it up.
- `Goal` (`terrain/Goal.cs`) emits `Winner(Team team)` when any `Player` body enters it. It doesn't
  know or care which `Player`/team "should" win.
- `GameRunner.Result` is one of `InProgress` / `Won` / `TimedOut`. `OnWinner` accepts the *first*
  `Winner` signal from *any* team as an unconditional win — the `Team` argument is carried through
  to the `GameEnded` signal but never validated against anything.
- `OnCountdownTimeout` (the loss-by-time-out path) emits `GameEnded` with `winningTeam =
  Team.NEUTRAL` to mean "nobody won" — reusing a `Team` enum value a real `Player`/NPC could also
  legitimately be assigned.
- There is currently no loss condition tied to player health. `Health.HealthChanged` is consumed
  only by the HUD for display; nothing checks it against zero to end the round.
- `HUD` still does its own `GetFirstNodeInGroup("Player")` and reaches directly into `Player`'s
  named children (`GetNode<Health>("Health")`, `GetNode<BasicRangedAttack>("BasicRangedAttack")`).
- RL hook-up already exists for combat: `ActionBase`-derived nodes (`BasicMeleeAttack`,
  `BasicRangedAttack`) emit a `Reward(oldReward, newReward)` signal on success, and `Player._Ready()`
  wires it directly to `controller.AccumulateReward`. `ControllerBase.reward` is the accumulated
  training signal; `ControllerBase.GetCommand()` is the action-taking surface `ManualController`
  and a future RL policy both implement.
- `docs/design_doc.md`'s high-level section frames PvP as an open "eventually, in that it's a
  race?" aspiration, with PvE explicitly scoped as the near-term target. The ultimate consumer of
  `GameRunner.Result` is meant to be an RL training loop (episode termination signal).

**None of the target architecture below is implemented yet** — it's the direction agreed on this
session, to be built as its own follow-up work.

## Architecture principles

These aren't answers to a single open question — they're general rules that should guide future
decisions in this area, not just the ones already made.

- **`Goal` is a pure sensor; `GameRunner` is the round orchestrator.** `Goal` only ever answers
  "who touched me" — no timers, no win/loss framing, no RL awareness. `GameRunner` is the single
  place that aggregates every way a round can end (goal reached, timer expired, and eventually
  health hitting zero) and the single place that turns those events into reward/side effects. This
  mirrors the existing `BasicMeleeAttack`/`Area3D` split already in the codebase (bare hitbox +
  separate reactive logic) — not a new pattern.
- **A level composes a terrain instance and a game-mode instance as siblings; neither is baked into
  the other.** (Supersedes an earlier version of this principle — twice now. First it was "`Map` is
  swappable, `Goal`/`Player` nested inside it"; that flipped to "a level is a whole `GameRunner`-
  rooted scene, `Goal`/`SpawnMarker` baked into the mode `.tscn` itself"; this is the third and
  current shape.) `game/GameRunnerBase.tscn`/`GoalReachGame.tscn` are reusable mode *templates* —
  round machinery only (`CountdownTimer`, `HUD`, exports), no terrain, no goal, no spawn point of
  their own. `terrain/*.tscn` scenes (e.g. `terrain/Simple.tscn`) are reusable raw arenas —
  geometry only, no camera, no mode awareness. A **level** (`maps/*.tscn`, e.g.
  `maps/GoStraight.tscn`) is what pairs the two: it instances a terrain scene and a mode scene as
  siblings, adds that level's `Goal`/`SpawnMarker` placements as children of the mode instance (and,
  if it wants one, a `Camera` as a child of the terrain instance), and is what `Main.tscn` actually
  points at. Strictly more flexible than either superseded version: the same mode template is
  reusable across different terrain without a new C# subclass, and the same terrain is reusable
  under a different mode.
- **No tree-searching (`GetFirstNodeInGroup`) anywhere in this flow.** The mode instance finds its
  own `Goal`/`SpawnMarker` children directly (`GetChildren().OfType<Goal>()`, etc.) rather than a
  group lookup — this holds regardless of *how* those children got there. Godot builds the entire
  composed tree (an instanced scene plus whatever children the parent scene locally adds under it)
  before any `_Ready()` runs anywhere in it, so a level's `Goal`/`SpawnMarker` — added to the mode
  instance from the level file, not baked into the mode template — are ordinary, findable direct
  children by the time the mode's own `_Ready()` executes. No C# needed to change when the
  composition style above changed. Everything downstream of the mode instance (`HUD`, instantiated
  `Player`s) receives references pushed to it. The `"Player"`/`"Goal"` group tags are vestigial and
  can be removed — nothing reads them. Side effect: iterating typed children instead of taking the
  first group match means an arbitrary number of `Goal`s or `SpawnMarker`s just works, no
  special-casing needed for "more than one."
- **`GameRunner` is a base type; each game mode is its own concrete subclass.** Matches the
  existing `ControllerBase`/`ActionBase` pattern already in this codebase (shared `Node3D` base +
  concrete subclasses), not a C# `interface` — the base needs to hold real node children and state,
  which an interface can't. Mode-specific win/loss policy (who counts as a valid winner, what ends
  the round with more than one player) lives in the subclass, never in the shared base. See
  "Decisions made" for the concrete split.

## Signal routing diagram

```mermaid
flowchart TD
    subgraph LEVEL["Level = maps/GoStraight.tscn (pairs a terrain instance with a mode instance)"]
        ROOT["GoStraight<br/>(level root, plain Node3D)"]
        TERRAIN["Simple<br/>terrain/Simple.tscn instance<br/>(floor, walls)"]
        CAMERA["Camera<br/>added by this level"]
        GR["GoalReachGame<br/>game/GoalReachGame.tscn instance<br/>Result / TimeRemaining"]
        GOAL["Goal(s)<br/>RewardValue, position -- added by this level"]
        SPAWN["SpawnMarker(s)<br/>position -- added by this level"]
        TIMER["CountdownTimer<br/>baked into the mode template"]
        HUD["HUD<br/>baked into the mode template"]
        ROOT --- TERRAIN
        ROOT --- GR
        TERRAIN --- CAMERA
        GR --- GOAL
        GR --- SPAWN
        GR --- TIMER
        GR --- HUD
    end

    PLAYER["Player<br/>(instantiated at a SpawnMarker's transform)"]
    HEALTH["Health"]
    AMMO["BasicRangedAttack"]
    MELEE["BasicMeleeAttack"]
    CTRL["ControllerBase<br/>(ManualController today / RL policy later)"]
    RL(["External RL training loop"])

    GR ==>|"AddChild() at SpawnMarker transform"| PLAYER
    PLAYER --- HEALTH
    PLAYER --- AMMO
    PLAYER --- MELEE
    PLAYER --- CTRL

    GOAL -->|"Winner(player)"| GR
    TIMER -->|Timeout| GR
    PLAYER -->|"Died (own health hit 0; all-players-dead ends the round)"| GR
    GR -->|"player.AccumulateReward(goal.RewardValue)"| PLAYER
    PLAYER -->|"controller.AccumulateReward(...)"| CTRL
    MELEE -->|Reward| CTRL
    AMMO -->|Reward| CTRL

    GR -->|"Bind(gameRunner, player)"| HUD
    GR -->|"GameEnded(result, player) signal"| HUD
    HEALTH -->|HealthChanged| HUD
    AMMO -->|AmmoChanged| HUD

    PLAYER -->|"controller.OnGameEnded(Died, null) -- immediate, own death"| CTRL
    GR ==>|"player.OnGameEnded(result, winner) -- round-level, per owned Player"| PLAYER
    PLAYER -->|"controller.OnGameEnded(result, winner) -- round-level"| CTRL
    CTRL -.->|"reward + OnGameEnded, read/handled at episode end"| RL
    PLAYER -.->|"GetCommand() each physics tick"| CTRL
```

`Simple` and `GoalReachGame` are siblings under the level root, not parent/child — the mode instance
never contains the terrain instance or vice versa; the level file is what pairs them. Solid thin
arrows are signals/method calls that exist today or are decided; double-line (`==>`) arrows are
direct method calls the mode instance makes on nodes it owns/instantiated, as opposed to a broadcast
signal (`HUD` gets a signal since it's a loosely-coupled observer; owned `Player`s get a direct
call). Dotted arrows are the RL integration boundary, which isn't designed yet beyond "these are the
right hooks" (see "Decisions made"). `---` edges are scene-tree composition (parent/child), not
signals. `Player` calling its own `controller.OnGameEnded` twice (once immediately on its own death,
once again when the round officially ends) is intentional — see "Decisions made."

## Decisions made

- **`GameRunner` stays separate from `Goal`; the countdown timer lives on `GameRunner`, not
  `Goal`.** Merging them would conflate "spatial trigger" with "round orchestration," breaks down
  the moment there's more than one `Goal` or a non-goal loss condition (health), and goes against
  how thin `Area3D` triggers are already used elsewhere in this codebase.
- **`Goal` and `SpawnMarker` are direct children of `GameRunner`, not nested inside `Map`.**
  (Revises the earlier "`Goal` stays part of `Map`" decision.) `GameRunner` finds them via typed
  children (`GetChildren().OfType<Goal>()` / `OfType<SpawnMarker>()`), never a group lookup. (This
  entry's framing of *how* `Goal`/`SpawnMarker` get there is superseded further down — see "a level
  composes a terrain instance and a mode instance as siblings" — but the direct-children/typed-
  lookup claim itself still holds.) Resolves the old multi-`Goal` open question for free: however
  many `Goal`/`SpawnMarker` children exist, the mode instance handles all of them uniformly, no
  first-match ambiguity.
- **`Player` is dynamically instantiated by `GameRunner` at each `SpawnMarker`'s transform**,
  parented directly under `GameRunner` (not authored into any scene file). Team/player-count is a
  round-level decision (PvE today, maybe PvP later per the design doc) — however many
  `SpawnMarker`s a level has is how many `Player`s get spawned. Not building this instantiation
  logic yet — deliberate YAGNI deferral, since there's exactly one map and one player today — but
  the mechanism (`SpawnMarker` as a direct `GameRunner` child) is now concrete enough to build
  against whenever that work starts.
- **`HUD` does zero discovery of its own.** `GameRunner` resolves `Player` (from the spawn step
  above) and pushes it into `HUD.Bind()` alongside itself. `Player` exposes `Health`/`RangedAttack`
  as public properties instead of `HUD` (or `GameRunner`) reaching into named children — keeps
  `Player`'s internal node layout private regardless of who does the wiring.
- **RL interfaces through `ControllerBase` — confirmed, not new.** `GetCommand()` is the
  action-taking surface, `reward`/`AccumulateReward` is the training signal, exactly as
  `ManualController` and the existing melee/ranged reward wiring already use it.
- **Reward-for-reaching-the-goal is split three ways, none of which is "`Goal` calls `Player`
  directly":**
  - `Goal` owns the *value*: gets `[Export] public float RewardValue`, a designer-tunable "how much
    is reaching this goal worth" (also sets up per-goal/checkpoint variation later).
  - `GameRunner` owns *routing*: `OnWinner` calls `player.AccumulateReward(rewardValue)`, reading
    `RewardValue` off whichever `Goal` child fired — same "orchestrator translates round events into
    effects" role it already has for `Result`/`GameEnded`.
  - `Player` owns the *passthrough*: a narrow `public void AccumulateReward(float amount)` forwards
    to its private `controller`, so nobody outside `Player` needs a reference to the controller
    itself.
  - Rationale: having `Goal` call reward-accumulation directly would make a supposedly-dumb sensor
    responsible for knowing RL semantics exist, breaking the sensor/orchestrator principle above.
- **`Goal.Winner` should carry the `Player` reference, not just `Team`.** Needed to route reward to
  the correct player (matters more once there's more than one). Bonus: gives a path to resolving
  open question 4 below — a winner-carrying-`Player` can be null on timeout instead of forcing
  `Team.NEUTRAL` to stand in for "nobody."
- **`GameRunner` notifies each owned `Player` directly on game end; RL never talks to `GameRunner`
  at all.** (Revises the earlier "external RL loop subscribes to `GameRunner.GameEnded`" idea.)
  When the round ends, `GameRunner` calls `player.OnGameEnded(result, winner)` directly on each
  `Player` it owns — a plain method call, not a signal, matching how it already calls
  `player.AccumulateReward(...)` on nodes it holds direct references to. `Player` forwards the raw
  `(result, winner)` to a new `ControllerBase.OnGameEnded(GameResult result, Player winner)` —
  virtual, no-op by default, same shape as `GetCommand()`. `Player` doesn't pre-interpret "did I
  win"; that's left to whatever reads it. Net effect: `ControllerBase` becomes the *only* RL-facing
  surface — actions via `GetCommand()`, reward via `AccumulateReward`, episode-end via
  `OnGameEnded` — instead of RL code needing a second integration point on `GameRunner`. `HUD`
  still gets game-end via the existing `GameEnded` *signal* through `Bind()`, since it's a
  loosely-coupled UI observer rather than a node `GameRunner` directly owns — different
  relationship, different mechanism, deliberately.
- **Player-health-zero ends the round for `GoalReachGame` — fully resolves open question 3,
  including the multi-player caveat.** Two distinct things happen at two different levels, both
  triggered by a `Player`'s own health reaching zero:
  - *Per-player, immediate:* `Player` subscribes to its own `Health.HealthChanged` — same place and
    pattern it already uses to wire `meleeAttack.Reward`/`rangedAttack.Reward` to
    `controller.AccumulateReward`. On `current <= 0`, `Player` calls
    `controller.OnGameEnded(GameResult.Died, null)` directly, immediately — that player's own
    episode is over the instant it dies, independent of what the rest of the round is doing. This
    lives in `Player`, not `GoalReachGame`/`GameRunnerBase`: "I know when I'm dead" is a universal
    truth about having health, not mode-specific policy.
  - *Round-level, aggregate:* `Player` also emits a new `Died` signal at the same moment, so the
    `current <= 0` threshold check exists in exactly one place rather than being duplicated.
    `GoalReachGame` subscribes to each spawned `Player`'s `Died` and tracks how many are still
    alive; when the last one dies, it calls the shared `EndRound(GameResult.Died, null)`. *This* is
    `GoalReachGame`-specific policy (per the base/subclass split above) — a future mode could use a
    different aggregate rule (e.g. last-one-standing) without touching `Player` or
    `GameRunnerBase`.
  - Net effect: with today's single player, both paths fire together (trivial case). With multiple
    players, one dying early gets its own terminated episode immediately while the round stays
    `InProgress` for the rest — and when the round does conclude, `GoalReachGame`'s normal
    `EndRound` broadcast reaches every player again, including already-dead ones, carrying the
    round's final outcome. `Player` calling its own controller's `OnGameEnded` twice in that case
    (own death, then round conclusion) is intentional, not a bug — "I died" and "how the round
    concluded overall" are different pieces of information. `GameResult.Died` is a new case,
    distinct from `TimedOut`, since they're meaningfully different termination reasons.
- **`GameRunner` becomes a base type (`GameRunnerBase`); the PvE design from this whole session is
  `GoalReachGame : GameRunnerBase` — resolves open question 1.** Matches the existing
  `ControllerBase`/`ActionBase` pattern (shared `Node3D` base + concrete subclasses), not a C#
  `interface` — the base needs to hold a real node child (`CountdownTimer`) and real state
  (`Result`), which an interface can't provide.
  - `GameRunnerBase` (mode-agnostic): `Result`, `TimeRemaining`, the `GameEnded` signal, the
    `CountdownTimer` child and its timeout → `TimedOut` handling, `Player`-spawning at
    `SpawnMarker`s, and a shared `protected EndRound(GameResult result, Player winner)` helper —
    the idempotency guard + stop-timer + notify-each-owned-`Player` + emit-`GameEnded` boilerplate
    every ending shares.
  - `GoalReachGame` (PvE-specific policy): finds its own `Goal` children and implements "first
    `Winner` from any team wins" — correct today specifically *because* it's scoped to a mode with
    one team; also implements the all-players-dead aggregate rule above.
  - A hypothetical future PvP mode is a different `GameRunnerBase` subclass with its own
    win/elimination policy, never touching `GoalReachGame`. Why this was the blocker on open
    question 1: "first winner wins" and "one death ends it" never needed to become
    general-purpose rules — they were always `GoalReachGame`-specific choices, correctly simple
    because this mode only ever has one team. `GameRunnerBase.tscn` / `GoalReachGame.tscn` are
    separate, independently-authored scenes, not a Godot-inherited pair — this codebase doesn't use
    scene inheritance anywhere (confirmed while implementing this plan; corrects an earlier, wrong
    assumption in this doc that it did), same pattern as `ControllerBase.tscn`/`ManualController.tscn`.
- **`Team` gets a new `None` value, distinct from `NEUTRAL` — resolves open question 4.** `None` is
  the genuine "unset/not applicable" sentinel (put first in the enum so it's the implicit default
  for any uninitialized `Team` field). `NEUTRAL` stops being overloaded as a placeholder and becomes
  a real, assignable team — reserved for hostile-to-everyone enemies (design doc's future
  `Booper`/`DamnBats`, which need a team that attacks all players regardless of theirs). Combined
  with `Goal.Winner`/`GameEnded` already carrying a nullable `Player` instead of `Team`, nothing in
  the win/loss signal path needs a `Team` sentinel at all anymore — `winner` is simply `null` on a
  non-win ending.
- **A level composes a terrain instance and a mode instance as siblings, rather than the mode scene
  bundling `Goal`/`SpawnMarker` itself — refines the "`Goal`/`SpawnMarker` are direct children"
  decision above, doesn't reverse it.** `game/GoalReachGame.tscn` is now a bare, reusable mode
  template (`CountdownTimer` + `HUD` + script + exports only). A level (`maps/*.tscn`) instances the
  mode template and adds `Goal`/`SpawnMarker` as children of that instance from the level file
  itself. The underlying claim from the earlier decision — "`Goal`/`SpawnMarker` are direct children
  of the mode instance, found via typed children, never a group lookup" — is still exactly true,
  just achieved by level-composition instead of being hardcoded into the mode's own `.tscn`; no C#
  changed for this (see "No tree-searching" in Architecture principles for why). What this buys:
  the same mode template is now reusable across different terrain/levels without a new subclass,
  and the same terrain is reusable under a different mode. First applied in `maps/GoStraight.tscn`.
- **A future level-swapping config is plausible but not designed.** If/when actual level swapping
  gets built, some kind of config (likely a Godot `Resource`) could parametrize a `GameRunner`
  instance at load time — e.g. which level scene to instantiate, or overrides like time limit —
  rather than every level variant hardcoding its own values. Noted so the idea isn't lost; no shape
  decided, and nothing here should be built until level swapping is an actual near-term need.

## Code organization

Three folders now have distinct, non-overlapping jobs — this is the concrete filesystem shape of
the terrain/mode/level split in "Architecture principles" above:

- **`terrain/`** — raw, reusable arena content; no mode or camera awareness. `Simple.tscn` (an
  arena layout — floor, four walls) instances `terrain/components/` (`Floor.tscn`,
  `Wall.cs`/`.tscn`/`.cs.uid` — the building blocks an arena is made of) and, once any level
  places one, `terrain/traps/` (`SpikeTrap.cs`/`.tscn`/`.cs.uid`, the first trap — an `Area3D` that
  damages the player on entry and every `DamageInterval` while inside; no terrain or map instances
  one yet).
- **`game/`** — reusable game-mode logic and the entities a mode owns, not terrain. `GameRunnerBase`
  (shared round machinery) and `GoalReachGame` (PvE-specific policy, extends `GameRunnerBase`) are
  mode *templates* — `.cs` + `.tscn` pairs with no terrain/goal/spawn content baked in. Any future
  game mode adds another `GameRunnerBase` subclass here. `Goal.cs`/`.tscn` and
  `SpawnMarker.cs`/`.tscn` also live here (moved from `terrain/` earlier this session) since they're
  added to a mode instance by whichever level uses them, not authored as part of any specific
  terrain.
- **`maps/`** — composed, playable levels (this folder was removed earlier this session when
  levels were mode-rooted scenes, then reintroduced once levels became terrain+mode compositions —
  see the "level composes a terrain instance and a mode instance as siblings" decision below). Each
  `maps/*.tscn` pairs one terrain instance with one mode instance as siblings, adds that level's
  `Goal`/`SpawnMarker` placements to the mode instance, and optionally adds a `Camera` to the
  terrain instance. `maps/GoStraight.tscn` is the first one; `Main.tscn` points at it directly. A
  second level reusing the same `GoalReachGame` template with different terrain or `Goal`/
  `SpawnMarker` placement is just another `maps/*.tscn` file — no new C# needed.

## Open questions

None currently — all four are resolved as of this session. Kept here (struck through) as a record
of what was asked and where the answer lives; new open questions should be added above this list as
they come up.

1. ~~Win-condition / `Team` semantics, including multi-player elimination.~~ Resolved — see
   "Decisions made" (`GameRunnerBase`/`GoalReachGame` split: "first winner wins" and "all-players-
   dead ends the round" are `GoalReachGame`-specific policy, correctly simple because that mode only
   ever has one team; a future PvP mode gets its own subclass and its own rules).
2. ~~Multi-`Goal` mechanics.~~ Resolved — see "Decisions made" (`Goal`/`SpawnMarker` as direct
   `GameRunner` children found via typed-children iteration handles any count uniformly).
3. ~~Player-health-zero loss condition.~~ Resolved — see "Decisions made" (`Player` notifies its
   own controller immediately on its own death; `GoalReachGame` separately tracks the all-dead
   aggregate; new `GameResult.Died` case).
4. ~~`Team.NEUTRAL` as a "no winner" sentinel.~~ Resolved — see "Decisions made" (new `Team.None`
   as the real "unset" sentinel; `NEUTRAL` becomes a real hostile-to-all team; win/loss signals
   carry a nullable `Player`, not `Team`, at all).
