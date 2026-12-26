#!/usr/bin/env bash
# The self-test of capture.sh: stand-ins for dotnet and xvfb-run play a server and its clients, so it needs no build and
# no display. It runs a copy of the scripts in a tree of its own.
#
#   tools/screenshots/capture.sh --self-test
#   tools/screenshots/capture_test.sh [scripts_dir]   # the same against the scripts of another folder
set -euo pipefail

SOURCE="$(cd "${1:-$(dirname "${BASH_SOURCE[0]}")}" && pwd)"
TREE="$(mktemp -d "${TMPDIR:-/tmp}/carbon-capture-test.XXXXXX")"
trap 'rm -rf "$TREE"' EXIT
ulimit -c 0 # a server that aborts on purpose leaves no core

mkdir -p "$TREE"/{bin,home,seen,tools/screenshots,resources/localization} \
    "$TREE/artifacts/bin/Carbon.ScreenshotTool/release" "$TREE/server/bin/Carbon.Host/debug"
cp "$SOURCE"/*.sh "$TREE/tools/screenshots/"
# Like the real one, it finds nothing to lay out when no scenario left a picture.
cat >"$TREE/tools/screenshots/contact_sheet.py" <<'STUB'
import os
import sys

sys.exit(0 if any(name.endswith(".bmp") for name in os.listdir(sys.argv[1])) else 1)
STUB
: >"$TREE/resources/localization/en.ini"
: >"$TREE/artifacts/bin/Carbon.ScreenshotTool/release/Carbon.ScreenshotTool.dll"
: >"$TREE/server/bin/Carbon.Host/debug/Carbon.Host.dll"

# STUB_SERVER and STUB_CLIENT of a scenario say how its server and its captured client behave.
cat >"$TREE/bin/dotnet" <<'STUB'
#!/usr/bin/env bash
if [[ "$1" == */Carbon.Host.dll ]]; then
    echo "$$" >"$STUB_DIR/server.pid"
    for n in {1..70}; do echo "server line $n."; done
    [[ "${STUB_SERVER:-}" == noboot ]] && exit 3
    if [[ -n "${CARBON_OWNER_ACCOUNTS:-}" ]]; then
        echo generated-secret >"$STUB_DIR/owner password.txt"
        echo "      Created owner account $CARBON_OWNER_ACCOUNTS; its password is in $STUB_DIR/owner password.txt. Sign in, change it."
    fi
    echo "Carbon.Host ready"
    if [[ "${STUB_SERVER:-}" == abort* ]]; then
        # What the runtime writes when it is asked to.
        if [[ "${DOTNET_DbgEnableMiniDump:-}${DOTNET_DbgMiniDumpType:-}${DOTNET_EnableCrashReport:-}" == 111 ]]; then
            echo '{"payload":{}}' >"$DOTNET_DbgMiniDumpName.crashreport.json"
            echo dump >"$DOTNET_DbgMiniDumpName"
        fi
        # abort_late dies only once its client has given up.
        if [[ "$STUB_SERVER" == abort_late ]]; then
            for _ in {1..100}; do
                [[ -e "$STUB_DIR/client.left" ]] && break
                sleep 0.1
            done
        fi
        sleep 0.3
        kill -ABRT "$$"
    fi
    exec sleep 60
fi
env | grep '^CARBON_' >"$STUB_DIR/seen/$CARBON_USERNAME"
if [[ "$CARBON_USERNAME" == *_b ]]; then
    echo "companion line"
    : >"$STUB_DIR/companion.written"
    exec sleep 60
fi
echo "client line"
case "${STUB_CLIENT:-ok}" in
    ok)
        echo "[FrameStats] window"
        echo picture >"$CARBON_SCREENSHOT_PATH"
        ;;
    after_server)
        for _ in {1..100}; do
            kill -0 "$(cat "$STUB_DIR/server.pid")" 2>/dev/null || break
            sleep 0.1
        done
        exit 1
        ;;
    before_server)
        : >"$STUB_DIR/client.left"
        exit 1
        ;;
    fail)
        sleep 0.3
        exit 1
        ;;
