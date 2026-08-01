# Exported Godot Binary for RL Training — Design

## Goal

Produce a standalone, headless-runnable Godot export of MazeBots so `godot_rl`'s `GodotEnv` can
launch and manage the game process itself (via `env_path`), instead of a human hand-starting
`godot-mono --headless --path .` in a second terminal. This is "Phase 2" of the RL-Godot work —
Phase 1 (the Sync node + Python interface check) is done; Phase 3 (RunPod) will ship the Linux
build produced here to a pod.

Out of scope:
- RunPod deployment itself (Phase 3) — this only produces the binary Phase 3 will later ship.
- macOS codesigning/notarization — unsigned local dev builds are fine.
- `n_parallel > 1` / multi-instance training — unlocked by `env_path` existing, but not exercised
  here.
- The Python-side `--env-path` CLI wiring — that's `rl_godot`'s own spec, in the MLProjects repo
  (`2026-07-31-rl-godot-env-path-design.md`).

## Constraint driving the design

`export_presets.cfg` doesn't exist yet in this repo, and none of its sibling Godot projects
(`battle_bots`, `skateboat`, `test_project`) have ever set one up either — there's no example to
copy in this environment. This file is normally created via the editor's **Project → Export...**
dialog; there is no reliable non-interactive way to originate a preset from scratch, only to run
an already-configured one headlessly (`godot-mono --headless --export-debug "<preset name>"
<output path>`). Hand-authoring it blind risks a subtly broken export (wrong export filter, wrong
Mono/.NET publish settings) with unhelpful failure modes.

**Decision:** the one manual step in this whole plan is creating the presets via the editor GUI
(add a macOS preset, add a Linux preset, save) — everything downstream is scripted. This is a
one-time step; re-exports afterward are fully headless.

## Architecture

- `export_presets.cfg` — created via editor GUI (manual step, see above), then committed to git
  normally (it's small, versioned config, not a binary artifact).
- Export templates matching this exact Godot build (`4.7.1.stable.mono`) must be installed under
  `~/Library/Application Support/Godot/export_templates/4.7.1.stable.mono/` before any export can
  run. Not currently installed on this machine. The build script checks for their presence and
  attempts to install them if missing (exact mechanism — direct download of the matching
  `Godot_v4.7.1-stable_mono_export_templates.tpz` release asset vs. any built-in Godot CLI
  installer flag — is an implementation-time decision, not fixed here).
- `scripts/export.sh` (new) — runs the two headless exports:
  ```bash
  godot-mono --headless --export-debug "macOS" build/macos/MazeBots.app
  godot-mono --headless --export-debug "Linux" build/linux/MazeBots.x86_64
  ```
  Godot's C#/Mono export pipeline runs its own `dotnet publish` internally as part of
  `--export-debug`, so this script does not need a separate `dotnet build` step first — every
  export is a fresh, self-contained build. (This incidentally closes the stale-DLL class of bug
  hit earlier in this project's history, where a manually-run `godot-mono --headless --path .`
  silently used an out-of-date compiled assembly.)
- `build/` — gitignored. Not committed; regenerated on demand by `scripts/export.sh`. Consumers
  (the Python side) point `env_path` at `build/macos/MazeBots` (no platform suffix — `godot_rl`
  appends `.app`/`.x86_64`/`.exe` itself based on the *host* platform it's running on).

## Testing

No GdUnit4 test applies here — this is a build/export pipeline, not application logic. Verification
is manual: run `scripts/export.sh`, confirm both binaries exist and the macOS one launches headless
standalone (`build/macos/MazeBots.app/Contents/MacOS/MazeBots --headless --quit-after 60` or
equivalent), matching the same "does it start and not immediately crash" bar used for the Phase 1
Sync-node manual verification. Full interface verification (does a Python client actually connect
and step it) happens in the MLProjects-side spec, once `--env-path` exists there.
