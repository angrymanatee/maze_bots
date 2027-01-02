#!/usr/bin/env bash
# Play generated Crypt levels, a new one after each win or loss.
#
# Usage: scripts/play_crypt.sh [level-seed]
#   With a seed, as printed for every level, plays that level over and over.
set -euo pipefail
cd "$(dirname "$0")/.."

level=()
if [ $# -gt 0 ]; then
  level=("--layout-seed=$1")
fi

cat <<TEXT
Kill the purple elite, then reach the ring in its room. You have 3 minutes.
Green balls heal you. Enemies only move while you are in their room.
  W A S D            move
  I J K L            aim
  E or right-click   shoot
TEXT

dotnet build MazeBots.csproj --nologo --verbosity quiet
exec godot-mono --path . --env_seed="$RANDOM" -- --map=Crypt --hero=manual ${level[@]+"${level[@]}"}
