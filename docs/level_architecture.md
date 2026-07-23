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
- **A level is a whole `GameRunner`-rooted scene, not a swappable `Map` under a generic
  `GameRunner`.** `Map` holds only static/physical terrain (floor, walls, traps) and has no opinion
  about goals, spawns, or players. `Goal`(s) and `SpawnMarker`(s) are direct children of
  `GameRunner`, authored/positioned to match that specific map's topology. Swapping levels means
  swapping the whole `GameRunner` scene (`Map` + its matching `Goal`/`SpawnMarker` placements
  together), not just the `Map`. (Supersedes an earlier version of this principle that had `Map` as
  the swappable unit with `Goal`/`Player` nested inside it — revised this session.)
- **No tree-searching (`GetFirstNodeInGroup`) anywhere in this flow.** `GameRunner` finds its own
  `Goal`/`SpawnMarker` children directly (`GetChildren().OfType<Goal>()`, etc.) since they're
  authored as its own children now, not nested in a searched subtree. Everything downstream of
  `GameRunner` (`HUD`, instantiated `Player`s) receives references pushed to it. Once this lands,
  the `"Player"`/`"Goal"` group tags are vestigial and can be removed — nothing reads them anymore.
  Side effect: iterating typed children instead of taking the first group match means an arbitrary
  number of `Goal`s or `SpawnMarker`s just works, no special-casing needed for "more than one."
- **`GameRunner` is a base type; each game mode is its own concrete subclass.** Matches the
  existing `ControllerBase`/`ActionBase` pattern already in this codebase (shared `Node3D` base +
  concrete subclasses), not a C# `interface` — the base needs to hold real node children and state,
  which an interface can't. Mode-specific win/loss policy (who counts as a valid winner, what ends
  the round with more than one player) lives in the subclass, never in the shared base. See
  "Decisions made" for the concrete split.

## Signal routing diagram

```mermaid
flowchart TD
    subgraph LEVEL["Level scene = a specific GoalReachGame.tscn (extends GameRunnerBase)"]
        GR["GoalReachGame<br/>Result / TimeRemaining"]
        MAP["Map<br/>(terrain only: floor, walls, traps)"]
        GOAL["Goal(s)<br/>RewardValue, position"]
        SPAWN["SpawnMarker(s)<br/>position"]
        TIMER["CountdownTimer"]
        HUD["HUD"]
        GR --- MAP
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

Solid thin arrows are signals/method calls that exist today or are decided; double-line (`==>`)
arrows are direct method calls `GameRunner` makes on nodes it owns/instantiated, as opposed to a
broadcast signal (`HUD` gets a signal since it's a loosely-coupled observer; owned `Player`s get a
direct call). Dotted arrows are the RL integration boundary, which isn't designed yet beyond "these
are the right hooks" (see "Decisions made"). `---` edges are scene-tree composition (parent/child),
not signals. `Player` calling its own `controller.OnGameEnded` twice (once immediately on its own
death, once again when the round officially ends) is intentional — see "Decisions made."

## Decisions made

- **`GameRunner` stays separate from `Goal`; the countdown timer lives on `GameRunner`, not
  `Goal`.** Merging them would conflate "spatial trigger" with "round orchestration," breaks down
  the moment there's more than one `Goal` or a non-goal loss condition (health), and goes against
  how thin `Area3D` triggers are already used elsewhere in this codebase.
- **`Goal` and `SpawnMarker` are direct children of `GameRunner`, not nested inside `Map`.**
  (Revises the earlier "`Goal` stays part of `Map`" decision.) `GameRunner` finds them via typed
  children (`GetChildren().OfType<Goal>()` / `OfType<SpawnMarker>()`), never a group lookup. This
  is what makes "a level = a whole `GameRunner` scene" (see principles) concrete, and it resolves
  the old multi-`Goal` open question for free: however many `Goal`/`SpawnMarker` children exist,
  `GameRunner` handles all of them uniformly, no first-match ambiguity.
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
    because this mode only ever has one team. `GameRunnerBase.tscn` / `GoalReachGame.tscn` — the
    latter a Godot inherited scene off the former, same pattern as `ControllerBase.tscn`.
- **`Team` gets a new `None` value, distinct from `NEUTRAL` — resolves open question 4.** `None` is
  the genuine "unset/not applicable" sentinel (put first in the enum so it's the implicit default
  for any uninitialized `Team` field). `NEUTRAL` stops being overloaded as a placeholder and becomes
  a real, assignable team — reserved for hostile-to-everyone enemies (design doc's future
  `Booper`/`DamnBats`, which need a team that attacks all players regardless of theirs). Combined
  with `Goal.Winner`/`GameEnded` already carrying a nullable `Player` instead of `Team`, nothing in
  the win/loss signal path needs a `Team` sentinel at all anymore — `winner` is simply `null` on a
  non-win ending.
- **A future level-swapping config is plausible but not designed.** If/when actual level swapping
  gets built, some kind of config (likely a Godot `Resource`) could parametrize a `GameRunner`
  instance at load time — e.g. which level scene to instantiate, or overrides like time limit —
  rather than every level variant hardcoding its own values. Noted so the idea isn't lost; no shape
  decided, and nothing here should be built until level swapping is an actual near-term need.

## Code organization

Folder layout follows the same logic as the scene-tree decisions above: a file lives with the
system that *owns/consumes* it, not necessarily where its instance sits at runtime.

- **`GameRunner.cs`/`.tscn` splits into `GameRunnerBase.cs`/`.tscn` (shared) and
  `GoalReachGame.cs`/`.tscn` (PvE-specific), both in `game/`.** Any future game mode adds another
  `GameRunnerBase` subclass alongside `GoalReachGame`, same folder.
- **`Goal` moves from `terrain/` to `game/`.** Now that `Goal` is structurally a `GameRunner`
  (`GoalReachGame`) child (not nested in `Map`), this is a clean fit rather than just a conceptual
  one — `terrain/` narrows to purely static/physical content: floor, walls, and eventually traps.
- **`SpawnMarker` lives in `game/`**, for the same reason as `Goal` — it's a direct `GameRunner`
  child. A lightweight `Marker3D`-derived placeholder; precise shape (just a transform, or does it
  need a team/slot index for future multi-player?) isn't decided yet.
- **`traps/` goes under `terrain/traps/`, not a top-level folder.** Doesn't have any content yet —
  `docs/design_doc.md` still lists traps as unchecked — but the folder now exists ahead of the code
  so whoever builds the first one doesn't have to guess.
- **`terrain/` splits into `terrain/` (maps/arenas — currently `Simple.tscn`, terrain-only per the
  `Goal`/`Player` moves above) and `terrain/components/` (the reusable building blocks a map is
  made of — `Floor.tscn`, `Wall.cs`/`.tscn`).** A map instances components; it isn't one itself.
  `GoalReachGame.tscn` references `terrain/Simple.tscn` as its `Map` child.

All moves in this section are done: `Goal`/`GameRunnerBase`/`GoalReachGame`/`SpawnMarker` landed as
part of the level-architecture implementation plan; `Simple.tscn` (`maps/` → `terrain/`),
`Floor.tscn`/`Wall.cs`/`Wall.tscn` (`terrain/` → `terrain/components/`), and `traps/` (top-level →
`terrain/traps/`) landed in a follow-up pass. `maps/` no longer exists.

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
