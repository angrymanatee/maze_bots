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
Player Character section specs out both, so the working assumption is the player gets both actions.
Treat this as unresolved until the design doc is updated.

**Enemies:**
- Booper — walks directly toward the player and attacks.
- Damn Bats — moves via Brownian motion.

**Traps & terrain:**
- Goal area — where the player is trying to reach.
- Walls — impassable terrain.
- Spikes / Lava — damages anyone standing on it.
- Pit — player falls in and respawns at a designated pit respawn location.

PvE only for now; the design doc floats a future PvP/race mode as a stretch goal.

## Current State

This repo is at the **empty-skeleton stage**: folder layout and engine config are in place, but no
gameplay code exists yet.

- **No C# project yet.** `project.godot` has `[dotnet] project/assembly_name="MazeBots"` set, but no
  `.csproj`/`.sln` exists. Opening the project in the Godot editor and creating the first C# script
  will generate the solution (Godot's "Create C# solution" step, same as `battle_bots`'s
  `BattleBots.csproj`).
- **No addons installed.** `battle_bots` uses the Godot RL Agents addon (for the Python↔Godot RL
  bridge) and GdUnit4 (for tests) — neither is installed here yet. Do not assume test or RL-bridge
  tooling exists; there is nothing to run yet.
- **Folders are mostly empty placeholders** (each holds only a `.gitkeep`): `player/`,
  `player/controllers/`, `player/attacks/`, `player/components/`, `enemies/`, `traps/`, `maps/`,
  `terrain/`, `tests/`. They lay out where code will go — see Architecture below — not what exists.
  `ui/` is the one exception — see below.

Because there's no code or test framework yet, don't invent process (e.g. "write a GdUnit4 test for
every change") that can't actually be followed at this stage. Once a C# project and test addon exist,
this section should be replaced with real workflow requirements, mirroring `battle_bots`'s
CLAUDE.md.

## Commands

Nothing builds or tests yet — there's no `.csproj`. Until then:

- Open in editor: `godot -e --path .`
- Run the project (once a main scene exists): `godot --path .`
- Godot 4.7.1 and .NET 10.0.302 are installed locally (`godot --version`, `dotnet --version`).

Once the first C# script creates the solution, expect `dotnet build` / `dotnet test` to work the way
they do in `battle_bots` (see its CLAUDE.md for the pattern: `GODOT_BIN` env var for
`[RequireGodotRuntime]` tests, `dotnet test <ProjectName>.csproj`) — but that tooling isn't set up in
this repo yet.

## Architecture

### Core Patterns (planned)

Planned to follow `battle_bots`'s Controller-Unit pattern, adapted to a single player character:
a `PlayerBase` is a passive body that executes commands each physics frame; a `ControllerBase`
supplies those commands. Initially a manual/human controller (keyboard input); later an
RL-driven controller replaces or supplements it for training, same relationship as
`battle_bots`'s `RandomController` → future RL controller.

Planned command flow: `ControllerBase.GetCommand()` → `PlayerBase._PhysicsProcess()` →
`DoAction*()` / movement.

### Key Systems (planned, folders currently empty)

- **`player/`** — `PlayerBase.cs` (planned): a `CharacterBody3D` handling movement, cooldown-based
  speed reduction, and health, analogous to `battle_bots`'s `UnitBase.cs`. Registered in the
  `Player` global group (`project.godot [global_group] Player=""`) so other systems (camera, UI,
  RL bridge) can find it without a scene-tree search.
- **`player/controllers/`** — `ControllerBase.cs` (planned): defines a `Command` struct (movement
  direction + action) supplied every physics frame, same contract shape as `battle_bots`'s
  `ControllerBase`. Manual controller now; RL controller later.
- **`player/attacks/`** — `ActionBase.cs` + concrete melee/ranged attack implementations
  (planned), analogous to `battle_bots`'s `ActionBase.cs` / `BasicMeleeAttack.cs`. Ranged attack
  will need ammo tracking, which `battle_bots` doesn't have.
- **`player/components/`** — `Health.cs` (planned), analogous to `battle_bots`'s component.
- **`enemies/`** — Booper (chase-and-attack) and Damn Bats (Brownian motion) behaviors (planned).
- **`traps/`** — spikes/lava (damage-on-contact) and pits (respawn-on-contact) (planned).
- **`maps/`** — obstacle-course layouts, including goal area and walls (planned).
- **`terrain/`** — shared terrain pieces (floor, obstacle geometry) (planned).
- **`ui/`** — `camera.gd` + `Camera.tscn` ported verbatim from `battle_bots`: a `Node3D` with an
  orthographic `Camera3D` child that free-pans via `Input.get_vector("camera_left", "camera_right",
  "camera_up", "camera_down")` (arrow keys, bound in `project.godot [input]`). This is battle_bots'
  RTS-style spectator camera — it is **not** tied to the player and does not follow it. For a
  single-player maze game you'll likely want a player-follow camera eventually; treat this as a
  placeholder/debug camera until that's built. HUD (e.g. time-limit countdown) is still planned,
  nothing exists for it yet.
- **`tests/`** — reserved; no test framework installed yet.

### Physics Layers

Set in `project.godot [layer_names]`:
- Layer 1: `world`
- Layer 2: `player`
- Layer 3: `enemy`
- Layer 4: `attack`
- Layer 5: `trap`

**3D physics engine is Jolt Physics** (`project.godot [physics] 3d/physics_engine="Jolt Physics"`),
not the default Godot Physics — `battle_bots` uses the default engine, so don't assume behavior
parity between the two projects for `CharacterBody3D`/`RigidBody3D` tuning, collision callbacks, or
other physics APIs; check Jolt's docs where they diverge.

### Scene Hierarchy

Not established yet — no `Main.tscn` or equivalent exists. Expect something analogous to
`battle_bots`'s `Main.tscn` → map scene (from `maps/`) containing terrain, camera/UI, the player
instance with its controller, enemy instances, and trap placements.

## RL Integration Status

No RL addon is installed. `battle_bots` uses the Godot RL Agents addon
(`addons/godot_rl_agents/`, providing `AIController3D`, sensors, and a Python-bridge `sync.gd`);
the same addon is the likely path here given the shared RL-training goal, but nothing has been
added to this repo yet. Installing it and wiring an `AIController3D`-based controller into
`player/controllers/` is future work, not current state.
