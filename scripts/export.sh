#!/usr/bin/env bash
# Headless export of macOS and Linux binaries for RL training.
#
# The macOS export's underlying Godot process reliably crashes with a SIGSEGV
# immediately after export finishes writing output (observed during development;
# looks like a MoltenVK/shader-cleanup issue in the editor's post-export shutdown
# path, not a broken export) — so success is checked by confirming the output
# artifact exists, not by the process's own exit code.
#
# Usage: scripts/export.sh [debug|release]  (default: debug)
# Release builds run faster (Release-config C# assemblies, no script-debugging
# bridge) but skip debug-only diagnostics, so debug remains the default.
set -uo pipefail
cd "$(dirname "$0")/.."

build_type="${1:-debug}"
case "$build_type" in
  debug) export_flag="--export-debug" ;;
  release) export_flag="--export-release" ;;
  *)
    echo "Usage: $0 [debug|release]" >&2
    exit 1
    ;;
esac

mkdir -p build/macos build/linux

echo "Exporting macOS ($build_type)..."
godot-mono --headless "$export_flag" "macOS" build/macos/MazeBots.app
if [ ! -x build/macos/MazeBots.app/Contents/MacOS/MazeBots ]; then
  echo "macOS export failed: build/macos/MazeBots.app/Contents/MacOS/MazeBots not found" >&2
  exit 1
fi

echo "Exporting Linux ($build_type)..."
godot-mono --headless "$export_flag" "Linux" build/linux/MazeBots.x86_64
if [ ! -x build/linux/MazeBots.x86_64 ]; then
  echo "Linux export failed: build/linux/MazeBots.x86_64 not found" >&2
  exit 1
fi

echo "Both exports built successfully."
