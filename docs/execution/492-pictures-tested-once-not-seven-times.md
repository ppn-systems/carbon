# 492 — Pictures tested once, not seven times

> **Type:** test
> **Scope:** tests/desktop
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `tests/desktop/Carbon.Desktop.Tests/SmithStageShots.cs`
> - `tests/desktop/Carbon.Desktop.Tests/SmithStagePictureTests.cs`
> - `docs/execution/492-pictures-tested-once-not-seven-times.md`

## Context

The slowest test of the repository takes 133 to 163 s, 7 to 8 % of the desktop suite, and every pull request waits for that suite.

## Findings

- Verified: `SmithStagePictureTests.Draw_EveryItemAtEveryMoment_StaysInsideTheStage` calls `SmithStageShots.Forge` and `Repair`, which make a new effect for every draw: about 400 items, 11 moments, 7 draws.
- Verified: each new effect holds a fresh `StageItem`, whose `Show` rasterizes, cuts, carves and traces the item; the same object shown the same item again skips that.
- Verified: drawing itself is cheap.

## Tasks

1. Keep one effect for each outcome and item across the moments. Every item, moment and outcome is still checked.
2. Show that the test still fails when a painter draws outside the stage.

## Constraints

- No item, moment or outcome is left out. Reused state must not hide a fault of a first draw: keep one fresh effect for each item at its first moment.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The duration before and after is in the PR, from the same machine; expected is about 20 s or less.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~SmithStagePicture"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Product code, the other tests, the workflow.
