# 224 — A server that dies in a capture says why

> **Type:** fix
> **Scope:** tools, ci
> **Depends on:** 132, 189
> **ADR:** none
> **Declared paths:**
> - `tools/screenshots/capture.sh`
> - `tools/screenshots/smoke.sh`
> - `tools/screenshots/*.sh` (new parts)
> - `tools/screenshots/README.md`
> - `.github/workflows/ci.yml`
> - `tools/ci/verify.sh`

## Context

The CI job "Debug build and drawn frame" of run 51715872228 failed once: the Debug server wrote `Carbon.Host ready`, then the shell printed `Aborted (core dumped)`, and no client ever connected. Nobody can say why. `capture.sh` reads the server's log only when the server does not start; afterwards `cleanup` deletes the folder with the log. 48 local starts with the same variables did not abort once, and the repeated job was green.

`capture.sh` also holds a chain of five branches, one per kind of companion (trade, mail, duel, party, plain); each cuts its variable out of the scenario line, builds the companion's variables and waits.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- When a scenario fails, the script asks first whether the server still lives. If it is gone, it says so with the exit code or signal and prints the last 60 lines of its log before the client's.
- Every failed scenario leaves `<name>.server.log`, `<name>.client.log` and the companion's log beside where its picture would be. A scenario that succeeds leaves none. Old ones of the same name go before the run, like the picture.
- The Debug server of a capture runs with the runtime's own crash report (`DOTNET_DbgEnableMiniDump=1`, `DOTNET_DbgMiniDumpType=1`, `DOTNET_EnableCrashReport=1`, `DOTNET_DbgMiniDumpName` in the work folder). The report (JSON, stacks of all threads) is kept beside the logs; the dump itself only when `KEEP_DUMP=1`.
- The CI job uploads the logs and the report with the pictures, kept for seven days. Nothing is uploaded that holds a password or token: check what the logs and the report contain, and name it in the pull request.
- The companion's kinds stand in one table: variable, the companion's own variables, nothing else. The scenario format does not change.

## Tasks

1. A self-test beside the script, in the way of the other tools (`scope.py`, the audits: `--self-test`), run where theirs are run: a stand-in for the server that aborts after "ready", and a client that fails while the server lives; both red on the old script. It needs no build and no display.
2. The change, then the table.
3. Kill a real Debug server with SIGABRT during a capture and show the output in the pull request.

## Constraints

- `shellcheck` clean; the script still runs with a relative and an absolute output folder, with `SKIP_BUILD=1` and with `SERVER_ARTIFACTS`.
- A green run prints what it prints today, and takes no longer.
- No new dependency. Zero warnings and no suppression.
- The rules of `tools/ci` hold: `actionlint` and `zizmor` stay green, actions stay pinned as they are.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The self-test exists and its cases fail when the rule they cover is broken; say how you tried it.
- [ ] The pull request shows the output of the killed server.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
shellcheck tools/screenshots/*.sh
tools/screenshots/smoke.sh artifacts/smoke
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Finding the abort itself.
- The scenarios and the screenshot tool.
