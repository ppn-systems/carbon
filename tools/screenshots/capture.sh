#!/usr/bin/env bash
# World screenshot review tool: boots a throwaway local server per scenario, captures the desktop client
# headless with auto-login, converts the captures to PNG and writes a labelled contact sheet.
#
#   tools/screenshots/capture.sh [--lang <code>] [out_dir] [name_regex]
#
# See tools/screenshots/README.md for the scenario format and the environment knobs.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
CLIENT_LANG="${CARBON_LANG:-en}"
while [[ "${1:-}" == --* ]]; do
    case "$1" in
        --lang) CLIENT_LANG="${2:?--lang needs a locale code, e.g. vi}"; shift 2 ;;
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
BASE_PORT="${BASE_PORT:-$((40000 + ($$ % 2000) * 4))}"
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

# shellcheck source=client_libs.sh
source "$TOOL_DIR/client_libs.sh"
CLIENT_LIBRARY_PATH="$(client_library_path "$CLIENT_DLL")"

WORK="$(mktemp -d "${TMPDIR:-/tmp}/carbon-shots.XXXXXX")"
SERVER_PID=""
cleanup() {
    if [[ -n "$SERVER_PID" ]] && kill -0 "$SERVER_PID" 2>/dev/null; then
        kill "$SERVER_PID" 2>/dev/null || true
        wait "$SERVER_PID" 2>/dev/null || true
    fi
    rm -rf "$WORK"
}
trap cleanup EXIT

start_server() { # $1 = scenario name, $2 = server env words
    local name="$1" env_words="$2" log="$WORK/$1.server.log"
    rm -f "$WORK/world.db"*
    # shellcheck disable=SC2086 # env words are KEY=VALUE pairs from scenarios.txt
    env CARBON_DB_PROVIDER=sqlite CARBON_DB_CONNECTION="Data Source=$WORK/world.db" \
        CARBON_WORLD_SEED="$SEED" CARBON_TCP_PORT="$BASE_PORT" CARBON_UDP_PORT="$((BASE_PORT + 1))" \
        CARBON_WS_PORT=0 $env_words \
        dotnet "$SERVER_DLL" >"$log" 2>&1 &
    SERVER_PID=$!
    local waited=0
    until grep -q "Carbon.Host ready" "$log" 2>/dev/null; do
        if ! kill -0 "$SERVER_PID" 2>/dev/null || (( waited >= SERVER_BOOT_TIMEOUT * 10 )); then
            echo "[capture] $name: server failed to start, see log below" >&2
            tail -n 15 "$log" >&2
            stop_server
            return 1
        fi
        sleep 0.1
        waited=$((waited + 1))
    done
}

stop_server() {
    if [[ -n "$SERVER_PID" ]]; then
        kill "$SERVER_PID" 2>/dev/null || true
        wait "$SERVER_PID" 2>/dev/null || true
        SERVER_PID=""
    fi
}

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

