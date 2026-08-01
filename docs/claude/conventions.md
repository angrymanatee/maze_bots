# Conventions

## Namespace

All first-party C# code lives in the `MazeBots` namespace (file-scoped `namespace MazeBots;`, one
line after the `using`s). This isn't cosmetic: the `Action` enum (`ControllerBase.cs`) collides by
name with `System.Action`, and `terrain/Goal.cs` has `using System;` — without the namespace, an
unqualified `Action` reference there would be ambiguous. Same-namespace types win over
`using`-imported ones in C# lookup, so this also forecloses the collision. Vendored code under
`addons/` is exempt — don't namespace third-party sources.

## Testing

New gameplay logic should get a GdUnit4 test in `tests/` alongside it. No `[RequireGodotRuntime]`
for tests of plain C# types (e.g. the `Command` struct); add it for anything touching a
`GodotObject`-derived type (most of this codebase).

Any test tagged `[RequireGodotRuntime]` also gets `[TestCategory("Integration")]` right below it.
`dotnet test MazeBots.csproj` (the default/CI command) excludes `Integration`-tagged tests via the
checked-in `.runsettings`, so it runs fast and doesn't need a Godot binary. Run the Godot-runtime
tests explicitly with `--settings integration.runsettings` (needs `GODOT_BIN` set) — passing
`--settings` on the command line replaces the project's default runsettings rather than merging
with it, which is what makes this override work.
