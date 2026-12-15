#!/usr/bin/env bash
# THE HOLLOW BELOW - thermal state logger for long-run tests on macOS (Owner: qa-integration, Session 6)
#
# Unity exposes no thermal state on macOS, so long-run tests log it next to the game:
#   sudo Tools/qa/macos_thermal_log.sh thermal.csv 10    # preferred: powermetrics pressure level
#        Tools/qa/macos_thermal_log.sh thermal.csv 10    # without sudo: pmset -g therm (coarser)
# Stop with Ctrl+C. Pass the file to perf_analyze.py --thermal thermal.csv.
# Output CSV: unix_s,source,state   (state e.g. Nominal, Moderate, Heavy, Trapping, Sleeping
#                                    or the condensed pmset text)
set -euo pipefail
OUT=${1:?usage: macos_thermal_log.sh <out.csv> [interval_s]}
INTERVAL=${2:-10}
[ "$(uname -s)" = "Darwin" ] || { echo "macOS only" >&2; exit 2; }
echo "unix_s,source,state" > "$OUT"
if [ "$(id -u)" -eq 0 ] && command -v powermetrics >/dev/null; then
  powermetrics --samplers thermal -i $((INTERVAL * 1000)) 2>/dev/null | while IFS= read -r line; do
    case "$line" in
      *"pressure level"*) state=${line##*: }; echo "$(date +%s),powermetrics,${state//,/ }" >> "$OUT" ;;
    esac
  done
else
  echo "not root: using 'pmset -g therm' (no pressure level; run with sudo for powermetrics)" >&2
  while true; do
    state=$(pmset -g therm 2>/dev/null | tr '\n' ' ' | tr ',' ' ' | sed 's/  */ /g')
    echo "$(date +%s),pmset,${state:-unknown}" >> "$OUT"
    sleep "$INTERVAL"
  done
fi