# A scenario whose client env holds CARBON_COMPANION=1 also logs a second client into the same world (ADR-055: other
# players' armour effects); it walks in the CARBON_COMPANION_WALK=x,y direction (default east) until something stops it
# and stays until the observer's capture is done.
run_companion() { # $1 = scenario name, $2 = client env words (without CARBON_COMPANION)
    local name="$1" env_words="$2"
    # shellcheck disable=SC2086
    (cd "$(dirname "$CLIENT_DLL")" && env LIBGL_ALWAYS_SOFTWARE=1 LD_LIBRARY_PATH="$CLIENT_LIBRARY_PATH" \
        CARBON_SERVER_HOST=127.0.0.1 CARBON_TCP_PORT="$BASE_PORT" CARBON_SEED="$SEED" \
        CARBON_LANG="$CLIENT_LANG" CARBON_AUTO_LOGIN=1 CARBON_USERNAME="shots_${name}_b" CARBON_PASSWORD=carbon123 \
        CARBON_ACCOUNT_FILE="$WORK/${name}_b.account.ini" XDG_DATA_HOME="$WORK/${name}_b.data" CARBON_WINDOW_SIZE=640x360 \
        $env_words \
        timeout "$CLIENT_TIMEOUT" xvfb-run -a -s "-screen 0 640x360x24" dotnet "$CLIENT_DLL") \
        >"$WORK/${name}_b.client.log" 2>&1 &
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
    if ! start_server "$name" "$server_env"; then
        failed+=("$name")
        continue
    fi

    # CARBON_COMPANION_TRADE=<mode> logs in a companion that drives player-to-player trade (ADR-059) by itself.
    if [[ "$client_env" =~ CARBON_COMPANION_TRADE=([a-z]+) ]]; then
        trade_mode="${BASH_REMATCH[1]}"
        client_env="${client_env//CARBON_COMPANION_TRADE=$trade_mode/}"
        run_companion "$name" "CARBON_PLAYER_TRADE=$trade_mode CARBON_CHARACTER=${COMPANION_CHARACTER:-bartholomewvale}"
        sleep "${COMPANION_HEAD_START:-6}"
    elif [[ "$client_env" =~ CARBON_COMPANION_MAIL=([a-z]+) ]]; then
        mail_mode="${BASH_REMATCH[1]}"
        client_env="${client_env//CARBON_COMPANION_MAIL=$mail_mode/}"
        run_companion "$name" "CARBON_MAIL=$mail_mode CARBON_CHARACTER=${COMPANION_CHARACTER:-bartholomewvale}"
        sleep "${COMPANION_HEAD_START:-6}"
    elif [[ "$client_env" =~ CARBON_COMPANION_DUEL=([a-z]+) ]]; then
        # CARBON_COMPANION_DUEL=<mode> logs in a companion that challenges to or accepts a duel (ADR-084) by itself.
        duel_mode="${BASH_REMATCH[1]}"
        client_env="${client_env//CARBON_COMPANION_DUEL=$duel_mode/}"
        run_companion "$name" "CARBON_DUEL=$duel_mode CARBON_CHARACTER=${COMPANION_CHARACTER:-bartholomewvale} ${COMPANION_ENV:-}"
        sleep "${COMPANION_HEAD_START:-6}"
    elif [[ "$client_env" =~ CARBON_COMPANION_PARTY=([a-z:]+) ]]; then
        # CARBON_COMPANION_PARTY=<mode> logs in a companion that invites to or accepts a party (ADR-101) by itself.
        party_mode="${BASH_REMATCH[1]}"
        client_env="${client_env//CARBON_COMPANION_PARTY=$party_mode/}"
        companion_rift=""
        if [[ "$client_env" =~ CARBON_COMPANION_RIFT=([a-z]+) ]]; then
            companion_rift="CARBON_RIFT=${BASH_REMATCH[1]}"
            client_env="${client_env//CARBON_COMPANION_RIFT=${BASH_REMATCH[1]}/}"
        fi
        run_companion "$name" "$companion_rift CARBON_PARTY=$party_mode CARBON_CHARACTER=${COMPANION_CHARACTER:-bartholomewvale} ${COMPANION_ENV:-}"
        sleep "${COMPANION_HEAD_START:-6}"
    elif [[ "$client_env" == *CARBON_COMPANION=1* ]]; then
        client_env="${client_env//CARBON_COMPANION=1/}"
        walk="1,0"
        if [[ "$client_env" =~ CARBON_COMPANION_WALK=([0-9.,-]+) ]]; then
            walk="${BASH_REMATCH[1]}"
            client_env="${client_env//CARBON_COMPANION_WALK=$walk/}"
        fi
        companion_env="${COMPANION_ENV:-CARBON_AUTO_WALK=$walk}"
        # CARBON_COMPANION_VOYAGE=<plan> gives the companion its own voyage, with the first hotbar item in hand (boat_pair).
        if [[ "$client_env" =~ CARBON_COMPANION_VOYAGE=([a-z:0-9.,-]+) ]]; then
            companion_env="CARBON_CAPTURE_VOYAGE=${BASH_REMATCH[1]} CARBON_AUTO_ATTACK=1000"
            client_env="${client_env//CARBON_COMPANION_VOYAGE=${BASH_REMATCH[1]}/}"
        fi
        [[ "$client_env" == *CARBON_EQUIP_ARMOR=1* ]] && companion_env+=" CARBON_EQUIP_ARMOR=1"
        # CARBON_COMPANION_TITLE=<id> makes the companion show that title once it has earned it (ADR-108).
        if [[ "$client_env" =~ CARBON_COMPANION_TITLE=([a-z0-9_]+) ]]; then
            companion_env+=" CARBON_UI_PREVIEW=title:${BASH_REMATCH[1]}"
            client_env="${client_env//CARBON_COMPANION_TITLE=${BASH_REMATCH[1]}/}"
        fi
        run_companion "$name" "CARBON_CHARACTER=${COMPANION_CHARACTER:-bartholomewvale} $companion_env"
        sleep "${COMPANION_HEAD_START:-6}"
    fi

    if ! run_client "$name" "$client_env" || [[ ! -f "$OUT_DIR/$name.bmp" ]]; then
        # A scene that was not reached says so itself; anything else shows the end of the client log.
        if ! grep -E "^\[Scene\] MISSING" "$WORK/$name.client.log" >&2; then
            echo "[capture] $name: client produced no capture, last log lines:" >&2
            tail -n 15 "$WORK/$name.client.log" >&2
        fi
        # A companion that never entered says why in its own log.
        if [[ "$client_env" == *CARBON_CAPTURE_SUBJECT=companion* ]]; then
            echo "[capture] $name: the companion's last log lines:" >&2
            tail -n 15 "$WORK/${name}_b.client.log" >&2 || true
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

    stop_server
done 3<"$SCENARIOS"

python3 -I "$TOOL_DIR/contact_sheet.py" "$OUT_DIR" "$SCENARIOS"

echo "[capture] $captured scenario(s) captured into $OUT_DIR"
if (( ${#failed[@]} > 0 )); then
    echo "[capture] failed: ${failed[*]}" >&2
    exit 1
fi
