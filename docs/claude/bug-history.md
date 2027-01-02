# Bug History

Notes on non-obvious bugs found and fixed during development. Read this before "simplifying" code
that looks redundant or overly defensive — it's often that way on purpose.

## `Wall.cs`: `Size`-setter null-ref (two separate bugs)

1. **Deserialization order.** The original code cached `_collision`/`_mesh` in `_Ready()` and
   touched them directly in the `Size` setter. Godot applies a serialized `Size` value during scene
   deserialization, before `_Ready()` runs — so the setter threw on load. The original `_Ready()`
   also overwrote `_size` with a hardcoded default, silently discarding whatever `Size` was set via
   the scene file.
2. **C# hot-reload.** A first fix guarded the setter with `IsNodeReady()`. That fixed (1) but not a
   second case: on a C# hot-reload (script assembly rebuilt while the editor has the scene open),
   Godot recreates the script instance and restores `Size` on an already-ready node *without*
   calling `_Ready()` again — so `IsNodeReady()` returns `true` while the cached fields on the new
   instance are still null.

**Final fix:** don't cache node references at all. `ApplySize()` resolves
`CollisionShape3D`/`MeshInstance3D` via `GetNodeOrNull` on every call and no-ops if either is
missing — correct regardless of *why* they're not resolvable yet. See `WallTests.cs` for the
regression test.

## `Health.cs`: two bugs fixed during the `battle_bots` port

- `Hit()` used to add the damage amount to `CurrentHealth` instead of subtracting — healed on hit.
  Now subtracts.
- The low-health color band reused the same green as the high-health band instead of red. Now red.

## `Player`/`Goal` collision layer

`Goal`'s `Area3D` has `collision_mask=2` (the `player` layer) so it can detect the player entering
it. `Player.tscn` didn't originally set `collision_layer` at all (default layer 1, `world`), so
`Goal` would never have detected it. Fixed by setting `Player`'s `collision_layer=2` explicitly.

## `GoalReachGame`/`GameRunnerBase`: double `Reset()` and an unbounded `Players` list

Found while adding test coverage for the "reset game on win" feature (`MapBase`/`IResettable`).

1. **Double `Reset()` on startup.** `GameRunnerBase._Ready()` calls the virtual `Reset()`,
   which (via virtual dispatch) already runs `GoalReachGame.Reset()`. `GoalReachGame._Ready()`
   then called `Reset()` again explicitly. Since `SpawnMarker`'s spawned player keeps the scene
   node name `"Player"` and `ClearPlayer()`'s `QueueFree()` doesn't remove it from the tree until
   end of frame, the second `Reset()`'s new player got auto-renamed by Godot to avoid the
   collision -- so `GetNode<Player>("Player")` returned the *stale, already-freed* first
   player, not the live one. Fixed by dropping the redundant explicit call; `base._Ready()`
   already resets the (dynamically-dispatched) subclass once.
2. **`Players` never cleared.** `GameRunnerBase.Reset()` appended to `Players` without
   clearing it first, so every legitimate round-reset (not just the startup double-call above)
   accumulated players across rounds. `GoalReachGame.aliveCount` is derived from
   `Players.Count`, so after one automatic reset it counted the dead round-1 player alongside
   the live round-2 player -- a second round's death no longer brought `aliveCount` to zero, and
   the round silently never ended. Fixed with `Players.Clear()` at the top of `Reset()`. See
   `GoalReachGameTests.PlayerDeath_InTheRoundAfterAnAutomaticReset_StillEndsTheRound` for the
   regression test -- it only fails if `Reset()` is exercised twice, so a test against a single
   round wouldn't have caught it.

## `Goal.tscn`: `body_entered` connection pointed at the wrong method name

The scene's `[connection signal="body_entered" ... method="_on_body_entered"]` referenced
`_on_body_entered` (the Godot editor's default GDScript-style stub name), but the actual C# handler
is `Goal.cs`'s `OnBodyEntered`. Godot resolves scene-file connections by exact method name with no
snake_case-to-PascalCase normalization for C#, so the connection silently never invoked the handler
— `Winner` could never fire from real gameplay, only if emitted directly in code. Constructing
`new Goal()` in a test doesn't catch this because it bypasses the scene's `[connection]` line
entirely; the regression test in `GoalTests.cs` instantiates `Goal.tscn` itself and emits
`body_entered` to exercise the actual wiring. Fixed by correcting the connection's `method=` to
`OnBodyEntered`.

## The same Crypt run gave different results each time (three separate causes)

Playing 120 seeded runs twice gave a handful of different outcomes. All three parts below are
needed, and removing any one brings mismatches back.

1. **A counter that outlived the run.** Controllers persist while players are recreated, and the
   scripted hero strafed by its total decision count. It now counts from the start of each run.
2. **Physics threads.** With several enemies in contact, Jolt's worker threads finish in a varying
   order, so the same process launched twice could differ. `project.godot` sets
   `threading/worker_pool/max_threads=1`. That also made batches faster, since each process had been
   competing with the others for every core. Chase results are identical with and without it.
3. **Physics history.** Contacts are also resolved in an order that depends on what the world
   simulated earlier, so a run differed by what was played before it. `Crypt` gives every batch run
   a new `World3D`.
