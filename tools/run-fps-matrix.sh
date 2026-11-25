#!/bin/zsh
# Native full-screen investigation (plan 7). Runs the fps smoke test of two builds (Metal display link, the default
# since plan 7, and the plain present path: Builder.PerformBuildNoDisplayLink)
# under two display modes, full screen and windowed, in a fixed interleaved order, and writes one TSV line per
# launch to results/display/fps-matrix-<stamp>.tsv. Restores the original display mode on exit, even on failure.
# Needs the Mac unlocked and unused (full-screen launches take the screen): about 25 minutes.
# Usage: tools/run-fps-matrix.sh [modes...]   (default: 1710x1112 1280x832, point sizes of HiDPI modes)
#        SWEEP="1280x800 2560x1600 3420x2148" tools/run-fps-matrix.sh   (full screen at each render size)
# Since plan 7 a plain "full" run renders the game's own full-screen size (800 lines); native needs full-<WxH>.
set -u
root="$(cd "$(dirname "$0")/.." && pwd)"
dm="$root/tools/display-mode"
[ -x "$dm" ] || swiftc -O "$root/tools/display-mode.swift" -o "$dm" || exit 1
typeset -A app
app[plain]="$root/unity/Builds/LaisseLeLisse-NoDisplayLink.app"
app[link]="$root/unity/Builds/LaisseLeLisse.app"
for k in plain link; do [ -d "${app[$k]}" ] || { echo "missing ${app[$k]}"; exit 1; }; done
modes=("$@"); [ ${#modes[@]} -gt 0 ] || modes=(1710x1112 1280x832)
original=$("$dm" current | cut -d' ' -f1)
trap '"$dm" set "$original" >/dev/null; echo "display restored to $original"' EXIT
trap 'exit 130' INT TERM   # zsh resumes after a trapped INT: exit, and let the EXIT trap restore the display
defaults write io.github.w3cdotorg.laisse-le-lisse NSAppSleepDisabled -bool YES
log="$HOME/Library/Logs/Laisse-le lisse/Laisse-le lisse/Player.log"
stamp=$(date +%Y%m%d-%H%M)
mkdir -p "$root/results/display"
tsv="$root/results/display/fps-matrix-$stamp.tsv"
print -r -- $'n\ttime\tdisplay\tbuild\twindow\tavgFps\tonePercentLow\tp99ms\tres\treport' > "$tsv"
n=0
run() {   # build window
  local build=$1 window=$2 out
  out=$(mktemp -d)
  # Unity remembers the last size in its defaults: a windowed run would make the next full-screen run 1280x800
  # (2026-11-06, the whole first matrix). Forget it, so full screen means native.
  for k in "Screenmanager Resolution Height" "Screenmanager Resolution Width" "Screenmanager Resolution Use Native" "Screenmanager Fullscreen mode"; do
    defaults delete io.github.w3cdotorg.laisse-le-lisse "$k" 2>/dev/null
  done
  local wargs=(-screen-fullscreen 1)
  [ "$window" = windowed ] && wargs=(-screen-fullscreen 0 -screen-width 1280 -screen-height 800)
  if [[ "$window" = full-* ]]; then
    local size=${window#full-}
    wargs=(-screen-fullscreen 1 -screen-width "${size%x*}" -screen-height "${size#*x}")
  fi
  n=$((n + 1))
  local t=$(date +%H:%M:%S)
  timeout 180 caffeinate -dimsu open -n -W "${app[$build]}" --args -smoke fps -smokeOut "$out" "${wargs[@]}"
  if [ $? -eq 124 ]; then   # the app belongs to launchd, not to timeout's process group: it would keep the screen
    pkill -x "Laisse-le lisse"
    while pgrep -x "Laisse-le lisse" >/dev/null; do sleep 1; done
  fi
  local rep=$(cat "$out"/smoke-fps*.txt(N) 2>/dev/null | head -1)
  local surf=$(print -r -- "$rep" | grep -o ' res=[0-9x]*' | cut -d= -f2)   # what the app rendered (Player.log's surface line is the startup one)
  local fps=$(print -r -- "$rep" | grep -o 'avgFps=[0-9.]*' | cut -d= -f2)
  local low=$(print -r -- "$rep" | grep -o 'onePercentLow=[0-9.]*' | cut -d= -f2)
  local p99=$(print -r -- "$rep" | grep -o 'p99ms=[0-9.]*' | cut -d= -f2)
  print -r -- "$n	$t	$cur	$build	$window	${fps:-?}	${low:-?}	${p99:-?}	${surf:-?}	${rep:-no report}" >> "$tsv"
  print -r -- "$n $t $cur $build $window fps=${fps:-?} low=${low:-?} p99=${p99:-?} surface=${surf:-?}"
  rm -rf "$out"
  sleep 3
}
if [ -n "${SWEEP:-}" ]; then
  # SWEEP="1280x800 1920x1200 ...": full screen at each render size, both builds, in the current display mode.
  cur=$original
  for size in ${=SWEEP}; do run link "full-$size"; run plain "full-$size"; done
  run link full; run plain full
  echo "results: $tsv"; exit 0
fi
for mode in "${modes[@]}"; do
  "$dm" set "$mode" || continue
  cur=$mode
  sleep 5
  # Full screen right after the mode change, alternating builds; then windowed; then full screen again,
  # to see whether a windowed session tips the following launches (spike, 2026-11-05).
  for i in 1 2 3; do run plain full; run link full; done
  run plain windowed; run link windowed
  run plain full; run link full
done
echo "results: $tsv"
