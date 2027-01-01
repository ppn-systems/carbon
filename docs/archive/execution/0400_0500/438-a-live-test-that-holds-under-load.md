# 438 — A live test that holds under load

> **Type:** test
> **Scope:** `tests/desktop/Carbon.Desktop.Tests/Live`
> **Depends on:** nothing. Prompts 435 (`server/`) and 436 (`app/`, `desktop/`) may run beside this one
> **Declared paths:**
> - `tests/desktop/Carbon.Desktop.Tests/Live/`, and the fakes in `tests/desktop/Carbon.Desktop.Tests/Fakes/` that these tests use
> - `tools/ci/test-seconds.json`
> - `docs/execution/438-a-live-test-that-holds-under-load.md`, `docs/archive/execution/0400_0500/`

## Context

`LanDoorLiveTests.OpenWorld_BothLieDown_AndBothSeeTheMorning` failed on two branches on 2027-01-01 and passed each time it ran alone. A test that fails now and then makes every red run doubtful and can hide a real fault of sleeping in a shared world.

## Findings

- Reported by the executor of 434: it failed once in the full gate with "the ground here takes no bed", then passed 12 of 12 times alone.
- Reported by the executor of 435: in the CI run on 99a393231 it ended on a wait of 30 seconds, and the step passed its limit of three minutes; then 10 of 10 alone, five of them under load. The two failures may have two causes.
- Verified: `PlaceABedAsync` takes 90 frames of the test's own client as the time a server needs to answer. Frames are not time: under load they pass while the server has not ticked.
- Verified: it asks for the next site while the answer for the one before may still come, and it cannot tell a refusal from silence.
- Reported: the step that runs the live tests takes 117 to 161 seconds of 180.

## Tasks

1. Make each failure happen at will: slow the server, the client or the machine, and say which wait ends first and what the server had answered by then. Read the log of the red CI run.
2. Repair the cause in the test: wait for what the server says or shows, a placed bed or a refusal, and not for a number of frames. Look at the other waits of `Live/` for the same fault and repair those that have it.
3. Should the cause be in the product and not in the test, stop at the evidence and open a blocker issue.
4. Say where the time of the live tests goes, and take out what waits for nothing.

## Constraints

- No longer limit, no second try of a failed test, no skipped test and no weaker assertion. A longer wait alone is no repair.
- Nothing outside the tests changes.
- The plausible wrong result: a condition that is true before the answer has come, so that the test passes without a bed.

## Definition of done

- [ ] The pull request shows each of the two failures made at will before the change, and the same conditions passing after it.
- [ ] The test passes 20 times in a row under load, and the whole of `Live/` three times.
- [ ] The time of the live tests before and after is given, and it did not grow.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release --filter "FullyQualifiedName~Carbon.Desktop.Tests.Live."
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Sleeping, the local network and the building of beds as the player has them.
- The limit of the CI step.
