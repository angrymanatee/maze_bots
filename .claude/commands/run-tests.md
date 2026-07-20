---
model: claude-haiku-4-5-20251001
description: Run the GdUnit4 unit tests for this project. Use when the user asks to run tests, check tests, verify correctness, or confirm things are working.
---

Run the GdUnit4 unit tests for this project using a headless Godot instance.

```bash
export GODOT_BIN=/Applications/Godot_mono.app/Contents/MacOS/Godot
dotnet test MazeBots.csproj 2>&1
```

After running, report the results:
- **If all tests pass:** State the total number of tests that passed and the duration.
- **If any tests fail:** List each failing test by name, show the failure message and any assertion details, and summarize how many passed vs. failed.
