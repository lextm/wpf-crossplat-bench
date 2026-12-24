#!/usr/bin/env bash
# Runs every scenario on both stacks, alternating, in a headless sway session whose only output has the given size.
# Usage: run-wayland.sh <width>x<height> <rounds> <results folder>
# SCENARIOS="idle shapes" runs only these.
# Needs sway, grim, a Vulkan driver (llvmpipe without a GPU) and the two Release builds.
set -euo pipefail
size="$1"; rounds="$2"; results="$3"
root="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "${results}"; results="$(cd "${results}" && pwd)"
work="$(mktemp -d)"
export XDG_RUNTIME_DIR="${work}/runtime"; mkdir -m 700 "${XDG_RUNTIME_DIR}"

# A tiled window without borders fills the output, so both stacks get exactly the same size. 240 Hz keeps the
# compositor's frame callbacks from hiding the difference between two renderers that are both faster than 60 Hz.
cat >"${work}/sway.conf" <<CONF
output HEADLESS-1 mode --custom ${size}@240Hz
output HEADLESS-1 scale 1
default_border none
default_floating_border none
CONF
WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 WLR_RENDERER=pixman \
  sway -c "${work}/sway.conf" >"${results}/sway.log" 2>&1 &
sway_pid=$!
trap 'kill "${sway_pid}" 2>/dev/null || true' EXIT
for _ in $(seq 1 80); do compgen -G "${XDG_RUNTIME_DIR}/wayland-[0-9]" >/dev/null && break; sleep 0.25; done
socket="$(basename "$(compgen -G "${XDG_RUNTIME_DIR}/wayland-[0-9]" | head -1)")"

read -r -a scenarios <<<"${SCENARIOS:-editor-type editor-caret editor-scroll form-hover grid-scroll shapes fullwindow effects idle}"
failed=0
for round in $(seq 1 "${rounds}"); do
  for scenario in "${scenarios[@]}"; do
    # The stack that goes first changes every round.
    if (( round % 2 )); then stacks=(OpenAvalon WpfNt); else stacks=(WpfNt OpenAvalon); fi
    for stack in "${stacks[@]}"; do
      name="${scenario}-${stack}-${round}"
      shot=(); (( round > 1 )) || shot=(--bench-shot "${results}/${scenario}-${stack}.png")
      status=0
      env -u DISPLAY WAYLAND_DISPLAY="${socket}" XDG_SESSION_TYPE=wayland \
        timeout --kill-after=5 120 dotnet "${root}/src/${stack}/bin/Release/net10.0/Bench.${stack}.dll" \
        --bench-scenario "${scenario}" --bench-out "${results}/${name}.json" "${shot[@]}" >"${results}/${name}.log" 2>&1 || status=$?
      if (( status )) || [[ ! -s "${results}/${name}.json" ]]; then
        echo "${name}: FAILED (exit ${status})"; tail -20 "${results}/${name}.log"; failed=1
      else
        echo "${name}: done"
      fi
    done
  done
done
exit "${failed}"
