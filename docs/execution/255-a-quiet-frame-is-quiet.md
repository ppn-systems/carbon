# 255 — A quiet frame is quiet

> **Type:** perf
> **Scope:** desktop, tools
> **Depends on:** 225
> **ADR:** none
> **Declared paths:**
> - `desktop/**` (only where the measurement finds an allocation on the loop thread)
> - `graphics/**` (the same)
> - `engine/**` (the same, only code the client calls on its loop thread)
> - `tools/screenshots/frame-budgets.json`, `tools/screenshots/check_frame_stats.py`, `tools/screenshots/smoke_scenes.txt`, `tools/screenshots/README.md`
> - `tests/desktop/**`, `tests/graphics/**`, `tests/engine/**`

## Context

CI draws four scenes and fails when the quietest window of 120 frames allocates more than its budget per frame. The same tree gives figures that jump:

| Scene (budget) | Figures of ten runs on 2026-12-25 |
| :--- | :--- |
| `lush_plains` (100) | 0, 0, 78, 79, 80, 89, **118**, **141** |
| `smoke_night` (110) | 0, 0, 67, 69, 80, 82, 85, 87 |
| `smoke_fight` (110) | 1, 1, 1, 2, 2, 85 |
| `smoke_pair` (10) | 0, 0, 0, 3 |

Two approved pull requests that touch neither scene were stopped by the bold figures (runs 51757153178 and 51757990948). A single run shows windows like 525, 206, 206, 118 one after another. Eighty bytes times 120 frames are about 9.6 kB in a window that lasts about one second: this looks like one piece of 9 to 12 kB that somebody allocates every second or so on the loop thread, and like others that fade in the first seconds. The faster the runner, the shorter the window, and the more it is chance which windows are hit.

So the standing rule (ADR-043, performance-aot: a frame allocates nothing in steady state) is broken by something, the budget of 100 hides it, and chance decides whether a pull request may land.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, find it, do not guess.** Measure which call allocates on the loop thread in the quiet scenes after the first ten seconds, for windows long enough to hit every periodic event (at least 60 s for each of `lush_plains`, `smoke_night`, `smoke_fight`, at noon and at night). An `EventPipe`/`dotnet-trace` allocation trace, or a temporary per-phase counter in `FrameStatsSampler` that you do not commit, are both fine. The pull request names each source with bytes and period.
- **D2, remove it at its source**: reuse, cache, or do the work only when its input changed. Not by moving it to another thread, and not by lengthening its period.
- **D3, what may stay** is what a player's act or the server's news causes (a chunk arrives, a window opens), not what time causes. List what stays and why.
- **D4, the guard gets sharp.** When the periodic sources are gone, `bytes` of all four scenes becomes 10 as for `smoke_pair`. The guard keeps judging the quietest window after the first; if the figures of ten runs in a row on this machine need more windows to be free of chance, take more frames for that scene and give the cost in seconds (at most 10 s for all scenes together).

## Tasks

1. The measurement on the current master, with the table of sources.
2. For each source a test with `AllocationProbe` that is red on the old code, then the repair.
3. The guard and its budgets, ten smoke runs in a row with their figures in the pull request, five of them with the machine under load (four busy loops), five without.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111); no cache that outlives its input, no pool where one reused field does.
- The pictures stay the same.
- Never skip or loosen the guard, never raise a budget.
- Zero warnings, no suppression, no new package.
- Stay strictly inside `Declared paths`; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The table of sources before and after is in the pull request.
- [ ] Ten smoke runs in a row are green with the new budgets.
- [ ] Each repaired source has a test that is red on the old code.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/screenshots/check_frame_stats.py --self-test
tools/screenshots/smoke.sh
tools/ci/verify.sh --merge-master
```

## Out of scope

- CPU time, draw calls and vertices; the allocations of loading, of windows and of the start scene; other threads.
