#!/usr/bin/env bash
# Runs every scenario on both stacks, alternating, in the current macOS session (AppKit windows, the machine's own GPU).
# Usage: run-macos.sh <rounds> <results folder>
# SCENARIOS="idle shapes" runs only these.
# Needs the two Release builds and a .NET 10 runtime; DOTNET names the command that runs a dll (default: dotnet).
set -euo pipefail
rounds="$1"; results="$2"
root="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "${results}"; results="$(cd "${results}" && pwd)"
read -r -a dotnet <<<"${DOTNET:-dotnet}"
swiftc -O -o "${results}/window-id" "${root}/scripts/window-id.swift"
caffeinate -i -w $$ &

read -r -a scenarios <<<"${SCENARIOS:-editor-type editor-caret editor-scroll form-hover grid-scroll shapes fullwindow effects idle}"
failed=0
for round in $(seq 1 "${rounds}"); do
  for scenario in "${scenarios[@]}"; do
    # The stack that goes first changes every round.
    if (( round % 2 )); then stacks=(OpenAvalon WpfNt); else stacks=(WpfNt OpenAvalon); fi
    for stack in "${stacks[@]}"; do
      name="${scenario}-${stack}-${round}"; shot="${results}/${scenario}-${stack}.png"
      args=(--bench-scenario "${scenario}" --bench-out "${results}/${name}.json" --bench-limit 8)
      (( round > 1 )) || args+=(--bench-shot "${shot}")
      status=0
      timeout -k 5 120 "${dotnet[@]}" "${root}/src/${stack}/bin/Release/net10.0/Bench.${stack}.dll" "${args[@]}" >"${results}/${name}.log" 2>&1 &
      pid=$!
      if (( round == 1 )); then
        while kill -0 "${pid}" 2>/dev/null && [[ ! -s "${shot}.ready" ]]; do sleep 0.2; done
        if [[ -s "${shot}.ready" ]]; then
          screencapture -x -o -l "$("${results}/window-id" "$(cat "${shot}.ready")")" "${shot}" || echo "${name}: no screenshot"
          rm -f "${shot}.ready"
        fi
      fi
      wait "${pid}" || status=$?
      if (( status )) || [[ ! -s "${results}/${name}.json" ]]; then
        echo "${name}: FAILED (exit ${status})"; tail -20 "${results}/${name}.log"; failed=1
      else
        echo "${name}: done, load $(sysctl -n vm.loadavg)"
      fi
    done
  done
done
exit "${failed}"
