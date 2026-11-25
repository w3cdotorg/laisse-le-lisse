#!/bin/zsh
# Capture the Game view of the open Editor to Screenshots/<name> (1920x1080). Usage: tools/cap.sh name.png
export PATH="$HOME/.unity/bin:$PATH"
proj="$(cd "$(dirname "$0")/.." && pwd)/unity"
unity command "capture game_view" --project-path "$proj" --format json --no-banner --timeout 120 -- --source screen --output-path "Screenshots/$1" --width 1920 --height 1080 2>/dev/null | grep -o '"success": *[a-z]*' | head -n 1
