#!/usr/bin/env bash
# World screenshot review tool: boots a throwaway local server per scenario, captures the desktop client
# headless with auto-login, converts the captures to PNG and writes a labelled contact sheet.
#
#   tools/screenshots/capture.sh [--lang <code>] [out_dir] [name_regex]
#   tools/screenshots/capture.sh --self-test
#
# See tools/screenshots/README.md for the scenario format and the environment knobs.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
CLIENT_LANG="${CARBON_LANG:-en}"
while [[ "${1:-}" == --* ]]; do
    case "$1" in
        --lang) CLIENT_LANG="${2:?--lang needs a locale code, e.g. vi}"; shift 2 ;;
        --self-test) exec "$ROOT/tools/screenshots/capture_test.sh" ;;
        *) echo "capture.sh: unknown option '$1'" >&2; exit 2 ;;
    esac
done
[[ -f "$ROOT/resources/localization/$CLIENT_LANG.ini" ]] || { echo "capture.sh: no locale file resources/localization/$CLIENT_LANG.ini" >&2; exit 2; }
TOOL_DIR="$ROOT/tools/screenshots"
OUT_DIR="$(mkdir -p "${1:-$ROOT/artifacts/screenshots}" && cd "${1:-$ROOT/artifacts/screenshots}" && pwd)"
FILTER="${2:-.}"
SCENARIOS="${SCENARIOS:-$TOOL_DIR/scenarios.txt}"
SEED="${CARBON_SEED:-1337}"
WIDTH="${WIDTH:-1280}"
HEIGHT="${HEIGHT:-720}"
# Below 32768, where Linux starts handing out ports to outgoing connections, so none can hold the server's port first.
BASE_PORT="${BASE_PORT:-$((20000 + ($$ % 2000) * 4))}"
CLIENT_TIMEOUT="${CLIENT_TIMEOUT:-150}"
SERVER_BOOT_TIMEOUT="${SERVER_BOOT_TIMEOUT:-60}"

export PATH="$HOME/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

for tool in dotnet xvfb-run python3; do
    command -v "$tool" >/dev/null || { echo "capture.sh: '$tool' is required" >&2; exit 2; }
done

# The Debug host may live in an artifacts tree of its own (CI builds it beside the Release tree).
SERVER_ARTIFACTS="$(realpath -m "${SERVER_ARTIFACTS:-$ROOT/artifacts}")"
SERVER_DLL="$SERVER_ARTIFACTS/bin/Carbon.Host/debug/Carbon.Host.dll"
CLIENT_DLL="$ROOT/artifacts/bin/Carbon.ScreenshotTool/release/Carbon.ScreenshotTool.dll"
if [[ "${SKIP_BUILD:-0}" != "1" ]]; then
    echo "[capture] building the Debug host (debug overrides are compiled out of Release) and the Release screenshot tool"
    dotnet build "$ROOT/server/Carbon.Host/Carbon.Host.csproj" -c Debug --artifacts-path "$SERVER_ARTIFACTS" -v q -nologo >/dev/null
    dotnet build "$ROOT/tools/screenshots/Carbon.ScreenshotTool/Carbon.ScreenshotTool.csproj" -c Release -v q -nologo >/dev/null
fi
[[ -f "$SERVER_DLL" && -f "$CLIENT_DLL" ]] || { echo "capture.sh: build outputs missing (run without SKIP_BUILD)" >&2; exit 2; }

# shellcheck source=SCRIPTDIR/client_libs.sh
source "$TOOL_DIR/client_libs.sh"
# shellcheck source=SCRIPTDIR/server.sh
source "$TOOL_DIR/server.sh"
# shellcheck source=SCRIPTDIR/companion.sh
source "$TOOL_DIR/companion.sh"
# shellcheck source=SCRIPTDIR/evidence.sh
source "$TOOL_DIR/evidence.sh"
CLIENT_LIBRARY_PATH="$(client_library_path "$CLIENT_DLL")"

WORK="$(mktemp -d "${TMPDIR:-/tmp}/carbon-shots.XXXXXX")"
cleanup() {
    server_stop
    rm -rf "$WORK"
}
trap cleanup EXIT

run_client() { # $1 = scenario name, $2 = client env words
    local name="$1" env_words="$2"
    # shellcheck disable=SC2086
    (cd "$(dirname "$CLIENT_DLL")" && env LIBGL_ALWAYS_SOFTWARE=1 LD_LIBRARY_PATH="$CLIENT_LIBRARY_PATH" \
        CARBON_SERVER_HOST=127.0.0.1 CARBON_TCP_PORT="$BASE_PORT" CARBON_SEED="$SEED" \
        CARBON_LANG="$CLIENT_LANG" CARBON_AUTO_LOGIN=1 CARBON_AUTO_EXIT=1 CARBON_USERNAME="shots_$name" CARBON_PASSWORD=carbon123 \
        CARBON_SCREENSHOT_PATH="$OUT_DIR/$name.bmp" CARBON_ACCOUNT_FILE="$WORK/$name.account.ini" XDG_DATA_HOME="$WORK/$name.data" CARBON_WINDOW_SIZE="${WIDTH}x${HEIGHT}" \
        ${GRAPHICS_QUALITY:+CARBON_GRAPHICS_QUALITY=$GRAPHICS_QUALITY} $env_words \
        timeout "$CLIENT_TIMEOUT" xvfb-run -a -s "-screen 0 ${WIDTH}x${HEIGHT}x24" dotnet "$CLIENT_DLL") \
        >"$WORK/$name.client.log" 2>&1
}

