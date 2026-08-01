---
model: claude-haiku-4-5-20251001
description: Run the GdUnit4 integration tests for this project that require a headless Godot instance. Use when the user asks to run integration tests, Godot-runtime tests, or the full test suite.
---

Run the GdUnit4 tests tagged `[RequireGodotRuntime]` / `[TestCategory("Integration")]` using a
headless Godot instance. This is slower than `/run-tests` and requires `GODOT_BIN`.

```bash
export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot
dotnet test MazeBots.csproj --settings integration.runsettings 2>&1
```

After running, report the results:
- **If all tests pass:** State the total number of tests that passed and the duration.
- **If any tests fail:** List each failing test by name, show the failure message and any assertion details, and summarize how many passed vs. failed.
