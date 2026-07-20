# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

MazeBots is a single-player 3D obstacle-course game built in Godot 4.7 with C#, designed as a
reinforcement learning training environment (sibling project to `battle_bots`, which trains
multi-unit arena combat agents). One player character navigates a course of traps, terrain
hazards, and simple enemies to reach a goal within a time limit. See
[`docs/design_doc.md`](docs/design_doc.md) for the full design; summary below.

**Player actions:**
- Move — full speed when off cooldown, reduced speed while an attack is on cooldown.
- Melee attack — has a cooldown.
- Ranged attack — has a cooldown and limited ammo.

The high-level doc frames melee vs. ranged as an open question ("Melee or Ranged? Both?"), but the
Player Character section specs out both, so the working assumption is the player gets both actions —
and both are now implemented (`BasicMeleeAttack`, `BasicRangedAttack`). Revisit if the design doc
is updated to drop one.

**Enemies:**
- Booper — walks directly toward the player and attacks.
- Damn Bats — moves via Brownian motion.

**Traps & terrain:**
- Goal area — where the player is trying to reach.
- Walls — impassable terrain.
- Spikes / Lava — damages anyone standing on it.
- Pit — player falls in and respawns at a designated pit respawn location.

PvE only for now; the design doc floats a future PvP/race mode as a stretch goal.

**All first-party C# code lives in the `MazeBots` namespace** (file-scoped `namespace MazeBots;`,
one line after the `using`s). This isn't cosmetic: the `Action` enum (`ControllerBase.cs`) collides
by name with `System.Action`, and `terrain/Goal.cs` already has `using System;` — without the
namespace, an unqualified `Action` reference in that file would be ambiguous. Same-namespace types
win over `using`-imported ones in C# lookup, so this also forecloses the collision. Vendored code
under `addons/` is exempt — don't namespace third-party sources.

## Current State

The C# project exists (`MazeBots.csproj`/`MazeBots.sln`, created via Godot's "Create C# solution").
The player character is implemented and controllable; the rest of the game (enemies, traps, HUD,
RL integration) is still ahead.

- **Implemented:** `player/` (movement, cooldown, health, melee + ranged attacks, pluggable
  controller), `ui/` (spectator camera), and a hand-built `terrain/` + `maps/Simple.tscn` test arena
  (walls, a goal trigger, a floor) that the project owner is iterating on directly in the Godot
  editor alongside this file. `project.godot`'s `run/main_scene` points at `maps/Simple.tscn`.
- **`Wall` and `Floor` are now `StaticBody3D`** (were `Area3D`, which has no physical collision
  response — `CharacterBody3D.move_and_slide()`/`IsOnFloor()` only resolve against
  `PhysicsBody3D`-derived nodes). `Goal` and the attack hitboxes correctly stay `Area3D` — those are
  trigger/overlap-only by design.
