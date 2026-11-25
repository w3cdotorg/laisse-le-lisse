#!/bin/zsh
# Run the EditMode test suite through the Editor that has the project open.
# Usage: tools/run-tests.sh [name-filter]
# Prints the summary line and exits 0 on all-pass, 1 otherwise.
# LLL_TEST_TIMEOUT (seconds, default 900): the whole suite takes 4 minutes with someone at the screen and
# 15 or more when the screen is locked (the Editor is throttled): give it 2400 then.
set -e
export PATH="$HOME/.unity/bin:$PATH"
proj="$(cd "$(dirname "$0")/.." && pwd)/unity"
limit="${LLL_TEST_TIMEOUT:-900}"
out="${TMPDIR:-/tmp}/lll-tests-$$.json"
if [ -n "$1" ]; then
  unity command "test run" --project-path "$proj" --format json --no-banner --timeout "$limit" -- --mode editor --filter "$1" > "$out" 2>&1 || true
else
  unity command "test run" --project-path "$proj" --format json --no-banner --timeout "$limit" -- --mode editor > "$out" 2>&1 || true
fi
python3 - "$out" <<'PY'
import sys, json
raw = open(sys.argv[1]).read()
try:
    d = json.loads(raw)
except Exception:
    print(raw[:1500]); sys.exit(1)
r = (d.get("data") or {}).get("result") or {}
if not r and "Summary" in d: r = d   # the CLI's newer shape (2026-11-23): the result at the top level
s = r.get("Summary") or {}
if not d.get("success") or not s:
    print(json.dumps(d.get("errors") or r, indent=1)[:1500]); sys.exit(1)
print(f"EditMode: {s.get('Passed')}/{s.get('Total')} passed, {s.get('Failed')} failed, {s.get('Skipped')} skipped, {r.get('Duration')}s")
for t in r.get("Results") or []:
    if isinstance(t, dict) and (t.get("Status") or t.get("Result") or "").lower() not in ("passed", ""):
        print("  FAIL", t.get("FullName") or t.get("Name") or t.get("name"), "-", (t.get("Message") or t.get("message") or "")[:300])
sys.exit(0 if s.get("Failed") == 0 and s.get("Total", 0) > 0 else 1)
PY
