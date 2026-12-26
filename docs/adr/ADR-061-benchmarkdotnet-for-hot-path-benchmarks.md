# ADR-061: BenchmarkDotNet for Hot-Path Benchmarks

- **Date**: 2026-12-05
- **Status**: Accepted
- **Scope**: `tools/benchmarks/`, `Directory.Packages.props`, `.github/workflows/ci.yml`

## Context

The `performance-aot` skill says hot-path changes are measured before and after, with BenchmarkDotNet for
serialization, math and ECS iteration (`.claude/skills/performance-aot/SKILL.md`, "Measuring & Verification"). The
repository had no benchmark project, so that rule could not be followed. AGENTS.md rule 5 asks for an ADR before a new
framework comes in.

## Decision

- **D1 — BenchmarkDotNet, dev-only.** `BenchmarkDotNet` is pinned once in `Directory.Packages.props` and referenced
  only by `tools/benchmarks/Carbon.Benchmarks`. No contracts, engine, graphics, server or desktop project references it,
  so it never ships in the server or client.
- **D2 — Placement.** `tools/benchmarks/Carbon.Benchmarks` (an `Exe`, not AOT or trimmed) with its own
  `tools/benchmarks/Carbon.Benchmarks.slnx`, next to `tools/balance-sim`. It uses public APIs of `contracts/` and
  `engine/` only; benchmarks never need production code changes.
- **D3 — First benchmarks.** `[MemoryDiagnoser]` on: one `MovementSystem.Update` tick over 1,000 and 10,000 entities;
  `SpatialHashGrid2D` AoI queries (`QueryCellRadius`, `QueryAoiDiff`, a cross-cell `Update`); `EntityDeltaBatch`
  serialize and deserialize, the hottest S2C packet.
- **D4 — CI builds, never runs.** `ci.yml` builds `Carbon.Benchmarks.slnx` so the benchmarks keep compiling with zero
  warnings. Results on shared CI runners are too noisy to gate on, so benchmarks run locally
  (`tools/benchmarks/README.md`).
- **D4, note (2026-12-26, prompt 298):** `ci.yml` no longer builds `Carbon.Benchmarks.slnx` by itself; the job "Analyze"
  builds the benchmarks as part of `Carbon.slnx`, still without running them.

## Alternatives Considered

- **Stopwatch loops in xUnit tests** — no warm-up, no statistics and no allocation numbers; `tests/shared/AllocationProbe.cs`
  already covers "allocates zero bytes" assertions, not timing.
- **Running benchmarks in CI with thresholds** — rejected for noise (D4); can be revisited with dedicated hardware.

## Consequences

- Hot-path PRs can quote before/after numbers from a shared, reviewed harness.
- CI build time grows by one small project.
- Benchmark classes must stay unsealed (a BenchmarkDotNet requirement), unlike the sealed-by-default rule elsewhere.
