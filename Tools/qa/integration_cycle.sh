#!/usr/bin/env bash
# THE HOLLOW BELOW - integration cycle (Owner: qa-integration, Session 6)
#
# Builds a throw-away integration candidate = <base> + every remote agent/* branch merged in order,
# in a separate git worktree (no branch is changed or pushed), then runs:
#   - merge conflict detection per branch (a conflicting branch is skipped and reported)
#   - Tools/qa/qa_integration_check.py
#   - Python QA tooling tests
#   - every .NET test project under Tools/DotNetHarness (and Tools/*Tests* legacy locations)
# Output: Markdown summary on stdout and in $OUT_DIR/integration_cycle.md
#
# Usage: Tools/qa/integration_cycle.sh [base-ref] [out-dir]
#   base-ref default: origin/agent/qa-integration (falls back to origin/main)
set -uo pipefail

REPO_ROOT=$(git rev-parse --show-toplevel)
cd "$REPO_ROOT"
git fetch -q --prune origin '+refs/heads/*:refs/remotes/origin/*'
BASE=${1:-origin/agent/qa-integration}
git rev-parse -q --verify "$BASE" >/dev/null || BASE=origin/main
OUT_DIR=${2:-"${TMPDIR:-/tmp}/thb-integration-$(date +%Y%m%d-%H%M%S)"}
mkdir -p "$OUT_DIR"
WT="$OUT_DIR/worktree"
REPORT="$OUT_DIR/integration_cycle.md"

cleanup() { git worktree remove --force "$WT" >/dev/null 2>&1 || true; }
trap cleanup EXIT

git worktree add -q --detach "$WT" "$BASE"
cd "$WT"
GIT_ID=(-c user.name="QA Integration" -c user.email="qa-integration@localhost")

{
  echo "# Integration cycle $(date -u +%Y-%m-%dT%H:%MZ)"
  echo
  echo "Base: \`$BASE\` @ $(git rev-parse --short HEAD)"
  echo
  echo "## Branch merges"
  echo
  echo "| Branch | Head | Result |"
  echo "|---|---|---|"
} > "$REPORT"

base_name=${BASE#origin/}
mapfile -t branches < <(git for-each-ref --format='%(refname:short)' 'refs/remotes/origin/agent/*' | grep -v "^origin/${base_name}$" | sort)
merged=0
for br in "${branches[@]}"; do
  head=$(git rev-parse --short "$br")
  if git merge-base --is-ancestor "$br" HEAD; then
    echo "| \`$br\` | $head | already contained |" >> "$REPORT"
    continue
  fi
  if git "${GIT_ID[@]}" merge -q --no-edit "$br" >"$OUT_DIR/merge.log" 2>&1; then
    echo "| \`$br\` | $head | merged |" >> "$REPORT"
    merged=$((merged + 1))
  else
    files=$(git diff --name-only --diff-filter=U | tr '\n' ' ')
    git merge --abort >/dev/null 2>&1 || git reset -q --hard
    echo "| \`$br\` | $head | **CONFLICT** (skipped): ${files:-see log} |" >> "$REPORT"
  fi
done

status=0
run_step() {  # name, command...
  local name=$1; shift
  local log="$OUT_DIR/$(echo "$name" | tr ' /' '__').log"
  if "$@" >"$log" 2>&1; then
    echo "| $name | pass |" >> "$REPORT"
  else
    echo "| $name | **FAIL** (exit $?) – \`$log\` |" >> "$REPORT"
    status=1
  fi
}

{
  echo
  echo "## Checks on the candidate"
  echo
  echo "| Step | Result |"
  echo "|---|---|"
} >> "$REPORT"

run_step "integration check" python3 Tools/qa/qa_integration_check.py --root . --markdown "$OUT_DIR/integration_check.md" --json "$OUT_DIR/integration_check.json"
run_step "qa tooling tests" python3 -m unittest discover -s Tools/qa/tests
if command -v dotnet >/dev/null 2>&1; then
  mapfile -t projects < <(find Tools -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' -print0 \
                          | xargs -0 -r grep -l 'Microsoft.NET.Test.Sdk' | sort)
  for p in "${projects[@]}"; do
    step="dotnet test $(dirname "$p")"
    run_step "$step" dotnet test "$p" --nologo
    log="$OUT_DIR/$(echo "$step" | tr ' /' '__').log"
    summary=$(grep -hoE "(Passed|Failed)!.*Total: *[0-9]+" "$log" | tr -s ' ' | head -n1)
    detected=$(grep -hoE "QA harness: [^(]*" "$log" | sed 's/ *$//' | paste -sd ';' -)
    [ -n "$summary$detected" ] && sed -i '$ s/ |$/ – '"${summary//\//-}${detected:+; ${detected//\//-}}"' |/' "$REPORT"
  done
  [ ${#projects[@]} -eq 0 ] && echo "| dotnet tests | none found |" >> "$REPORT"
else
  echo "| dotnet tests | **NOT RUN** – dotnet SDK missing |" >> "$REPORT"
fi
echo "| Unity compile / EditMode / PlayMode | **NOT RUN** – no Unity editor in this environment |" >> "$REPORT"

if [ -f "$OUT_DIR/integration_check.md" ]; then
  { echo; echo "## Integration check details"; echo; sed '1d' "$OUT_DIR/integration_check.md"; } >> "$REPORT"
fi
cat "$REPORT"
echo
echo "Report: $REPORT"
exit $status
