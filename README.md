# Maze Bots

A single-player 3D obstacle-course game built in Godot 4.7 with C#, designed as a reinforcement learning training environment. An AI agent will eventually learn to navigate the player character through traps and simple enemies to reach a goal within a time limit.

## Concept

PvE, single-agent for now (see [`docs/design_doc.md`](docs/design_doc.md) for the full design). The
player moves through an obstacle course, has a melee attack (on cooldown) and a ranged attack (on
cooldown, limited ammo), and must reach a goal area within a time limit while avoiding:

- **Enemies** — Booper (walks straight at the player and attacks) and Damn Bats (moves via Brownian
  motion).
- **Traps & terrain** — walls (impassable), spikes/lava (damage on contact), and pits (player falls
  in and respawns at a designated location).

## Installation

### Prerequisites

- [Godot 4.7 Mono](https://godotengine.org/download/) (with C# support) — via Homebrew: `brew install --cask godot-mono`
- [.NET SDK](https://dotnet.microsoft.com/download)

### Setup

1. Clone the repo and open the project in Godot.
2. No C# solution exists yet. The first time you add a C# script, Godot will generate `MazeBots.csproj`/`MazeBots.sln` for you (or trigger it manually via **Project → Tools → C# → Create C# solution**).

## Running the Project

This is early-stage scaffolding — there is no main scene yet, so the project isn't runnable as a game. Once a main scene exists, it will be openable from the Godot editor (press **F5**) or via the Godot CLI, e.g.:

```bash
godot-mono --path . <MainScene>.tscn
```

Note the project uses **Jolt Physics** for 3D physics (`project.godot` → `[physics] 3d/physics_engine="Jolt Physics"`) instead of the default Godot Physics engine.

A free-pan spectator camera (`ui/Camera.tscn`, ported from `battle_bots`) is already wired up, controlled with the arrow keys (`camera_up`/`camera_down`/`camera_left`/`camera_right` in `project.godot`). It isn't tied to the player yet — it's a placeholder until a follow-camera exists.

## Testing

No test framework is set up yet. This is a roadmap item — battle_bots (the sibling project this repo mirrors) uses [GdUnit4](https://github.com/MikeSchulze/gdUnit4Net) for C# tests; the same approach is likely once there's code worth testing.
