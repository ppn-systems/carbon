#!/usr/bin/env bash
# CI smoke test for the drawn game: capture the scenes of smoke_scenes.txt, and fail when a capture is missing or blank,
# when the second client never enters, or when a frame costs more than frame-budgets.json allows.
#
#   tools/screenshots/smoke.sh [out_dir]
#
# Without out_dir the PNGs go to a temporary directory that is removed. SKIP_BUILD and SERVER_ARTIFACTS are
# passed to capture.sh.
#
# The world boss comes by the wall clock (world_boss.json), and its card and chat line are thousands of vertices. The
# servers of the scenes therefore read a copy of resources/config whose boss period is too long ever to come due, so a
# run draws the same at any hour.
set -euo pipefail

TOOLS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export SCENARIOS="$TOOLS/smoke_scenes.txt"
mapfile -t SCENES < <(sed -e 's/#.*//' -e 's/|.*//' -e 's/[[:space:]]//g' -e '/^$/d' "$SCENARIOS")
SCRATCH="$(mktemp -d "${TMPDIR:-/tmp}/carbon-smoke.XXXXXX")"
trap 'rm -rf "$SCRATCH"' EXIT
if [[ -n "${1:-}" ]]; then
    OUT="$(mkdir -p "$1" && cd "$1" && pwd)"
else
    OUT="$SCRATCH/captures"
fi

CONFIG="$SCRATCH/config"
cp -r "$TOOLS/../../resources/config" "$CONFIG"
sed -i 's/"periodSeconds": *[0-9]*/"periodSeconds": 2147483647/' "$CONFIG/world_boss.json"
grep -q '"periodSeconds": 2147483647' "$CONFIG/world_boss.json" || { echo "smoke.sh: world_boss.json has no periodSeconds to set" >&2; exit 2; }

CARBON_CONFIG_DIR="$CONFIG" "$TOOLS/capture.sh" "$OUT"

images=()
logs=()
for scene in "${SCENES[@]}"; do
    images+=("$OUT/$scene.png")
    logs+=("$OUT/$scene.framestats.log")
done
python3 -I "$TOOLS/check_frame.py" "${images[@]}"
python3 -I "$TOOLS/check_frame_stats.py" "$TOOLS/frame-budgets.json" "${logs[@]}"
