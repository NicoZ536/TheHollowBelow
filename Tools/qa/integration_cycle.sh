#!/usr/bin/env bash
# THE HOLLOW BELOW - integration cycle (Owner: qa-integration, Session 6; task Q-07, issue #71)
#
# Runs exactly the CI checks of .github/workflows/repo-checks.yml (+ QA extras) in throw-away worktrees.
# Nothing is merged into, committed to or pushed to any real branch.
#
#   Phase 1 - per agent/* branch, as CI checks its pull request (GitHub tests the PR merge commit = base + branch):
#       unity_meta.py check | check_repo.py asmdefs | check_repo.py layout |
#       check_repo.py ownership <branch> <base> | run_harnesses.py
#   Phase 2 - integration candidate = <base> + every agent/* branch merged in order:
#       merge conflicts (a conflicting branch is skipped and reported) | the same CI checks (without ownership) |
#       QA extras: qa_integration_check.py, QA tooling tests, Unity-facing QA compile check
#
# Usage: Tools/qa/integration_cycle.sh [--base <ref>] [--out <dir>] [--report <file.md>] [--skip-branch-harnesses]
#   --base     default origin/main
#   --out      working directory for logs (default: $TMPDIR/thb-integration-<utc>)
#   --report   additionally copy the Markdown report there (e.g. docs/qa/cycles/<utc>.md)
# Exit code: 0 = all checks passed, 1 = at least one check failed or a merge conflicted, 2 = tool error.
set -uo pipefail

BASE=origin/main
OUT_DIR=""
REPORT_COPY=""
BRANCH_HARNESSES=1
while [ $# -gt 0 ]; do
  case "$1" in
    --base) BASE=$2; shift 2 ;;
    --out) OUT_DIR=$2; shift 2 ;;
    --report) REPORT_COPY=$2; shift 2 ;;
    --skip-branch-harnesses) BRANCH_HARNESSES=0; shift ;;
    -h|--help) sed -n '2,20p' "$0"; exit 0 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

REPO_ROOT=$(git rev-parse --show-toplevel) || exit 2
cd "$REPO_ROOT"
git fetch -q --prune origin '+refs/heads/*:refs/remotes/origin/*' || { echo "git fetch failed" >&2; exit 2; }
git rev-parse -q --verify "$BASE" >/dev/null || { echo "unknown base $BASE" >&2; exit 2; }
STAMP=$(date -u +%Y-%m-%dT%H%MZ)
OUT_DIR=${OUT_DIR:-"${TMPDIR:-/tmp}/thb-integration-$STAMP"}
mkdir -p "$OUT_DIR"
REPORT="$OUT_DIR/integration_cycle.md"
WORKTREES=()
cleanup() { for w in "${WORKTREES[@]}"; do git -C "$REPO_ROOT" worktree remove --force "$w" >/dev/null 2>&1 || true; done; }
trap cleanup EXIT
GIT_ID=(-c user.name="QA Integration" -c user.email="qa-integration@localhost")
status=0

# run_check <worktree> <label> <logname> <command...>  -> prints "pass"/"FAIL" cell, sets status
run_check() {
  local wt=$1 label=$2 log="$OUT_DIR/$3.log"; shift 3
  if (cd "$wt" && "$@") >"$log" 2>&1; then
    local summary
    summary=$(grep -hoE "([0-9]+/[0-9]+ harness project\(s\) passed|[0-9]+ error\(s\)|[0-9]+ violation\(s\))" "$log" | tail -n1)
    echo "pass${summary:+ ($summary)}"
  else
    : > "$OUT_DIR/.failed"   # run_check runs in a subshell; the marker carries the failure out
    local first
    first=$(grep -m1 -E "ERROR|FAIL|[Ee]rror" "$log" | cut -c1-150 | tr '|' '/')
    [ -z "$first" ] && first=$(grep -v '^\s*$' "$log" | tail -n1 | cut -c1-150 | tr '|' '/')
    echo "**FAIL** – ${first:-see log} (\`$(basename "$log")\`)"
  fi
}

mapfile -t BRANCHES < <(git for-each-ref --format='%(refname:short)' 'refs/remotes/origin/agent/*' | sort)

{
  echo "# Integrationszyklus $STAMP"
  echo
  echo "Basis: \`$BASE\` @ $(git rev-parse --short "$BASE"). Prüfungen wie \`.github/workflows/repo-checks.yml\`;"
  echo "zusätzlich QA-Prüfungen. Kein Branch wurde verändert. **Unity-Kompilierung, EditMode/PlayMode-Tests und Builds"
  echo "sind nicht Teil dieses Zyklus** (kein Unity-Editor in dieser Umgebung)."
  echo
  echo "## Phase 1 – je Branch (wie CI im Pull Request)"
  echo
  echo "| Branch | Head | hinter Basis | meta | asmdefs | layout | ownership | harnesses |"
  echo "|---|---|---|---|---|---|---|---|"
} > "$REPORT"

