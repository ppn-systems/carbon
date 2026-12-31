# 428 — World drawing that asks for less

> **Type:** refactor
> **Scope:** `desktop/rendering`
> **Depends on:** 425 (merged). Prompts 426 (the HUD) and 429 (`Carbon.Desktop`) may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/`
> - `desktop/Carbon.Desktop.Abstractions/World/Ports/`: a new narrow port, or a member moved to one
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/428-world-drawing-that-asks-for-less.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-111 D3 and D6 ask that a class of the client is handed what it uses. The HUD is being brought there by prompts 423 to 427. About 60 files of `Carbon.Desktop.Rendering` still take `IWorldReadModel` and stand on `WideSessionPortAllowlist.txt`.

## Findings

- Reported by a text scan: most of these files use one to four members. `ChunkWorld`, `LocalPlayerInterpolatedPosition` and `RemoteEntities` are asked for most. `LocalActorPresenter` uses 15, `ActorFooting` 12, `NameplateLayout` 10.
- Verified by the review of PR #954: every feature port of `MultiplayerSession` is one object for the life of the session, and its views are the session itself.
- Reported by PR #956: `RemoteActorPresenter.cs` still draws figures and shots in about 340 lines, because its helpers `ActorFooting`, `Sighting`, `SeenAngler` and `HeldItemLight` take the read model.
- Reported by PR #952: `AreaDependencyTests` reads the project only below `World`. With `World` as one area beside the others it had five pairs.

## Tasks

1. Hand the helpers, painters and presenters the views and features they read, one folder per commit, from the leaves up. Shorten the list in the same commit.
2. Then the passes and the composition. A class that hands ports out to many others may keep the session; name it apart in `WideSessionPortTests` with its reason.
3. Once its helpers ask for less, take the drawing of figures out of `RemoteActorPresenter` where that leaves two classes with one job each.
4. Read `Carbon.Desktop.Rendering` also with `World` as one area, as ADR-220 D4 does for the application, and break the pairs it shows. Correct the line on this project in the Consequences of ADR-220.

## Constraints

- What a player sees stays the same: no pixel, order of drawing, light or timing changes. No golden image, fingerprint or budget is written again.
- The plausible wrong result: a value kept from an earlier frame, world or character. Hold the port or take it with the call, never the answer.
- Another: more work per frame. No interface call that was not there per tile, per actor or per particle, no closure, no boxed struct. Where a loop reads a member once before it starts, it still does.
- Another: a frame or context record that carries all ports again. At most seven parameters; a method that would need more has more than one job.
- Name a parameter after what it answers (`terrain`, `combat`), not `world`.
- No test loses an assertion, and no stand-in proves less than before.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No file of `Carbon.Desktop.Rendering` stands on `WideSessionPortAllowlist.txt`, or the pull request gives the reason for each that does.
- [ ] The project is held at both levels without a pair.
- [ ] The allocation tests of the frame pass with their budgets unchanged.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop.Hud` and `Carbon.Desktop`: prompts of their own.
- Faults you find on the way: list them in the pull request, do not repair them.
