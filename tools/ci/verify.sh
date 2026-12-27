#!/usr/bin/env bash
# Runs every solution build and test step declared in .github/workflows/ci.yml (without CI-only job/no-build
# flags; the long suites in several processes, tools/ci/shards.py), from a clean build output, and stops at the first
# failure. Use it before every push so a PR is
# never red for a reason a local run could have caught. Two CI jobs are not repeated here: "Test PostgreSQL stores"
# (docs/technical/persistence.md) and "Debug build and drawn frame" (tools/screenshots/README.md), of which only the self-test of
# the capture script runs: it needs no build and no display.
#
#   tools/ci/verify.sh                 # verify the working tree as it is
#   tools/ci/verify.sh --merge-master  # verify HEAD merged onto the latest origin/master (what GitHub tests)
#
# --merge-master builds in a throwaway worktree, so the current checkout is never touched. A merge conflict
# is reported as a failure: merge origin/master into your branch and resolve it first.
set -euo pipefail

REPO_ROOT="$(git rev-parse --show-toplevel)"
WORKFLOW="$REPO_ROOT/.github/workflows/ci.yml"
MERGE_MASTER=0

for arg in "$@"; do
    case "$arg" in
        --merge-master) MERGE_MASTER=1 ;;
        -h|--help) sed -n '2,13p' "$0"; exit 0 ;;
        *) echo "verify: unknown argument '$arg'" >&2; exit 2 ;;
    esac
done

if ! command -v dotnet >/dev/null 2>&1 && [ -x "$HOME/.dotnet/dotnet" ]; then
    export PATH="$HOME/.dotnet:$PATH"
fi

# A suite that ci.yml gives to the planner is built and then run by it, as one job; another step of the same suite
# keeps its filter, or it would run the whole suite a second time.
mapfile -t STEPS < <(python3 -I - "$WORKFLOW" <<'PY'
import re
import sys

lines = open(sys.argv[1], encoding="utf-8").read().splitlines()
planned = re.compile(r"\s*run:\s*python3 -I tools/ci/shards\.py run (\S+\.slnx)(.*)")
plain = re.compile(r"\s*run:\s*dotnet (build|test) (\S+\.slnx)(.*)")
suites = {match[1] for match in map(planned.match, lines) if match}
steps = []
for line in lines:
    if match := planned.match(line):
        excluded = "".join(f" --exclude {name}" for name in re.findall(r"--exclude (\S+)", match[2]))
        steps += [f"dotnet build {match[1]} -c Release", f"python3 -I tools/ci/shards.py run {match[1]}{excluded}"]
    elif match := plain.match(line):
        kept = re.search(r' --filter "[^"$]*"', match[3]) if match[1] == "test" and match[2] in suites else None
        steps.append(f"dotnet {match[1]} {match[2]} -c Release{kept[0] if kept else ''}")
print("\n".join(dict.fromkeys(steps)))
PY
)
if [ "${#STEPS[@]}" -eq 0 ]; then
    echo "verify: no 'run:' steps of a solution found in $WORKFLOW" >&2
    exit 2
fi

WORK_DIR="$REPO_ROOT"
CLEANUP=""
if [ "$MERGE_MASTER" -eq 1 ]; then
    git -C "$REPO_ROOT" fetch -q origin master
    WORK_DIR="$(mktemp -d "${TMPDIR:-/tmp}/carbon-verify.XXXXXX")"
    CLEANUP="$WORK_DIR"
    trap 'git -C "$REPO_ROOT" worktree remove --force "$CLEANUP" >/dev/null 2>&1 || true' EXIT
    git -C "$REPO_ROOT" worktree add -q --detach "$WORK_DIR" origin/master
    if ! git -C "$WORK_DIR" -c user.name=verify -c user.email=verify@localhost merge -q --no-edit "$(git -C "$REPO_ROOT" rev-parse HEAD)"; then
        echo "verify: FAILED — HEAD does not merge cleanly onto origin/master:" >&2
        git -C "$WORK_DIR" diff --name-only --diff-filter=U >&2
        exit 1
    fi
    echo "verify: testing HEAD $(git -C "$REPO_ROOT" rev-parse --short HEAD) merged onto origin/master $(git -C "$REPO_ROOT" rev-parse --short origin/master)"
fi

cd "$WORK_DIR"
rm -rf artifacts
echo "verify: tools/screenshots/capture.sh --self-test"
if ! tools/screenshots/capture.sh --self-test; then
    echo "verify: FAILED at: tools/screenshots/capture.sh --self-test" >&2
    exit 1
fi
for step in "${STEPS[@]}"; do
    echo "verify: $step"
    # A failing test prints its message and stack: a failure that does not come back is read from this run.
    logger=""
    case "$step" in
        "dotnet test "*) logger="-warnaserror -v quiet -nologo --logger 'console;verbosity=minimal'" ;;
        "dotnet build "*) logger="-warnaserror -v quiet -nologo" ;;
    esac
    # shellcheck disable=SC2086 # each step is a plain command line made from ci.yml
    if ! eval "$step $logger"; then
        echo "verify: FAILED at: $step" >&2
        exit 1
    fi
done

echo "verify: OK — all ${#STEPS[@]} CI steps passed"
