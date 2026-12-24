#!/usr/bin/env bash
# Runs scenarios of OpenAvalon once each with the log of Apple's Metal Performance HUD, which has the GPU time of every frame.
# For machines whose driver does not account GPU time to a process. The HUD draws over the window, so use nothing else of it.
# Usage: run-macos-hud.sh <results folder>, after the Release build
set -uo pipefail
results="$1"; root="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "${results}"
read -r -a scenarios <<<"${SCENARIOS:-editor-type editor-caret editor-scroll form-hover grid-scroll shapes fullwindow effects}"
for scenario in "${scenarios[@]}"; do
  start="$(date '+%Y-%m-%d %H:%M:%S')"
  MTL_HUD_ENABLED=1 MTL_HUD_LOG_ENABLED=1 timeout -k 5 120 dotnet "${root}/src/OpenAvalon/bin/Release/net10.0/Bench.OpenAvalon.dll" \
    --bench-scenario "${scenario}" --bench-out "${results}/${scenario}.json" --bench-limit 8 >"${results}/${scenario}.log" 2>&1
  echo "${scenario}: exit $?"
  sleep 1
  log show --start "${start}" --info --debug --style compact --predicate 'eventMessage CONTAINS "metal-HUD"' >"${results}/${scenario}.hud.txt" 2>&1
  echo "${scenario}: $(grep -c 'metal-HUD:' "${results}/${scenario}.hud.txt") lines of the HUD in the system log, $(grep -c 'metal-HUD:' "${results}/${scenario}.log") in the output"
done