# The second client of a scenario (companion.sh): it stays until the observer's capture is done.
run_companion() { # $1 = scenario name, $2 = companion env words
    local name="$1" env_words="$2"
    # shellcheck disable=SC2086
    (cd "$(dirname "$CLIENT_DLL")" && env LIBGL_ALWAYS_SOFTWARE=1 LD_LIBRARY_PATH="$CLIENT_LIBRARY_PATH" \
        CARBON_SERVER_HOST=127.0.0.1 CARBON_TCP_PORT="$BASE_PORT" CARBON_SEED="$SEED" \
        CARBON_LANG="$CLIENT_LANG" CARBON_AUTO_LOGIN=1 CARBON_USERNAME="shots_${name}_b" CARBON_PASSWORD=carbon123 \
        CARBON_ACCOUNT_FILE="$WORK/${name}_b.account.ini" XDG_DATA_HOME="$WORK/${name}_b.data" CARBON_WINDOW_SIZE=640x360 \
        $env_words \
        timeout "$CLIENT_TIMEOUT" xvfb-run -a -s "-screen 0 640x360x24" dotnet "$CLIENT_DLL") \
        >"$WORK/$name.companion.log" 2>&1 &
    COMPANION_PID=$!
}

captured=0
failed=()
COMPANION_PID=""
# The scenario file is read on fd 3: a child that reads stdin would otherwise consume the remaining scenarios.
while IFS= read -r line <&3 || [[ -n "$line" ]]; do
    line="${line%%#*}"
    [[ -z "${line//[[:space:]]/}" ]] && continue
    IFS='|' read -r name server_env client_env <<<"$line"
    name="$(echo "$name" | xargs)"
    [[ "$name" =~ $FILTER ]] || continue
    server_env="$(echo "${server_env:-}" | xargs)"
    client_env="$(echo "${client_env:-}" | xargs)"

    echo "[capture] $name ($CLIENT_LANG)"
    rm -f "$OUT_DIR/$name.bmp" "$OUT_DIR/$name.png" "$OUT_DIR/$name.framestats.log"
    evidence_discard "$name"
    if ! server_start "$name" "$server_env"; then
        server_report "$name" "server failed to start"
        server_stop
        evidence_keep "$name"
        failed+=("$name")
        continue
    fi

    companion_split "$client_env"
    if [[ -n "$COMPANION_WORDS" ]]; then
        run_companion "$name" "CARBON_CHARACTER=${COMPANION_CHARACTER:-bartholomewvale} $COMPANION_WORDS ${COMPANION_ENV:-}"
        sleep "${COMPANION_HEAD_START:-6}"
    fi

    scenario_failed=0
    password="$(owner_password "$name" "shots_$name")"
    # A later word wins over the password every other account is registered with.
    if ! run_client "$name" "$PLAYER_ENV${password:+ CARBON_PASSWORD=$password}" || [[ ! -f "$OUT_DIR/$name.bmp" ]]; then
        scenario_failed=1
        server_report "$name" ""
        # A scene that was not reached says so itself; anything else shows the end of the client log.
        if ! grep -E "^\[Scene\] MISSING" "$WORK/$name.client.log" >&2; then
            echo "[capture] $name: client produced no capture, last log lines:" >&2
            tail -n 15 "$WORK/$name.client.log" >&2
        fi
        # A companion that never entered says why in its own log.
        if [[ "$client_env" == *CARBON_CAPTURE_SUBJECT=companion* ]]; then
            echo "[capture] $name: the companion's last log lines:" >&2
            tail -n 15 "$WORK/$name.companion.log" >&2 || true
        fi
        failed+=("$name")
    else
        grep -E "^\[(Focus|Terrain|Biome|FrameStats|Subject|Equip)\]" "$WORK/$name.client.log" | sed "s/^/    /" || true
        # The frame stats of the run beside its picture, for check_frame_stats.py.
        grep -E "^\[FrameStats\]" "$WORK/$name.client.log" > "$OUT_DIR/$name.framestats.log" || rm -f "$OUT_DIR/$name.framestats.log"
        captured=$((captured + 1))
    fi

    if [[ -n "$COMPANION_PID" ]]; then
        kill "$COMPANION_PID" 2>/dev/null || true
        wait "$COMPANION_PID" 2>/dev/null || true
        COMPANION_PID=""
    fi

    server_stop
    # Once nothing writes them any more.
    if (( scenario_failed )); then
        evidence_keep "$name"
    fi
done 3<"$SCENARIOS"

# Said before the sheet: with no picture at all it cannot be made, and that ends the script.
echo "[capture] $captured scenario(s) captured into $OUT_DIR"
if (( ${#failed[@]} > 0 )); then
    echo "[capture] failed: ${failed[*]}" >&2
fi

python3 -I "$TOOL_DIR/contact_sheet.py" "$OUT_DIR" "$SCENARIOS"
(( ${#failed[@]} == 0 ))
