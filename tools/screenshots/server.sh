# shellcheck shell=bash
# Sourced by capture.sh: the throwaway server of one scenario, started, watched and stopped.
# Reads WORK, SERVER_DLL, SEED, BASE_PORT and SERVER_BOOT_TIMEOUT.

SERVER_PID=""

# Fails when the server ends or is not ready in time; either way it is still to be reported and stopped.
server_start() { # $1 = scenario name, $2 = server env words
    local log="$WORK/$1.server.log" waited=0
    rm -f "$WORK/world.db"*
    # A singleplayer server ends when its standard input does (its client's pipe): this one stays open.
    [[ -p "$WORK/stdin" ]] || mkfifo "$WORK/stdin"
    exec 9<>"$WORK/stdin"
    # The runtime writes its own crash report (every thread's stack) when the server dies of a signal or an exception.
    # shellcheck disable=SC2086 # env words are KEY=VALUE pairs from scenarios.txt
    env CARBON_DB_PROVIDER=sqlite CARBON_DB_CONNECTION="Data Source=$WORK/world.db" \
        CARBON_WORLD_SEED="$SEED" CARBON_TCP_PORT="$BASE_PORT" CARBON_UDP_PORT="$((BASE_PORT + 1))" \
        CARBON_WS_PORT=0 DOTNET_DbgEnableMiniDump=1 DOTNET_DbgMiniDumpType=1 DOTNET_EnableCrashReport=1 \
        DOTNET_DbgMiniDumpName="$WORK/$1.dmp" $2 \
        dotnet "$SERVER_DLL" <&9 >"$log" 2>&1 &
    SERVER_PID=$!
    until grep -q "Carbon.Host ready" "$log" 2>/dev/null; do
        if ! kill -0 "$SERVER_PID" 2>/dev/null || (( waited >= SERVER_BOOT_TIMEOUT * 10 )); then
            return 1
        fi
        sleep 0.1
        waited=$((waited + 1))
    done
}

# When the server is gone by itself it says how, else what $2 says of one that still lives (nothing when empty), and
# then the end of its log. A client can lose its connection a moment before the process is reaped, so a server that
# still lives is given a second.
server_report() { # $1 = scenario name, $2 = what to say of a living server
    local said="$2" status=0 _
    for _ in {1..10}; do
        kill -0 "$SERVER_PID" 2>/dev/null || break
        sleep 0.1
    done
    if ! kill -0 "$SERVER_PID" 2>/dev/null; then
        wait "$SERVER_PID" 2>/dev/null || status=$?
        said="the server ended with exit code $status"
        if (( status > 128 )); then
            said="the server ended with signal $(kill -l "$status") (exit status $status)"
        fi
    fi
    [[ -n "$said" ]] || return 0
    echo "[capture] $1: $said, last log lines:" >&2
    tail -n 60 "$WORK/$1.server.log" >&2
}

# A listed owner has an account before any client starts, with a password of the server's own (ADR-137): the one in the
# file the server's log names. Prints nothing for a user the server made no account for.
owner_password() { # $1 = scenario name, $2 = user name
    local file
    file="$(sed -n "s/.*Created owner account $2; its password is in \(.*\)\. Sign in.*/\1/p" "$WORK/$1.server.log")"
    [[ -z "$file" ]] || cat "$file"
}

server_stop() {
    if [[ -n "$SERVER_PID" ]]; then
        kill "$SERVER_PID" 2>/dev/null || true
        wait "$SERVER_PID" 2>/dev/null || true
        SERVER_PID=""
    fi
}