for br in "${BRANCHES[@]}"; do
  name=${br#origin/}
  slug=${name//\//_}
  head=$(git rev-parse --short "$br")
  behind=$(git rev-list --count "$br..$BASE")
  if [ "$(git rev-list --count "$BASE..$br")" -eq 0 ]; then
    echo "| \`$name\` | $head | $behind | – | – | – | – | keine eigenen Commits |" >> "$REPORT"
    continue
  fi
  wt="$OUT_DIR/wt-$slug"
  git worktree add -q --detach "$wt" "$BASE" || { echo "| \`$name\` | $head | $behind | worktree failed | | | | |" >> "$REPORT"; status=1; continue; }
  WORKTREES+=("$wt")
  if ! git -C "$wt" "${GIT_ID[@]}" merge -q --no-edit "$br" >"$OUT_DIR/$slug-merge.log" 2>&1; then
    files=$(git -C "$wt" diff --name-only --diff-filter=U | tr '\n' ' ')
    echo "| \`$name\` | $head | $behind | **Merge-Konflikt mit Basis:** ${files:-siehe Log} | | | | |" >> "$REPORT"
    : > "$OUT_DIR/.failed"
    continue
  fi
  meta=$(run_check "$wt" meta "$slug-meta" python3 Tools/meta/unity_meta.py check)
  asm=$(run_check "$wt" asmdefs "$slug-asmdefs" python3 Tools/ci/check_repo.py asmdefs)
  lay=$(run_check "$wt" layout "$slug-layout" python3 Tools/ci/check_repo.py layout)
  own=$(run_check "$wt" ownership "$slug-ownership" python3 Tools/ci/check_repo.py ownership "$name" "$BASE")
  if [ "$BRANCH_HARNESSES" -eq 1 ]; then
    har=$(run_check "$wt" harnesses "$slug-harnesses" python3 Tools/ci/run_harnesses.py)
  else
    har="übersprungen"
  fi
  echo "| \`$name\` | $head | $behind | $meta | $asm | $lay | $own | $har |" >> "$REPORT"
done

{
  echo
  echo "Geprüft wird je Branch der Merge mit der Basis (wie der PR-Merge-Commit in GitHub), also mit den aktuellen"
  echo "Prüfskripten der Basis."
  echo
  echo "## Phase 2 – Integrationskandidat (Basis + alle Branches)"
  echo
  echo "| Branch | Ergebnis |"
  echo "|---|---|"
} >> "$REPORT"

CAND="$OUT_DIR/wt-candidate"
git worktree add -q --detach "$CAND" "$BASE" || exit 2
WORKTREES+=("$CAND")
for br in "${BRANCHES[@]}"; do
  name=${br#origin/}
  if git -C "$CAND" merge-base --is-ancestor "$br" HEAD; then
    echo "| \`$name\` | bereits enthalten |" >> "$REPORT"
  elif git -C "$CAND" "${GIT_ID[@]}" merge -q --no-edit "$br" >"$OUT_DIR/merge-${name//\//_}.log" 2>&1; then
    echo "| \`$name\` | gemergt |" >> "$REPORT"
  else
    files=$(git -C "$CAND" diff --name-only --diff-filter=U | tr '\n' ' ')
    git -C "$CAND" merge --abort >/dev/null 2>&1 || git -C "$CAND" reset -q --hard
    echo "| \`$name\` | **KONFLIKT** (ausgelassen): ${files:-siehe Log} |" >> "$REPORT"
    status=1
  fi
done

{
  echo
  echo "| Prüfung auf dem Kandidaten | Ergebnis |"
  echo "|---|---|"
  echo "| unity_meta.py check | $(run_check "$CAND" meta cand-meta python3 Tools/meta/unity_meta.py check) |"
  echo "| check_repo.py asmdefs | $(run_check "$CAND" asmdefs cand-asmdefs python3 Tools/ci/check_repo.py asmdefs) |"
  echo "| check_repo.py layout | $(run_check "$CAND" layout cand-layout python3 Tools/ci/check_repo.py layout) |"
  echo "| run_harnesses.py | $(run_check "$CAND" harnesses cand-harnesses python3 Tools/ci/run_harnesses.py) |"
  echo "| QA: qa_integration_check.py | $(run_check "$CAND" qa-check cand-qa-check python3 Tools/qa/qa_integration_check.py --root . --markdown "$OUT_DIR/qa_integration_check.md") |"
  echo "| QA: Werkzeug-Tests | $(run_check "$CAND" qa-tools cand-qa-tools python3 -m unittest discover -s Tools/qa/tests) |"
  echo "| QA: Unity-Compile-Check (UnityEngine 2021.3) | $(run_check "$CAND" qa-ucc cand-qa-unity-compile Tools/qa/unity_compile_check/run.sh) |"
  echo "| Unity-Editor: Kompilierung, EditMode/PlayMode, Builds | **NICHT AUSGEFÜHRT** – kein Editor/keine Lizenz |"
} >> "$REPORT"

harness_log="$OUT_DIR/cand-harnesses.log"
if [ -f "$harness_log" ]; then
  { echo; echo "Harness-Projekte auf dem Kandidaten:"; echo; grep -E "^(OK|FAIL|ERROR)" "$harness_log" | sed 's/^/- /'; } >> "$REPORT"
fi
echo >> "$REPORT"
echo "Logs: \`$OUT_DIR\`" >> "$REPORT"

[ -f "$OUT_DIR/.failed" ] && status=1
echo "Gesamtergebnis: $([ $status -eq 0 ] && echo 'alle Prüfungen bestanden' || echo '**mindestens eine Prüfung fehlgeschlagen oder ein Merge-Konflikt**')" >> "$REPORT"

if [ -n "$REPORT_COPY" ]; then
  mkdir -p "$(dirname "$REPORT_COPY")"
  cp "$REPORT" "$REPORT_COPY"
fi
cat "$REPORT"
exit $status
