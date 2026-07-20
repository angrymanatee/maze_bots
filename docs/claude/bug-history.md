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
