#!/usr/bin/env bash
# Play the runner against a scripted defender, on a new set of layouts each time.
#
# Usage: scripts/play_chase.sh [chaser|guard]
set -euo pipefail
cd "$(dirname "$0")/.."

defender="${1:-chaser}"
case "$defender" in
  chaser | guard) ;;
  *)
    echo "Usage: $0 [chaser|guard]" >&2
    exit 1
    ;;
esac

cat <<TEXT
Reach the goal within 30 s. You have 8 shots; a killed defender is back after 3 s.
  W A S D            move
  I J K L            aim
  E or right-click   shoot
TEXT

dotnet build MazeBots.csproj --nologo --verbosity quiet
exec godot-mono --path . --env_seed="$RANDOM" -- \
  --map=Chase --runner=manual --defender="$defender" \
  --layout-config=res://configs/layout_Chase.cfg
