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