esac
STUB
cat >"$TREE/bin/xvfb-run" <<'STUB'
#!/usr/bin/env bash
shift 3 # -a -s "<screen>"
exec "$@"
STUB
# capture.sh gives a companion its head start with sleep. Here that start ends when the companion has written what it got,
# not after a time: the captured client's stand-in is over at once, and the companion is stopped with it.
printf '#!/usr/bin/env bash\nreal_sleep=%q\n' "$(command -v sleep)" >"$TREE/bin/sleep"
cat >>"$TREE/bin/sleep" <<'STUB'
if [[ "$1" != until-companion-written ]]; then
    exec "$real_sleep" "$@"
fi
for _ in {1..600}; do
    [[ -e "$STUB_DIR/companion.written" ]] && break
    "$real_sleep" 0.1
done
mv -f "$STUB_DIR/companion.written" "$STUB_DIR/companion.used" 2>/dev/null
exit 0
STUB
chmod +x "$TREE/bin/dotnet" "$TREE/bin/xvfb-run" "$TREE/bin/sleep"

failures=0
fail() {
    echo "capture_test: $1" >&2
    failures=$((failures + 1))
}

OUTPUT=""
STATUS=0
capture() { # $1 = out folder relative to the tree or absolute, then KEY=VALUE words for the script; scenarios on stdin
    local out="$1"
    shift
    cat >"$TREE/scenarios.txt"
    # A failed scenario makes the script fail: what it says and leaves is what the cases judge.
    STATUS=0
    OUTPUT="$(cd "$TREE" && env HOME="$TREE/home" PATH="$TREE/bin:$PATH" STUB_DIR="$TREE" SCENARIOS="$TREE/scenarios.txt" \
        SKIP_BUILD=1 SERVER_ARTIFACTS="$TREE/server" COMPANION_HEAD_START=until-companion-written COMPANION_ENV= "$@" \
        tools/screenshots/capture.sh "$out" 2>&1)" || STATUS=$?
}

says() { [[ "$OUTPUT" == *"$1"* ]] || fail "$2: the output lacks '$1'"; }
silent_on() { [[ "$OUTPUT" != *"$1"* ]] || fail "$2: the output has '$1'"; }
has() { [[ -f "$TREE/$1" ]] || fail "$2: $1 is missing"; }
lacks() { [[ ! -e "$TREE/$1" ]] || fail "$2: $1 is there"; }

case_name="a server that aborts"
capture out <<<'dead | STUB_SERVER=abort | STUB_CLIENT=after_server'
says "[capture] dead: the server ended with signal ABRT (exit status 134), last log lines:" "$case_name"
says "server line 70." "$case_name"
says "server line 12." "$case_name"
silent_on "server line 11." "$case_name (only the last 60 lines)"
[[ "${OUTPUT%%client line*}" == *"server line 70."* ]] || fail "$case_name: the server's log does not come before the client's"
for kept in server.log client.log crashreport.json; do has "out/dead.$kept" "$case_name"; done
lacks out/dead.dmp "$case_name"

case_name="a server that dies just after its client"
capture out <<<'late | STUB_SERVER=abort_late | STUB_CLIENT=before_server'
says "[capture] late: the server ended with signal ABRT" "$case_name"

case_name="KEEP_DUMP=1"
capture out KEEP_DUMP=1 <<<'dead | STUB_SERVER=abort | STUB_CLIENT=after_server'
has out/dead.dmp "$case_name"

case_name="a client that fails while the server lives"
capture "$TREE/absolute" <<<'alive | | STUB_CLIENT=fail'
says "client line" "$case_name"
silent_on "the server ended" "$case_name"
silent_on "server line" "$case_name"
has absolute/alive.server.log "$case_name"
has absolute/alive.client.log "$case_name"
lacks absolute/alive.companion.log "$case_name"
lacks absolute/alive.crashreport.json "$case_name"

case_name="a failed scenario with a companion"
capture out <<<'pair | | STUB_CLIENT=fail CARBON_COMPANION=1'
has out/pair.companion.log "$case_name"

case_name="a server that ends before it is ready"
capture out <<<'boot | STUB_SERVER=noboot |'
says "[capture] boot: the server ended with exit code 3, last log lines:" "$case_name"
has out/boot.server.log "$case_name"

