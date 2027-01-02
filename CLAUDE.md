# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

MazeBots is a single-player 3D obstacle-course game built in Godot 4.8 with C#, designed as a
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
- Play the runner-vs-defender chase: `scripts/play_chase.sh [chaser|guard]`. Balance numbers are in
  `configs/chase.cfg`.
- Play generated Crypt levels: `scripts/play_crypt.sh [level-seed]`. Balance numbers and generator
  limits are in `configs/crypt.cfg`.
- Play a batch of Crypt levels headless: `-- --map=Crypt --crypt-jobs=<path> --crypt-results=<path>`,
  normally launched by `rl_godot/crypt_batch.py` in ml_projects. `crypt/CryptJob.cs` and
  `crypt/CryptBatch.cs` define the two file formats, and that client has to match them.
- Godot 4.8 (Mono build at `godot-mono`) and .NET 10.0.302 are installed locally.
- Run tests: `dotnet test MazeBots.csproj` (or the `/run-tests` slash command). This runs only the
  plain C# unit tests, fast and without needing Godot. Tests that touch a `GodotObject`-derived type
  are tagged `[RequireGodotRuntime]` + `[TestCategory("Integration")]` and are excluded by default
  (via the checked-in `.runsettings`); run them explicitly with `export
  GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot && dotnet test MazeBots.csproj
  --settings integration.runsettings` (or the `/run-integration-tests` slash command).
- Run the unit test suite before considering any code change done. Only run the integration
  (Godot-runtime) suite when the user explicitly asks for it.

**⚠️ This project is being edited concurrently from the Godot editor.** Files may change between
your reads — re-read before editing, and don't assume file state from earlier in a session is still
current for anything under `terrain/`, `maps/`, or `player/`.
