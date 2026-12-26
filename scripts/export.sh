#!/usr/bin/env bash
# Headless export of the macOS and/or Linux binaries for RL training.
#
# The macOS export's underlying Godot process reliably crashes with a SIGSEGV
# immediately after export finishes writing output (observed during development;
# looks like a MoltenVK/shader-cleanup issue in the editor's post-export shutdown
# path, not a broken export) — so success is checked by confirming the output
# artifact exists, not by the process's own exit code.
#
# Usage: scripts/export.sh [debug|release] [macos|linux|all]
#   build type defaults to debug; target defaults to this machine's platform.
# Release builds run faster (Release-config C# assemblies, no script-debugging
# bridge) but skip debug-only diagnostics, so debug remains the default.
#
# Cross-exporting is still supported (`scripts/export.sh debug linux` on a Mac)
# because the RunPod flow builds the Linux binary locally and rsyncs it to a pod.
set -uo pipefail
cd "$(dirname "$0")/.."

build_type="${1:-debug}"
case "$build_type" in
  debug) export_flag="--export-debug" ;;
  release) export_flag="--export-release" ;;
  *)
    echo "Usage: $0 [debug|release] [macos|linux|all]" >&2
    exit 1
    ;;
esac

case "$(uname -s)" in
  Darwin) host_target="macos" ;;
  Linux) host_target="linux" ;;
  *)
    echo "Unsupported host platform: $(uname -s) — pass a target explicitly" >&2
    exit 1
    ;;
esac

target="${2:-$host_target}"
case "$target" in
  macos | linux | all) ;;
  *)
    echo "Usage: $0 [debug|release] [macos|linux|all]" >&2
    exit 1
    ;;
esac

export_macos() {
  mkdir -p build/macos
  # Written by MLProjects after an export; a stale one would describe the wrong binary.
  rm -f build/macos/build_info.json
  echo "Exporting macOS ($build_type)..."
  godot-mono --headless "$export_flag" "macOS" build/macos/MazeBots.app
  if [ ! -x build/macos/MazeBots.app/Contents/MacOS/MazeBots ]; then
    echo "macOS export failed: build/macos/MazeBots.app/Contents/MacOS/MazeBots not found" >&2
    exit 1
  fi
}

export_linux() {
  mkdir -p build/linux
  rm -f build/linux/build_info.json
  echo "Exporting Linux ($build_type)..."
  godot-mono --headless "$export_flag" "Linux" build/linux/MazeBots.x86_64
  if [ ! -x build/linux/MazeBots.x86_64 ]; then
    echo "Linux export failed: build/linux/MazeBots.x86_64 not found" >&2
    exit 1
  fi
}

case "$target" in
  macos) export_macos ;;
  linux) export_linux ;;
  all)
    export_macos
    export_linux
    ;;
esac

echo "Export complete ($target, $build_type)."
