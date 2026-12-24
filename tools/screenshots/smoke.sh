#!/usr/bin/env bash
# CI smoke test for the drawn game: capture a world scene and a two-client scene, and fail when a capture is
# missing or blank, or when the second client never enters.
#
#   tools/screenshots/smoke.sh [out_dir]
#
# Without out_dir the PNGs go to a temporary directory that is removed. SKIP_BUILD and SERVER_ARTIFACTS are
# passed to capture.sh.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCENES=(lush_plains smoke_pair)
if [[ -n "${1:-}" ]]; then
    OUT="$(mkdir -p "$1" && cd "$1" && pwd)"
else
    OUT="$(mktemp -d "${TMPDIR:-/tmp}/carbon-smoke.XXXXXX")"
    trap 'rm -rf "$OUT"' EXIT
fi

"$ROOT/tools/screenshots/capture.sh" "$OUT" "^($(IFS='|'; echo "${SCENES[*]}"))\$"

images=()
for scene in "${SCENES[@]}"; do images+=("$OUT/$scene.png"); done
python3 -I "$ROOT/tools/screenshots/check_frame.py" "${images[@]}"
