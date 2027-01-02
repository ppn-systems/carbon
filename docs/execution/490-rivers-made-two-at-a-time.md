# 490 — Rivers made two at a time

> **Type:** perf
> **Scope:** engine/maps
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `engine/Carbon.Maps/Hydrology/Rivers/RiverRegionCache.cs`
> - `docs/adr/ADR-045-prewarm-road-sites-off-the-tick.md`
> - `tests/engine/Carbon.Maps.Tests/HydrologyCacheTests.cs`
> - `tests/engine/Carbon.Maps.Tests/RiverBuild*Tests.cs`
> - `docs/execution/490-rivers-made-two-at-a-time.md`

## Context

One explorer on new land starts nine river builds at once and takes the processor from everybody's tick. ADR-045 D5 caps such work at two for the other caches.

## Findings

- Verified: `RiverRegionCache.StartBuild` does one uncapped `Task.Run` for each missing region; `SitePrewarmer` and `UnderworldPrewarmer` are capped at two.
- Verified: `Prewarm` puts the `Lazy` into `_regions` before its build starts and skips a key that is there.
- Verified: the test `StopWithBuildsQueuedAndRunning` waits until all builds have begun and would hang with a cap.

## Tasks

1. At most two builds run at once; the nearest wanted region first.
2. A queued region that nobody pins any more is dropped from the queue and from `_regions`.
3. A tick that needs a queued region still builds it itself. Stopping waits for running builds and starts no other.
4. Tests: a cold three by three never has more than two builds running; unpinned while queued and pinned again, a region is built in the background; the changed stop test.

## Constraints

- Rivers are the same whatever the order of builds.
- The client uses the same cache: give the time of a first cold entry before and after.
- A dated note in ADR-045.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The worst tick while a player runs into new land, before and after, is in the PR.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests -c Release --filter "FullyQualifiedName~HydrologyCache"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Land made ahead of a journey, `ChunkWorld2D`, the clock (484).
