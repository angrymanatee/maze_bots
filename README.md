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

1. Clone the repo and open the project in Godot (use the **Mono** build/binary — this project uses C# scripts, and the non-Mono `godot` binary can't load them).
2. `dotnet restore` if needed — `MazeBots.csproj`/`MazeBots.sln` already exist.

## Running the Project

`project.godot`'s main scene is `Main.tscn`, which wraps `game/GoalReachGame.tscn` — the round controller, which adds the goal, player spawn point, countdown timer, and HUD around `terrain/Simple.tscn`, a small test arena (floor, four walls) that's terrain-only. Open the project in the Godot Mono editor and press **F5**, or from the terminal:

```bash
godot-mono --path .
```

The player is controlled with **WASD** to move, **left mouse button** for a melee attack, and **right mouse button** for a (ammo-limited) ranged attack — see [`player/controllers/ManualController.cs`](player/controllers/ManualController.cs). Movement is relative to the spectator camera's view (e.g. **A** moves toward camera-left), not world-space axes. Controllers are swappable: attach a different `ControllerBase`-derived scene as the player's `Controller` child (e.g. a future RL-driven controller) in place of `ManualController`.

Note the project uses **Jolt Physics** for 3D physics (`project.godot` → `[physics] 3d/physics_engine="Jolt Physics"`) instead of the default Godot Physics engine.

The floor and walls in `terrain/components/` are `StaticBody3D`, so the player collides with them as expected.

A free-pan spectator camera (`ui/Camera.tscn`, ported from `battle_bots`) is wired up, controlled with the arrow keys (`camera_up`/`camera_down`/`camera_left`/`camera_right` in `project.godot`). It isn't tied to the player yet — it's a placeholder until a follow-camera exists.

## Testing

Tests use [GdUnit4](https://github.com/MikeSchulze/gdUnit4Net) and live in `tests/`. The test runner requires the `GODOT_BIN` environment variable to point to the Godot binary so it can boot a headless instance for tests that use Godot nodes.

**Run all tests:**

```bash
export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot
dotnet test MazeBots.csproj
```

> If you installed Godot via Homebrew, the binary is at `/Applications/Godot_mono.app/Contents/MacOS/Godot`.

See existing files in `tests/` for examples of how tests are structured.