- **`Wall.cs`'s deserialization-order null-ref is fixed.** Its exported `Size` setter used to touch
  `_collision`/`_mesh` directly, which threw when Godot applied the serialized `Size` value during
  scene deserialization (before `_Ready()` had resolved those node references). Fixed by guarding
  with `IsNodeReady()` and applying the pending size from `_Ready()` instead of overwriting it with
  a hardcoded default (the old `_Ready()` also silently discarded any `Size` set via the scene file
  — that's fixed too).
- **GdUnit4 is installed** (`addons/gdUnit4/`, copied from `battle_bots`, plus the same
  `gdUnit4.api`/`gdUnit4.test.adapter`/`Microsoft.NET.Test.Sdk` NuGet packages). 26 tests exist in
  `tests/` covering `Command`, `ControllerBase`, `ActionBase`, `Health`, `Player.GetCooldown`,
  `ManualController` (idle-input case), and a `Wall.Size` regression test for the null-ref fix
  above. All pass — see Commands below to run them.
- **Not implemented:** `enemies/` (Booper, Damn Bats), `traps/` (spikes/lava, pits), HUD/timer,
  RL addon.

New gameplay logic should get a GdUnit4 test in `tests/` alongside it, following the existing
files' pattern: no `[RequireGodotRuntime]` for tests of plain C# types (e.g. the `Command` struct);
add it for anything touching a `GodotObject`-derived type (most of this codebase). Node-tree/physics
-dependent behavior (Area3D overlap detection, Timer-gated `Run()` calls, `_PhysicsProcess`) isn't
covered — none of the existing tests exercise a live scene tree, matching `battle_bots`'s own test
suite, which has the same gap.

**⚠️ This project is being edited concurrently from the Godot editor.** Files may change between
your reads — re-read before editing, and don't assume file state from earlier in a session is still
current for anything under `terrain/`, `maps/`, or `player/`.

## Commands

- Build: `dotnet build` (works — the C# project exists).
- Run headless: `godot-mono --headless --path . --quit-after <N>` (use the **Mono** build — plain
  `godot` has no C# loader and will error on every `.cs` script reference).
- Open in editor: `godot-mono -e --path .`
- Godot 4.7.1 (Mono build at `godot-mono`) and .NET 10.0.302 are installed locally.
- Run tests: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test
  MazeBots.csproj` (or use the `/run-tests` slash command, ported from `battle_bots`). `GODOT_BIN`
  is required for any test tagged `[RequireGodotRuntime]` — GdUnit4 boots a headless Godot instance
  to run those.

## Architecture

### Core Patterns

Follows `battle_bots`'s Controller-Unit pattern, adapted to a single player character and merged
into one concrete class (no `UnitBase`/`Fighter` split — there's only ever one `Player`):
`Player` (`CharacterBody3D`) is a passive body that executes commands each physics frame; a
`ControllerBase`-derived node named `"Controller"`, attached as a child, supplies those commands.
`ManualController` (keyboard/mouse) is the controller today; a future RL controller implements the
same `ControllerBase` contract and gets swapped in by attaching it as the `"Controller"` child
instead — same swap mechanism `battle_bots` uses (its map scene attaches `RandomController` to
`Fighter` rather than baking a controller into `Fighter.tscn`).

Command flow: `ControllerBase.GetCommand()` → `Player._PhysicsProcess()` → `DoAction()` / movement.
Reward flow (for future RL use): attack scripts call `ActionBase.AccumAndEmitReward()` → `Reward`
signal → `ControllerBase.AccumulateReward()`.

One deliberate divergence from `battle_bots`: the `Action` enum is `{ None, Melee, Ranged }`
(named, per the design doc) rather than `battle_bots`'s generic `{ A, B, C, D }` slots.

### Key Systems

- **`player/Player.cs`** — `CharacterBody3D`. Movement scales by `CooldownSpeedFraction` while an
  action is on cooldown (per the design doc's "full speed off cooldown, reduced speed on cooldown").
  Implements `IDamageable.Hit(float)` via its `Health` child. Also carries a `Team` enum
  (`NEUTRAL, A, B, C, D`) added directly in the editor by the project owner, currently consumed by
  `terrain/Goal.cs`'s `Winner` signal — not part of the `battle_bots` port, keep it.
- **`player/controllers/`** — `ControllerBase.cs` (the `Command` struct + `Action` enum + reward
  accumulation, same shape as `battle_bots`) and `ManualController.cs` (reads
  `move_forward/back/left/right` for direction, `attack_melee`/`attack_ranged` for actions — see
  `project.godot [input]`).
- **`player/attacks/`** — `ActionBase.cs` (ported as-is). `IDamageable.cs` is a new interface
  (`bool Hit(float amount)`) — the minimal contract attacks need to damage something; `Player`
  implements it today, a future `Enemy` base class should too. `BasicMeleeAttack.cs` (ported,
  faction-check dropped since this is PvE — hits anything in the `"Enemy"` group instead).
  `BasicRangedAttack.cs` + `Projectile.cs` are new (no ranged attack exists in `battle_bots` to
  port) — ammo-limited, spawns a `Projectile` (`Area3D`) that flies forward and self-destructs on
  hit or after `Lifetime`.
- **`player/components/Health.cs`** — ported from `battle_bots`, with two bugs fixed in the port:
  `Hit()` now subtracts from `CurrentHealth` (original added, which healed on hit), and the
  low-health color band is now red (original reused the high-health green for both).
- **`enemies/`** — not implemented. Booper (chase-and-attack) and Damn Bats (Brownian motion) are
  planned per the design doc.
- **`traps/`** — not implemented. Spikes/lava (damage-on-contact) and pits (respawn-on-contact) are
  planned.
- **`terrain/` and `maps/Simple.tscn`** — built directly in the editor by the project owner, not
  ported from `battle_bots`: `Wall.cs` (`[Tool]`-annotated, resizable via an exported `Size`) and
  `Floor.tscn` are `StaticBody3D` (solid, collidable — see Current State for the fix history).
  `Goal.cs` (emits a `Winner(Team)` signal when a `Player` enters) stays `Area3D` — trigger-only by
  design. `maps/Simple.tscn` composes `Floor` + 4 `Wall`s + a `Goal` + `Player` + the spectator
  `Camera` + a light; it's `project.godot`'s `run/main_scene`.
- **`ui/`** — `camera.gd` + `Camera.tscn`, ported verbatim from `battle_bots`: a free-pan spectator
  camera (arrow keys), not tied to the player. Treat as a placeholder until a follow-camera exists.
  HUD (e.g. time-limit countdown) is still planned.
- **`tests/`** — GdUnit4 `[TestSuite]` classes: `CommandTests`, `ControllerBaseTests`,
  `ActionBaseTests`, `HealthTests`, `PlayerTests`, `ManualControllerTests`, `WallTests`.

### Physics Layers

Set in `project.godot [layer_names]`: layer 1 `world`, layer 2 `player`, layer 3 `enemy`, layer 4
`attack`, layer 5 `trap`. Current assignments: `Player` is `collision_layer=2`,
`collision_mask=5` (world + enemy — physically bump into solid terrain and enemies).
`BasicMeleeAttack`'s `Area3D` and `Projectile` are `collision_layer=8`, `collision_mask=4` (attack
layer, detect only `enemy`). `Goal`'s `Area3D` is `collision_mask=2` (detect only `player`) —
this only works because `Player` occupies the `player` layer; that dependency broke before
`Player.tscn` set `collision_layer=2` explicitly (root cause of a bug fixed while wiring the
player up).

**3D physics engine is Jolt Physics** (`project.godot [physics] 3d/physics_engine="Jolt Physics"`),
not the default Godot Physics — `battle_bots` uses the default engine, so don't assume behavior
parity between the two projects for `CharacterBody3D`/`RigidBody3D` tuning, collision callbacks, or
other physics APIs; check Jolt's docs where they diverge.

### Scene Hierarchy

`maps/Simple.tscn` (the current `run/main_scene`) → `Floor` + 4 `Wall`s + `Goal` (all `terrain/`,
`Area3D`-based, see Current State) + `Player` (with its `Controller`/`Health`/attack children) +
the spectator `Camera` + a `DirectionalLight3D`. No top-level `Main.tscn` wrapper exists yet
(`battle_bots` has one); `maps/Simple.tscn` is set directly as the main scene for now.

## RL Integration Status

No RL addon is installed. `battle_bots` uses the Godot RL Agents addon
(`addons/godot_rl_agents/`, providing `AIController3D`, sensors, and a Python-bridge `sync.gd`);
the same addon is the likely path here given the shared RL-training goal, but nothing has been
added to this repo yet. `ManualController` is the interim, human-playable controller — a future RL
controller would implement `ControllerBase` the same way and get attached as the `Player`'s
`"Controller"` child in its place.
