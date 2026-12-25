# 179 — One clock for every test, and two tests that no longer depend on luck

> **Type:** test
> **Scope:** `tests`, `server/Carbon.Host`
> **Depends on:** 152, 118, 119, 135 (on master); 157 lands while you work
> **ADR:** none
> **Declared paths:**
> - `tests/**`
> - `server/Carbon.Host/Program.cs`
> - `server/Carbon.Host/Lifecycle/TerminationSignal.cs`
> - `.claude/skills/testing-style/SKILL.md`

## Context

A test that reads the wall clock passes or fails with the hour. That has happened: `KillRewardAllocationTests` failed in CI only when a run met the warning of a world boss at ten to the hour, and prompt 152 gave the allocation harness a clock of its own (`tests/shared/TickClock.cs`). What it left:

- 38 private classes derive from `TimeProvider` in `tests/` (28 in `Carbon.Host.Tests`, 10 in `Carbon.Desktop.Tests`), under fifteen names, most of them the same five lines. Two move `GetTimestamp` with the time, the others leave it on the machine's clock, which is a trap for code that measures a duration.
- 24 files of `Carbon.Host.Tests` build an `AuthoritativeWorld` without a clock, so that boss schedule, season, blood moon, weather and trader stock follow the real day.
- About 120 lines in `tests/` read `DateTimeOffset.UtcNow`, `DateTime.UtcNow` or `TimeProvider.System`. `TraderRestockTests` (111, 124) compares such a time with a clock of its own.
- `HydrologyCacheTests.StopBackgroundBuilds_WithBuildsQueuedAndRunning_…` failed once under load: it expects that not all 49 background builds are done before the stop, which is a race with the scheduler, and it listens to `TaskScheduler.UnobservedTaskException`, which every test of the process can raise.
- `HostSignalShutdownTests` failed once under load. A likely cause is in the product: `Program.cs` declares the registration of `TerminationSignal` after the stores, so it is disposed before them, and a second SIGTERM in that moment ends the process with 143 while the stores close. Another is the test's: `FreeTcpPort` and `FreeUdpPort` release a port that another process can take before the host binds it.

Counts were taken on `f6a9ab0f`; branches merged since have added some. Search again.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `tests/shared/ManualClock.cs` (`Carbon.Testing.ManualClock`) is the one clock a test moves by hand: a start in the constructor with a fixed default, `Now`, `Advance(TimeSpan)`, and a timestamp that moves with the time. `tests/desktop/Carbon.Desktop.Tests/Fakes/ManualClock.cs` moves there. `TickClock` stays for worlds that run many ticks. A clock that ends every wait at once (`SkippingTime` in `SocialServiceTests`) becomes the second shared type, because its job is another one. All private copies go.
- Every `AuthoritativeWorld` and `WorldDirectory` in a test gets a clock. A fixture that runs ticks takes `TickClock` or `ManualClock`, and its start is chosen so that no scheduled event falls into the test, unless the event is what it tests.
- `UtcNow` and `TimeProvider.System` stay only where the test talks to a real process, a real file time, a real database clock or measures a duration for a report. Those places are listed by file in the guard below, each with its reason.
- A guard in `Carbon.Architecture.Tests` refuses in `tests/`: a class deriving from `TimeProvider` outside `tests/shared`, a world built without a clock, and the three real-clock reads outside the list. Its message names the shared clocks.
- `HydrologyCacheTests`: the builds wait at a gate that the test holds (an elevation or build hook the production code already takes, or an internal one that costs nothing), so that a known number runs, a known number waits, and the stop is tested without a race. The exception check asks the network's own tasks and not the process.
- `TerminationSignal` is registered before the stores are opened and is disposed last, so that a second signal while they close changes nothing. The test asks for its ports with sockets it keeps open until the host is started where that is possible; otherwise it tries again with new ports when the host's log says that a port is taken. A test sends the second signal after the final save has begun and expects exit code 0.
- No production behaviour changes but the lifetime of that registration.

## Tasks

1. `ManualClock` and the moves of the desktop tests, one commit; then the server tests in groups by feature.
2. Worlds without a clock, one commit for each group.
3. The guard, last, with its list.
4. The two tests with their causes, one commit each; run each 30 times in a row, alone and while another suite runs, and report the result.
5. `testing-style` names the shared clocks and says that a world in a test always has one. It also says that store tests run against PostgreSQL when `CARBON_TEST_POSTGRES` is set, which it denies today.

## Constraints

- An assertion keeps its meaning. When a test only passed because of the real clock, say so in the pull request and make it test what its name says.
- No test is skipped, deleted or weakened. The number of tests does not go down.
- Zero warnings, no new package.
- Other branches edit these test files at the same time. Keep each edit to the lines of the clock, do not reorder or reformat, and merge `origin/master` often.
- Stay strictly inside `Declared paths`; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No private `TimeProvider` in `tests/`, no world without a clock, and the guard fails for each of the three (shown in the pull request).
- [ ] Host and Desktop suites pass with the machine's clock faked to 17:49:51 and 23:59:50 UTC (`faketime`, or an environment that allows it; say so if none does).
- [ ] Both tests pass 30 times in a row under load.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Splitting test files, new test doubles for sinks (prompt 171), the CI workflow.
