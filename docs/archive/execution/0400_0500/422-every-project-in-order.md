# 422 — Bring the remaining projects under the area guard

> **Type:** refactor
> **Scope:** `desktop`, `graphics`, `server`
> **Depends on:** 420 (merged). Prompts 421 and 423 run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop/`, `desktop/Carbon.Desktop.VectorArt/`, `desktop/Carbon.Desktop.Ui/`, `desktop/Carbon.Desktop.Abstractions/`, `desktop/Carbon.Desktop.Audio/`
> - `graphics/`, `server/`
> - `tests/desktop/`, `tests/graphics/`, `tests/server/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tests/`, `tools/`: only `using` lines and names that a move forces
> - `docs/adr/ADR-220-*.md`
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/422-every-project-in-order.md`, `docs/archive/execution/0400_0500/`

## Context

`AreaDependencyTests` keeps two areas of one project from naming each other (ADR-215, ADR-216, ADR-217). It covers every project of the engine, three of the client, and of the server only what stands under `Carbon.Application.World`. Everything else can grow pairs unseen.

## Findings

- Verified by a text scan, not by the guard; extension calls and nested types are missing:
  - `Carbon.Application`, its areas beside `World`: 4. `Achievements`, `Commands` and `Data` each with `World`, one file one way; `Chat` with `World`, 4 files each way through `SystemNotices`.
  - `Carbon.Desktop.VectorArt` 13, most through the root files, `Compiled`, `Rendering` and `Animation`; single types stand wrong, such as `VectorArtHash`, `HitFlash`, `ShadeRamp`, `ItemShapePainter`.
  - `Carbon.Host` 4, `Carbon.Desktop` 3 (`MenuFlow`, `ProfileName`), `Carbon.Desktop.Abstractions` 3 (`IConnectionStatus`, the text of a duration), `Carbon.Desktop.Audio` 3, `Carbon.Desktop.Ui` 1 (`UiMetrics`).
  - `Carbon.Graphics.Audio` 4 (`AudioBus`), `Carbon.Graphics.OpenGL` 2, `Carbon.Graphics.Batching` 1. The other graphics projects were not scanned.
  - `Carbon.Abstractions` and `Carbon.Handlers` none.
- Verified: the guard handles one nesting per project, and `Carbon.Application` needs two, its own areas and those under `World`.
- Suspected: files in a project's root namespace count as an area in the scan, but the guard may not count them.

## Tasks

1. Write ADR-220, status Proposed: every project of `engine/`, `server/`, `desktop/` and `graphics/` is in the guard, so that a project left out fails it; what a file in a project's root namespace counts as; what stands for shared types and composition in the projects that need them; and that the two levels of `Carbon.Application` are both held. Keep it to what ADR-215 to ADR-217 do not say yet.
2. Bring the projects into the guard with their measured pairs, then break them, one pair or one group with the same cause per commit, and shorten the list in the same commit. `Carbon.Application` first, `VectorArt` last.
3. Delete the lists that are empty, those of earlier prompts included, if the guard works without them.

## Constraints

- Moves and dependencies only. No pixel, sound, text, packet, saved row, order of start or stop of the server, or error text changes. No golden image or hash is written again.
- The plausible wrong result: a step of the host's start or stop that runs at another moment because its class changed its owner. Where no test holds the order, write one first and see it pass on the old code.
- The files under `server/Carbon.Application/Data/` keep every table, key, codec and `SchemaVersion`. A type whose name or namespace takes part in what is stored does not move; check that first.
- Accounts, passwords, sign-in and permissions: only `using` lines change there.
- No allocation is added on a tick, a packet or a frame, and no interface where there was a direct call on them.
- Move a misplaced piece first; a narrow interface only when no move is right, with its reason in one line. No forwarding type, no copy under the old name, no partial file as a split.
- No new edge between projects and no new project. No rule or list of another project is loosened.
- `Carbon.Desktop.Hud` belongs to prompt 423: change only names there.
- A pair that needs a change of behaviour stays in a list; the pull request names it and says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] ADR-220 exists, status Proposed, and the code follows it.
- [ ] A project of the four layers that is left out of the guard fails a test that names it.
- [ ] The pull request states per project the pairs when the guard first measured them and at the end, and a reason for each pair left.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What takes `IWorldSession` or `IWorldReadModel` (prompt 423 and its successor), and classes with many parameters.
- Faults you find on the way: list them in the pull request, do not repair them.
