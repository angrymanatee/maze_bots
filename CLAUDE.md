# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

MazeBots is a single-player 3D obstacle-course game built in Godot 4.7 with C#, designed as a
reinforcement learning training environment. It's a sibling project to `battle_bots` (multi-unit
arena combat) and adapts that project's Controller-Unit pattern — start reading at
`player/Player.cs` and `player/controllers/ControllerBase.cs` to see how it works here. See
[`docs/design_doc.md`](docs/design_doc.md) for the full game design.

## Reference docs

This file stays short and doesn't describe what the code currently does — read the code for that,
it won't go stale the way a description would. What's here instead is things a code read alone
won't tell you:

- [`docs/claude/conventions.md`](docs/claude/conventions.md) — namespace rule, testing conventions.
- [`docs/claude/bug-history.md`](docs/claude/bug-history.md) — notable bugs found and fixed, and
  why the code ended up shaped the way it did. Read before "simplifying" something that looks
  redundant (e.g. `GetNodeOrNull` instead of cached fields in `Wall.cs`).
- [`docs/claude/status.md`](docs/claude/status.md) — one open question bridging the design doc and
  the current implementation.

## Commands

- Build: `dotnet build`
- Run headless: `godot-mono --headless --path . --quit-after <N>` (use the **Mono** build — plain
  `godot` has no C# loader and will error on every `.cs` script reference)
- Open in editor: `godot-mono -e --path .`
- Godot 4.7.1 (Mono build at `godot-mono`) and .NET 10.0.302 are installed locally.
- Run tests: `export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test
  MazeBots.csproj` (or the `/run-tests` slash command). `GODOT_BIN` is required for any test tagged
  `[RequireGodotRuntime]`.

**⚠️ This project is being edited concurrently from the Godot editor.** Files may change between
your reads — re-read before editing, and don't assume file state from earlier in a session is still
current for anything under `terrain/`, `maps/`, or `player/`.
