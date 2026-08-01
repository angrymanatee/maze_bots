---
model: claude-haiku-4-5-20251001
description: Run the plain C# GdUnit4 unit tests for this project (fast, no Godot runtime). Use when the user asks to run tests, check tests, verify correctness, or confirm things are working. For tests that need a headless Godot instance, use /run-integration-tests instead.
---

Run the GdUnit4 unit tests that don't require the Godot runtime (excludes tests tagged
`[TestCategory("Integration")]`, via the checked-in `.runsettings`).

```bash
dotnet test MazeBots.csproj 2>&1
```

After running, report the results:
- **If all tests pass:** State the total number of tests that passed and the duration.
- **If any tests fail:** List each failing test by name, show the failure message and any assertion details, and summarize how many passed vs. failed.
