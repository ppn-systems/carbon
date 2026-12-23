# 40 — Measure the world tick and the client frame, and fix the largest costs

> **Type:** perf
> **Scope:** `engine`, `graphics`, `desktop/rendering`
> **Depends on:** none. Runs in parallel with 33 (`desktop/Carbon.Desktop.Networking`, `desktop/Carbon.Desktop.Hud`), 37 (`Directory.Packages.props`), 39 (`docs/art`) and later 38 (`engine/Carbon.Items`, `engine/Carbon.Economy`, `server/Carbon.Application/World`).
> **Declared paths:**
> - `tools/benchmarks/**`
> - `engine/Carbon.Simulation/**`, `engine/Carbon.Physics/**`, `engine/Carbon.AI/**`, `engine/Carbon.Creatures/**`, `engine/Carbon.Maps/**`, `engine/Carbon.Combat/**`, `engine/Carbon.Prediction/**`
> - `graphics/**`
> - `desktop/Carbon.Desktop.Rendering/**`, `desktop/Carbon.Desktop.VectorArt/**`
> - `server/Carbon.Application/World/Replication/**`
> - `tests/engine/**`, `tests/graphics/**`, `tests/desktop/Carbon.Desktop.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/performance.md`, `docs/README.md`

## Context

The owner wants better performance. Allocation on hot paths is already guarded; time is not. This prompt finds out where time goes before it changes anything.

## Findings

- Verified: `tools/benchmarks` holds three micro-benchmarks (movement, spatial grid, delta batch). None covers a whole tick, AI, collision, replication for many observers, chunk streaming or terrain drawing.
- Verified: `TickAllocationHarness` in `Carbon.Host.Tests` steps a real `AuthoritativeWorld` with players and monsters and reports wall time per tick.
- Verified: `tools/screenshots/graphics_perf.txt` with `CARBON_FRAME_STATS=360` gives CPU time and draw calls for eight scenes. `docs/art/graphics-quality.md` states a baseline of 9 to 12 draws and 2.7 to 5.1 ms p50 on llvmpipe.
- Verified: PR carbon#308 already reduced allocations, batching cost and AoI queries, so the easy gains may be gone.
- Suspected: replication cost grows with observers times entities when many players stand together. Measure 1, 50 and 200 players, spread out and in one place.

## Tasks

1. Measure on `master`: tick time (p50, p99) for the player counts above, with a breakdown by system, and frame time and draw calls for the eight scenes.
2. Fix the largest costs that you can prove, up to three on the server side and up to three on the client side. Order them by time saved, not by ease.
3. Add a benchmark for each path you change, and one for a whole populated tick.
4. Write `docs/performance.md`: how to measure, the present numbers with the machine they come from, and the next candidates that you did not take.

## Constraints

- Same behaviour: world generation, simulation results, packets and pixels do not change. Prove it with the existing determinism and replication tests, and with identical captures for a drawing change.
- Wrong result to avoid: a gain that is inside the noise. Compare `master` and the branch on the same machine, interleaved, at least three runs each, and report the spread.
- Wrong result to avoid: a faster average with a worse p99.
- No quality preset, view distance, tick rate, spawn count or send rate is lowered to gain speed.
- No new dependency, no unsafe code where a span does, no allocation budget raised, and no threading change to the world tick.
- A cost whose fix lies outside `Declared paths`, such as `AuthoritativeWorld.TickAndAoi.cs`, goes into `docs/performance.md` as a candidate with its numbers. It is not a blocker.
- If nothing worth changing is left on one side, say so with the numbers and deliver the benchmarks.
- Stay strictly inside `Declared paths`; any other required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR has before and after tables for tick and frame with p50, p99, spread and bytes per operation.
- [ ] Each fix names its measured share of the tick or frame before the change.
- [ ] Every new benchmark runs with `--job dry`.
- [ ] `docs/performance.md` exists and is linked from `docs/README.md`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*' --job dry
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- HUD widgets, networking, persistence and start-up time.
