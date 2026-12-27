# 355 — The desktop builds in Debug

> **Type:** fix
> **Scope:** desktop, graphics, ci
> **Depends on:** 353 part 1 (merged)
> **ADR:** none
> **Declared paths:**
> - `desktop/**`, `graphics/**` (only what a Debug build refuses)
> - `.github/workflows/ci.yml` (the job "Debug build and drawn frame")
> - `tools/ci/**` (only if a guard of the workflow asks for it)

## Context

`dotnet build` of the desktop client in Debug fails on master: `WorldGameplayScene.cs` uses `GLEnum` inside `#if DEBUG` without its `using`. Debug is what an IDE builds, so nobody can start the client from one. CI builds only the host in Debug (`ci.yml`, "Build the host in Debug"), so nothing told.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

- **D1.** The client builds in Debug with zero warnings, and a Debug client draws a frame without an error of its own Debug-only code.
- **D2.** The CI job that builds the host in Debug builds the client in Debug too. It must not become the longest job of the run; give its time before and after. Read ADR notes and comments on the jobs before you change one.
- **D3.** Code that only a Debug build holds stays small: where such a block does more than call one method, move it into a type of its own that every build compiles, so the Release build finds the next fault of this kind.

## Tasks

1. Show the failure on master. Search `desktop/`, `graphics/`, `engine/`, `server/` and `tests/` for every `#if DEBUG` and `[Conditional("DEBUG")]`, and build all of them in Debug once.
2. D1 and D3, then D2.

## Constraints

- No change of what a Release build does or draws. No suppression.
- One `dotnet` command at a time.

## Definition of done

- D1 to D3 hold. Reverting the fix turns the CI job red (show it by a local run of its command).

## Verification

- The Debug build of the client and of the host, `tests/Carbon.Architecture.Tests.slnx`, the desktop tests of the files you touch, and `tools/ci/verify.sh --merge-master` once at the end.

## Out of scope

- Other settings of the Debug build, new diagnostics.