case_name="a run whose only scenario fails"
capture only <<<'alone | | STUB_CLIENT=fail'
says "[capture] failed: alone" "$case_name"
(( STATUS != 0 )) || fail "$case_name: the script succeeded"

case_name="KEEP_LOGS=1"
capture out KEEP_LOGS=1 <<<'good | |'
has out/good.server.log "$case_name"
has out/good.client.log "$case_name"

case_name="a scenario that succeeds"
for stale in server.log client.log companion.log crashreport.json dmp; do echo stale >"$TREE/out/good.$stale"; done
capture out <<<'good | |'
says "1 scenario(s) captured" "$case_name"
for kind in server.log client.log companion.log crashreport.json dmp; do lacks "out/good.$kind" "$case_name"; done

# Each kind of companion: what the scenario says, what the companion gets and what never reaches the captured client.
companion_gets() { # $1 = scenario client words, then the words its companion must have
    local words="$1" word
    shift
    rm -f "$TREE"/seen/*
    capture out <<<"kind | | $words"
    for word in "$@"; do
        grep -qxF -- "$word" "$TREE/seen/shots_kind_b" 2>/dev/null || fail "companion of '$words': it lacks $word"
    done
    if grep -q '^CARBON_COMPANION' "$TREE/seen/shots_kind" 2>/dev/null; then
        fail "companion of '$words': the captured client got a CARBON_COMPANION word"
    fi
}
companion_gets "CARBON_COMPANION_TRADE=request" CARBON_PLAYER_TRADE=request CARBON_CHARACTER=bartholomewvale
companion_gets "CARBON_COMPANION_MAIL=send" CARBON_MAIL=send
companion_gets "CARBON_COMPANION_DUEL=invite" CARBON_DUEL=invite
companion_gets "CARBON_COMPANION_JOURNEY=recall-seen" CARBON_CAPTURE_JOURNEY=recall-seen CARBON_AUTO_WALK=0,0
companion_gets "CARBON_COMPANION_PARTY=invite:aria" CARBON_PARTY=invite:aria
grep -q '^CARBON_RIFT=' "$TREE/seen/shots_kind_b" 2>/dev/null && fail "a party without a rift: the companion got CARBON_RIFT"
companion_gets "CARBON_COMPANION_PARTY=accept CARBON_COMPANION_RIFT=agree" CARBON_PARTY=accept CARBON_RIFT=agree
companion_gets "CARBON_COMPANION_FISHING=catch,shore" CARBON_CAPTURE_FISHING=catch,shore,again CARBON_AUTO_WALK=0,0
companion_gets "CARBON_COMPANION=1" CARBON_AUTO_WALK=1,0
grep -qE '^CARBON_(EQUIP_ARMOR|UI_PREVIEW)=' "$TREE/seen/shots_kind_b" 2>/dev/null && fail "a plain companion: it got armour or a title"
companion_gets "CARBON_COMPANION=1 CARBON_COMPANION_WALK=0,-1 CARBON_EQUIP_ARMOR=1 CARBON_COMPANION_TITLE=ascendant" \
    CARBON_AUTO_WALK=0,-1 CARBON_EQUIP_ARMOR=1 CARBON_UI_PREVIEW=title:ascendant
grep -qx 'CARBON_EQUIP_ARMOR=1' "$TREE/seen/shots_kind" || fail "the captured client lost its own CARBON_EQUIP_ARMOR"
rm -f "$TREE"/seen/*
capture out <<<'kind | | CARBON_WEATHER=clear'
[[ ! -e "$TREE/seen/shots_kind_b" ]] || fail "a scenario without a companion started one"

case_name="a scenario whose user is a listed owner"
rm -f "$TREE"/seen/*
capture out <<<$'boss | CARBON_OWNER_ACCOUNTS=shots_boss |\nguest | |'
grep -qx 'CARBON_PASSWORD=generated-secret' "$TREE/seen/shots_boss" 2>/dev/null || fail "$case_name: it does not sign in with the server's password"
grep -qx 'CARBON_PASSWORD=carbon123' "$TREE/seen/shots_guest" 2>/dev/null || fail "$case_name: another user lost the usual password"

if (( failures > 0 )); then
    echo "capture_test: $failures failure(s)" >&2
    exit 1
fi
echo "capture_test: self-test OK"
