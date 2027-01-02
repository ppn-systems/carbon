# 484 — A world clock that keeps time

> **Type:** fix
> **Scope:** server/runtime
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `server/Carbon.Runtime/Lifecycle/Ticking/**`
> - `server/Carbon.Runtime/Lifecycle/LocalWorld/WorldPause.cs`
> - `server/Carbon.Runtime/Lifecycle/Operations/ServerStatusReporter.cs`
> - `server/Carbon.Runtime/Composition/Steps/TickStep.cs`
> - `docs/adr/ADR-003-native-aot-backend-and-desktop-architecture.md`
> - `tests/server/Carbon.Host.Tests/WorldTickHostedRunnerTests.cs`
> - `tests/server/Carbon.Host.Tests/WorldPauseTests.cs`
> - `tests/server/Carbon.Host.Tests/OperatorStatusTests.cs`
> - `tests/server/Carbon.Host.Tests/WorldClock*Tests.cs`
> - `docs/execution/484-a-world-clock-that-keeps-time.md`

## Context

The server's ticks start late under load, lost ones are not made up, and the rate is not exactly 30 a second. Players see it as small corrections while they run.

## Findings

- Verified: `WorldTickRunner.RunAsync` waits on a `PeriodicTimer` of 1/30 s, has no catch-up, and goes on on the shared thread pool.
- Verified: `TickStatistics` times the step only, so a late start is invisible, and `Lost` can be hidden by surplus ticks.
- Verified: a tick without a packet moves no input, while `MovementSystem.Integrate` still lets the body coast a full step, so a surplus tick puts the server ahead and the client is corrected forward.
- Suspected: the timer cuts its period to 33 ms, about 30.3 ticks a second, one surplus tick every 3.3 s. Your first test settles it. The other faults are real either way.

## Tasks

1. Tick n is due at start + n/rate on a monotonic clock through `TimeProvider`.
2. After a stall catch up at most five ticks, drop the rest and count them in `Lost`. A paused world builds up no debt.
3. One dedicated thread runs the loop; worlds are not ticked on several threads.
4. The report also says how late ticks start, and the operator's status shows it.
5. Tests with fake time: 60 s give 1800 ticks; a stall of 150 ms is made up; one of 2 s catches up five and reports the rest lost; with every pool thread blocked ticks go on.

## Constraints

- Catching up replays no input: the first tick takes all that is queued and the others coast. Say so in the code and the PR; do not promise that a stall leaves no correction.
- It also runs on Windows for local worlds: the average rate must hold there, single ticks may jitter.
- Add a dated note to ADR-003, which names the timer.
- Find the readers of `TickReport` before you change its shape.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The measured rate over a minute of real time is within 0.1 % of 30, before and after in the PR.
- [ ] Stopping the server and pausing a local world end the loop as quickly as before.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~WorldTickHostedRunner"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- One input a tick, client prediction, extrapolating a missing input, `WorldTickOrder`, river builds (490).
