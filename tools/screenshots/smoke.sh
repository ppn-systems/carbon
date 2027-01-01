#!/usr/bin/env bash
# CI smoke test for the drawn game: capture the scenes of smoke_scenes.txt, and fail when a capture is missing or blank,
# when the second client never enters, when a program does not link in either OpenGL profile, or when a frame costs more
# than frame-budgets.json allows.
#
#   tools/screenshots/smoke.sh [--shard I/J] [out_dir]
#
# Without out_dir the PNGs go to a temporary directory that is removed. SKIP_BUILD and SERVER_ARTIFACTS are
# passed to capture.sh.
#
# The world boss comes by the wall clock (world_boss.json), and its card and chat line are thousands of vertices. The
# servers of the scenes therefore read a copy of resources/config whose boss period is too long ever to come due, so a
# run draws the same at any hour.
set -euo pipefail

SHARD=""
if [[ "${1:-}" == "--shard" ]]; then
    SHARD="${2:?--shard needs I/J}"
    shift 2
fi

TOOLS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export SCENARIOS="$TOOLS/smoke_scenes.txt"
mapfile -t ALL_SCENES < <(sed -e 's/#.*//' -e 's/|.*//' -e 's/[[:space:]]//g' -e '/^$/d' "$SCENARIOS")
if [[ -n "$SHARD" ]]; then
    IFS='/' read -r shard_idx shard_total <<<"$SHARD"
    [[ "$shard_idx" =~ ^[0-9]+$ && "$shard_total" =~ ^[0-9]+$ && "$shard_idx" -ge 1 && "$shard_idx" -le "$shard_total" ]] || {
        echo "smoke.sh: invalid --shard '$SHARD' (expected I/J with 1 <= I <= J)" >&2
        exit 2
    }
    SCENES=()
    for idx in "${!ALL_SCENES[@]}"; do
        if (( idx % shard_total == shard_idx - 1 )); then
            SCENES+=("${ALL_SCENES[$idx]}")
        fi
    done
    (( ${#SCENES[@]} > 0 )) || { echo "smoke.sh: shard $SHARD selected no scenes" >&2; exit 2; }
else
    SCENES=("${ALL_SCENES[@]}")
fi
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

if [[ -n "$SHARD" ]]; then
    FILTER="^($(IFS='|'; echo "${SCENES[*]}"))$"
    CARBON_CONFIG_DIR="$CONFIG" "$TOOLS/capture.sh" "$OUT" "$FILTER"
else
    CARBON_CONFIG_DIR="$CONFIG" "$TOOLS/capture.sh" "$OUT"
fi

# Every program of the game, with the driver, in both OpenGL profiles (ADR-221 D6). capture.sh has built the tool.
# shellcheck source=SCRIPTDIR/client_libs.sh
source "$TOOLS/client_libs.sh"
CLIENT_DLL="$(cd "$TOOLS/../.." && pwd)/artifacts/bin/Carbon.ScreenshotTool/release/Carbon.ScreenshotTool.dll"
for profile in core es; do
    CARBON_GL_PROFILE="$profile" LIBGL_ALWAYS_SOFTWARE=1 LD_LIBRARY_PATH="$(client_library_path "$CLIENT_DLL")" \
        PATH="$HOME/.dotnet:$PATH" timeout 100 xvfb-run -a dotnet "$CLIENT_DLL" --shaders
done

images=()
logs=()
for scene in "${SCENES[@]}"; do
    images+=("$OUT/$scene.png")
    logs+=("$OUT/$scene.framestats.log")
done
python3 -I "$TOOLS/check_frame.py" "${images[@]}"
BUDGETS="$TOOLS/frame-budgets.json"
if [[ -n "$SHARD" ]]; then
    BUDGETS="$SCRATCH/frame-budgets.json"
    python3 -I - "$TOOLS/frame-budgets.json" "$BUDGETS" "${ALL_SCENES[*]}" "${SCENES[*]}" <<'PY'
import json, sys

src, dst, all_scenes, shard_scenes = sys.argv[1], sys.argv[2], sys.argv[3].split(), sys.argv[4].split()
with open(src, encoding="utf-8") as f:
    full = json.load(f)
assert set(full) == set(all_scenes), f"frame-budgets.json scenes {sorted(full)} != smoke_scenes.txt {sorted(all_scenes)}"
with open(dst, "w", encoding="utf-8") as f:
    json.dump({s: full[s] for s in shard_scenes}, f, indent=2)
    f.write("\n")
PY
fi
python3 -I "$TOOLS/check_frame_stats.py" "$BUDGETS" "${logs[@]}"
