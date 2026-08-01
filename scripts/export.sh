#!/usr/bin/env bash
# Headless export of macOS and Linux binaries for RL training.
#
# The macOS export's underlying Godot process reliably crashes with a SIGSEGV
# immediately after export finishes writing output (observed during development;
# looks like a MoltenVK/shader-cleanup issue in the editor's post-export shutdown
# path, not a broken export) — so success is checked by confirming the output
# artifact exists, not by the process's own exit code.
set -uo pipefail
cd "$(dirname "$0")/.."

mkdir -p build/macos build/linux

echo "Exporting macOS..."
godot-mono --headless --export-debug "macOS" build/macos/MazeBots.app
if [ ! -x build/macos/MazeBots.app/Contents/MacOS/MazeBots ]; then
  echo "macOS export failed: build/macos/MazeBots.app/Contents/MacOS/MazeBots not found" >&2
  exit 1
fi

echo "Exporting Linux..."
godot-mono --headless --export-debug "Linux" build/linux/MazeBots.x86_64
if [ ! -x build/linux/MazeBots.x86_64 ]; then
  echo "Linux export failed: build/linux/MazeBots.x86_64 not found" >&2
  exit 1
fi

echo "Both exports built successfully."
