# Exported Godot Binary — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development
> (recommended) or superpowers:executing-plans to implement this plan task-by-task.

**Goal:** A gitignored `build/` directory containing headless-runnable macOS and Linux exports of
MazeBots, produced by a scripted, repeatable build step.

Full design rationale: `docs/superpowers/specs/2026-07-31-godot-export-binary-design.md`.

## Global Constraints

- No GdUnit4 test coverage applies (build/export pipeline, not application logic) — verification
  throughout is manual, matching the design spec's testing section.
- `export_presets.cfg` is small versioned config, not a binary artifact — commit it normally.
  `build/` (the actual exported binaries) is gitignored.

---

### Task 0: Create export presets (MANUAL — requires the Godot editor)

**This step cannot be scripted** — see the design spec's "Constraint driving the design" section.
Must be done once, by hand, before any later task can be verified.

- [ ] In the already-open Godot Mono editor: **Project → Export...**
- [ ] **Add... → macOS.** Set Export Path to `build/macos/MazeBots.app` (relative to project
      root). Ensure "Runnable" is checked.
- [ ] **Add... → Linux.** Set Export Path to `build/linux/MazeBots.x86_64`. Ensure "Runnable" is
      checked.
- [ ] Leave other per-preset options at their defaults for a first pass — Godot's C#/.NET export
      pipeline handles the `dotnet publish` step automatically for standard desktop targets.
      Revisit specific options only if Task 3's export attempt actually fails.
- [ ] Click **Save** (or close the dialog — Godot writes `export_presets.cfg` to the project root
      immediately on preset creation/edit).
- [ ] Confirm `export_presets.cfg` now exists at the project root, then commit it:
  ```bash
  git add export_presets.cfg
  git commit -m "Add macOS and Linux export presets"
  ```

---

### Task 1: Install matching export templates

**Files:**
- No repo files — this installs into `~/Library/Application Support/Godot/export_templates/`.

- [ ] **Step 1: Check what's already installed**
  ```bash
  ls ~/Library/Application\ Support/Godot/export_templates/
  ```
  Confirmed empty/missing as of this plan's design phase — expect to need a fresh install.

- [ ] **Step 2: Determine the exact required directory name**
  Godot names its per-version template directory `<version>.<status>.mono` for Mono builds (e.g.
  `4.7.1.stable.mono`) — confirm the exact expected name by checking what the editor itself
  reports missing (Project → Export → any preset will show a "template not found" warning
  naming the exact expected path), rather than assuming.

- [ ] **Step 3: Download and install**
  Fetch the mono export templates release asset matching this exact build
  (`godot-mono --version` → `4.7.1.stable.mono.official.a13da4feb`, so the stable tag is
  `4.7.1-stable`):
  ```bash
  curl -L -o /tmp/godot_export_templates.tpz \
    https://github.com/godotengine/godot/releases/download/4.7.1-stable/Godot_v4.7.1-stable_mono_export_templates.tpz
  ```
  Unzip into the directory name determined in Step 2 (a `.tpz` is a zip archive with a
  `templates/` top-level folder — its contents go *inside* the version-named directory, not the
  `templates/` folder itself):
  ```bash
  mkdir -p ~/Library/Application\ Support/Godot/export_templates/<version-dir>
  unzip /tmp/godot_export_templates.tpz -d /tmp/godot_templates_extracted
  cp -r /tmp/godot_templates_extracted/templates/* ~/Library/Application\ Support/Godot/export_templates/<version-dir>/
  ```
  If this URL 404s or the directory-naming guess is wrong, treat it as a "run it and see" step per
  this project's usual plan style — inspect the actual error/warning text and adjust rather than
  guessing further blind.

- [ ] **Step 4: Verify**
  Re-open Export dialog (or re-run a headless export attempt in Task 3) and confirm the
  "template not found" warning is gone.

---

### Task 2: `scripts/export.sh`

**Files:**
- Create: `scripts/export.sh`

**Interfaces:**
- Produces: an executable script that runs both headless exports.

- [ ] **Step 1: Write the script**
  ```bash
  #!/usr/bin/env bash
  set -euo pipefail
  cd "$(dirname "$0")/.."

  mkdir -p build/macos build/linux
  godot-mono --headless --export-debug "macOS" build/macos/MazeBots.app
  godot-mono --headless --export-debug "Linux" build/linux/MazeBots.x86_64
  ```
  (Preset names above must match exactly what was typed into the "Preset Name" field in Task 0 —
  Godot defaults to the platform name, e.g. "macOS"/"Linux", but confirm against the actual
  `export_presets.cfg` `name=` fields before treating this as final.)

- [ ] **Step 2: Make executable and run**
  ```bash
  chmod +x scripts/export.sh
  ./scripts/export.sh
  ```
  Expected: both exports complete without error; `build/macos/MazeBots.app` and
  `build/linux/MazeBots.x86_64` exist.

- [ ] **Step 3: Commit**
  ```bash
  git add scripts/export.sh
  git commit -m "Add scripted headless export for macOS and Linux"
  ```

---

### Task 3: Gitignore `build/` and verify the macOS export runs standalone

**Files:**
- Modify: `.gitignore`

- [ ] **Step 1: Add to `.gitignore`**
  ```
  /build/
  ```

- [ ] **Step 2: Verify the macOS export actually runs headless on its own**
  ```bash
  build/macos/MazeBots.app/Contents/MacOS/MazeBots --headless --quit-after 60
  ```
  Expected: same bar as the Phase 1 Sync-node manual verification — it starts, doesn't immediately
  crash, and (since no `EnableRlSync`-flagged scene is the default main scene unless the export's
  main scene is set to one) simply runs and exits after 60 frames without error.

- [ ] **Step 3: Commit**
  ```bash
  git add .gitignore
  git commit -m "Gitignore build/ export output"
  ```
