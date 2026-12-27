# Tick and frame performance

How to measure the server tick and the client frame, what they cost, and what is worth looking at next.

## How to measure

Run one measurement at a time on an idle machine. To compare a change, run `master` and the branch alternately on the
same machine, at least three times each, and report the spread. A difference smaller than that spread is not a result.

**Server tick** (p50, p99, mean and bytes per tick for 1, 50 and 200 players, spread out and together):

```bash
CARBON_TICK_TIMING=1 CARBON_TICK_TIMING_FILE=$PWD/tick.txt \
  dotnet test -c Release tests/server/Carbon.Host.Tests --filter TickTimingReport
```

The test does nothing unless `CARBON_TICK_TIMING` is `1`. It runs 600 ticks to fill the world, then times 900.
Players are god mode and walk a small circle. "Spread" places them 3,072 units apart in rows of 15, "together" 32 units
apart in rows of 10. The pet case gives each of 200 spread players one pet out; `--filter PetTickTests` times 200
players standing together with and without pets.

**Hot paths in isolation:** `tools/benchmarks` ([its README](../../tools/benchmarks/README.md)). `WorldTickBenchmarks`
runs the engine tick of a populated world, without replication and the other server systems.

`WorldCollisionBenchmarks` times a push and a ray, in the open and among the walls of a village. A ray in the open runs
at one of two speeds (about 365 or 430 ns where this was seen), fixed for a process by how the JIT lays it out, so
compare with `--launchCount 3` or more and read the medians.

**Client frame** (CPU time and draw calls for eight scenes):

```bash
GRAPHICS_QUALITY=high SCENARIOS=tools/screenshots/graphics_perf.txt tools/screenshots/capture.sh out
```

Each scene prints one `[FrameStats]` line per 120 frames. Ignore the first line of a scene: it includes loading.

## Client frame budgets

`CARBON_FRAME_STATS=n` keeps a capture running for `n` frames, and the client prints a line per 120 of them:

```text
[FrameStats] scene=.. frames=120 cpu_ms avg=.. p50=.. p95=.. max=.. wall_ms p50=.. p95=.. alloc_B_per_frame=.. draws_per_frame avg=.. max=.. vertices_per_frame avg=.. max=.. gen0_total=..
```

- `draws_per_frame`: draw calls of the graphics device.
- `vertices_per_frame`: vertices those calls drew (the indices of an indexed draw).
- `alloc_B_per_frame`: bytes allocated on the main thread.
- `cpu_ms`: update and render time. It depends on the machine, so no budget holds it.

`tools/screenshots/smoke.sh` draws the scenes of `smoke_scenes.txt` and `check_frame_stats.py` judges them against
[`frame-budgets.json`](../../tools/screenshots/frame-budgets.json): draw calls and vertices of the last window, bytes of the
quietest window after the first. A budget for draws or vertices is the highest of the measured runs plus a fifth, rounded
up; the budget for bytes is 10 in every scene, since a quiet frame allocates nothing. A change that needs more spends
less, or raises the number in the same pull request with the reason. One more draw call does not cross a fifth: the whole-frame tests (`WorldFrameAllocationTests`,
`HudFrameAllocationTests`) hold the exact draw-call ceiling and zero bytes for a still world and HUD.

An outlined letter costs two quads, its edge and its face, at every UI scale and text scale, and a plain letter costs
one. The edge is baked into the font atlas when the fonts are ([ADR-146](../adr/ADR-146-a-letter-with-its-edge.md)), so it
costs load time and texture memory, not frame time.

## Numbers

### Server tick

A tick has 33.3 ms at 30 Hz. Before and after monsters far from everybody started to think every fourth tick
([ADR-112](../adr/ADR-112-thinking-rate-of-distant-monsters.md)), measured on a cloud container: 4 vCPU Intel Xeon at
2.10 GHz, 15 GB RAM, Linux, .NET SDK 10.0.405. Three interleaved runs of each side, range across the runs, in
milliseconds. "Before" is `master` at `f3d3166` with the same test files.

| Players | p50 before | p50 after | p99 before | p99 after | Mean before | Mean after | Bytes per tick before / after |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0.16–0.17 | 0.12 | 0.22–0.33 | 0.15–0.24 | 0.17 | 0.12 | 82 / 82 |
| 50 spread | 11.1–11.3 | 8.3–8.5 | 13.1–13.5 | 10.6–12.7 | 11.2–11.4 | 8.5–8.7 | 666 / 665 |
| 50 together | 0.61–0.62 | 0.53–0.97 | 0.79–0.92 | 0.69–1.45 | 0.62–0.63 | 0.53–0.92 | 55 / 53 |
| 200 spread | 18.8–19.9 | 16.0–16.5 | 21.4–35.4 | 19.4–20.1 | 19.0–21.1 | 16.1–16.5 | 622 / 616 |
| 200 spread, pets | 19.0–21.5 | 16.2–16.8 | 21.6–29.5 | 18.9–22.0 | 19.1–21.8 | 16.3–17.1 | 620 / 614 |
| 200 together | 3.3–3.4 | 3.2 | 4.3–6.3 | 4.0–4.2 | 3.3–3.5 | 3.2–3.3 | 42 / 40 |
| 200 together, pets | 5.7–5.8 | 5.6–5.8 | 7.3–9.2 | 7.0–10.3 | 5.8–5.9 | 5.7–6.8 | 20 / 23 |

With 200 spread players the p99 is inside the budget on this machine, before and after. The one `master` run at 35.4 ms
is the only one above it. The rows with players together are within noise.

Where the mean tick of 200 spread players goes, one instrumented run of each side, in milliseconds:

| Part | Before | After |
| :--- | ---: | ---: |
| AI behaviour | 8.3 | 4.2 |
| Movement | 4.6 | 3.7 |
| Entity collision | 1.5 | 1.3 |
| Replication | 1.1 | 0.9 |
| Monster brain (attacks and positioning) | 0.24 | 0.17 |
| Whole tick | 22.1 | 15.7 |

The parts not listed are smaller than 0.1 ms or were not timed.

ADR-112 changes where unseen monsters are, so the messages the server sends are not identical any more. Over 1,200
ticks (1 player, 50 together, 50 spread, 8 walking):

- With the rate switched off, every message was identical byte for byte to `master`.
- With it on, 50 together was identical. In the other three some monsters differed: they or a neighbour had thought
  less often while nobody was within 1,024 units. A difference reaches a monster that was never that far when a
  neighbour stands somewhere else and no longer pushes it; this was traced for one pair, not for every monster.

### A body's last word said again

A body that changed and then stayed quiet is told again 3 and 15 ticks later
([ADR-169](../adr/ADR-169-what-others-see-of-you.md) D6). Bytes sent per second and player by the real sinks, 50 players
together on connections that only count, 3,600 ticks after 900 of warm-up, on a cloud container. The frames sent are the
same with and without the repeats.

| What the 50 players do | Without | With | Added |
| :--- | ---: | ---: | ---: |
| Walk all the time | 37,554 | 38,033 | 479 (1.3 %) |
| Walk 6 s, stand 3 s | 32,979 | 33,631 | 652 (2.0 %) |
| Walk 2 s, stand 2 s | 39,627 | 40,169 | 542 (1.4 %) |
| Walk 1 s, stand 1 s | 44,664 | 45,084 | 420 (0.9 %) |
| Stand all the time | 16,439 | 16,950 | 511 (3.1 %) |

### Monsters by a budget around each player

What [ADR-118](../adr/ADR-118-monster-spawning-by-budget.md) changed, on a cloud container with 4 vCPU. "Before" is
`master` at `f2b74ce7`, where only the first 64 players had monsters around them.

One spawner scan, run every 15 ticks (`WorldTickBenchmarks`, `SpawnerScan`, `--job short`):

| Players | Before | After |
| :--- | ---: | ---: |
| 1 | 1.8 µs | 3.7 µs |
| 50 together | 22 µs | 86 µs |
| 50 spread | 482 µs | 176 µs |
| 200 together | 26 µs | 467 µs |
| 200 spread | 871 µs, 2,618 monsters | 214 µs, 2,396 monsters |

The whole server tick (`TickTimingReport`), in milliseconds, the median of three runs of each side taken in turn:

| Players | Mean before | Mean after | p99 before | p99 after |
| :--- | ---: | ---: | ---: | ---: |
| 1 | 0.14 | 0.12 | 0.26 | 0.24 |
| 50 spread | 10.8 | 9.0 | 16.7 | 12.9 |
| 50 together | 0.69 | 1.46 | 1.2 | 2.3 |
| 200 spread | 15.9 | 13.5 | 19.1 | 18.3 |
| 200 spread, pets out | 16.7 | 11.9 | 21.0 | 14.4 |
| 200 together | 4.7 | 6.3 | 6.3 | 7.8 |

Runs on this machine differ by up to a third, so read small differences as none. Players standing together cost more
than before because their areas now hold up to three budgets.

Without a world total, 200 spread players had about 13,900 monsters and a tick took 53 ms with resting monsters.
Resting saves little by itself, because most of a budget stands near enough to matter. `worldBudget` 3,000 keeps the
number of monsters near what the old spawner held; with 4,000 one run also stayed within the old cost, with less room to
spare.

A scan reads one monster in eight afresh and goes by the position it kept for the others; before it removes one it reads
it again.

### Exploring and standing outdoors

What the tick pays when players travel or stand outdoors, which `TickTimingReport` does not show. Three interleaved runs
of each side, range across the runs, on a cloud container with 4 vCPU. "Before" is `master` at `6a1dc9d`. Everything
except the two benchmarks was timed with a throwaway console harness, not with a test in the tree.

| Case | Before | After |
| :--- | ---: | ---: |
| Room comfort, 200 players standing apart on open ground, per tick | 2.5–3.8 ms, 200 scans | 0.022–0.030 ms, 0 scans |
| The same with a wall placed far away every tick | 3.2–4.7 ms, 200 scans | 0.095–0.13 ms, 0 scans |
| One player walking into new land, per chunk crossing, median | 7.8–7.9 ms | 7.7–8.1 ms |
| The same, p95 | 32–33 ms | 15–16 ms |
| The same, worst of 100 | 57–89 ms | 24–31 ms |
| One crossing with 200 others resident (9,884 chunks, no terrain generation) | 3.0–3.9 ms, 68 KB | 0.16–0.17 ms, 0.3 KB |
| River cache after 200 players in one square and 160 lookups far away | 105–106 MB | 79 MB |
| Importing 20,000 stored deltas | 3.1–3.6 s, 1,558 MB allocated | 46–54 ms, 31 MB |

| Benchmark (`--job short`, range of three means) | Before | After |
| :--- | ---: | ---: |
| `ChunkGenerationBenchmarks.PopulateChunk` | 0.80–1.00 ms, 0 B | 0.88–1.03 ms, 0 B |
| `ChunkStreamingBenchmarks.CrossOneChunk` | 2.9–4.5 ms, 68.48 KB | 0.20–0.25 ms, 294 B |

- `PopulateChunk` and the median crossing did not change: the ranges overlap.
- Of a crossing with 200 others, building the resident snapshot only when it is read saved about 1 ms and 68 KB, and the
  keeper hint about 1.8 ms.
- Sites are resolved on the thread pool ahead of the player ([ADR-114](../adr/ADR-114-landmark-sites-ahead-of-the-player.md)),
  so the background work costs CPU that the tick no longer does.
- The river cache now counts a region shared by several players once. The price: a region that no player is near, but
  that something still samples (a village's residents), can be trimmed and built again on the tick. In the river case
  above, 0–2 of 80 such samples rebuilt a region (none before).

### Chunks baked ahead of the view

Before (`master` at `980ccdb`) and after the terrain renderer baked chunks ahead of the view, within 2 ms a frame. A
throwaway harness, not in the tree, drew **the terrain pass alone** on a cloud container with 4 vCPU (software OpenGL,
Mesa llvmpipe under Xvfb, 1920×1080): seed 1337, fixed paths of 3,600 frames at 180 units a second, three interleaved
runs of each side, range across the runs, in milliseconds, without the first second. "Wall" stands on a chunk corner and
places or removes a wall every second, told to the renderer as a session tells it. No hardware GPU was measured. The
coast, plains and village runs predate the water of prompt 279 and the air of prompt 280; the wall runs do not.

| Path | Build | p50 before | p50 after | Worst before | Worst after |
| :--- | :--- | ---: | ---: | ---: | ---: |
| Coast | ReadyToRun | 3.70–3.72 | 3.91–3.95 | 31.5–33.0 | 10.6–10.9 |
| Coast | tiered JIT | 3.66–3.79 | 3.95–4.03 | 41.8–43.4 | 41.6–42.9 |
| Plains | ReadyToRun | 4.00–4.04 | 4.44–4.57 | 26.1–28.6 | 13.4–60.8 |
| Plains | tiered JIT | 4.13–4.18 | 4.56–4.70 | 32.4–35.6 | 37.8–43.2 |
| Village | ReadyToRun | 3.93–4.05 | 4.47–4.53 | 14.7–15.1 | 8.5–9.5 |
| Village | tiered JIT | 4.09–4.14 | 4.66–4.85 | 18.4–19.4 | 12.4–17.8 |
| Wall | ReadyToRun | 4.33–4.38 | 4.37–4.82 | 36.6–50.0 | 9.3–13.6 |
| Wall | tiered JIT | 4.37–4.43 | 4.37–4.64 | 61.4–65.8 | 36.2–38.7 |

- ReadyToRun has no compilation at first use, as the AOT release. In a tiered JIT build the slowest coast frame is the
  first compilation of a baker method (34 ms), which baking ahead moves to another frame and cannot shorten.
- The 60.8 ms plains frame baked nothing.
- On a walk the draw calls took 0.1–0.5 ms longer in most series, with about 0.4 ms between runs of one build. Both
  sides issued the same 15,972 draws and 741,131,649 indices over a walk, and `Prepare` cost 2–4 µs at the median. That
  more meshes are resident in a software OpenGL is a guess, not a finding.
- No frame after the first second baked a chunk that was not baked ahead. It costs bakes of chunks that are never seen:
  72 instead of 32 a minute on the coast, 248 instead of 236 with the wall, never more than 2 in a frame there (4 before).

### What the weather leaves

Wet ground, puddles, fresh snow and the marks on them (prompt 304). `master` at `9f7e8db` against the branch, three
alternating runs each of `graphics_perf.txt` on High at 1280×720, one cloud container with software OpenGL.

| Scene | cpu p50 base / branch (ms) | draws | vertices base / branch | bytes | chunk bake base / branch (ms) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| day | 7.3–9.1 / 8.1–8.3 | 14 / 14 | 71,384–71,675 / 71,371–71,983 | 0 / 0 | 5.37–5.51 / 5.60–6.07 |
| rain | 12.8–13.0 / 13.6–15.1 | 17 / 17 | about 453,460 / 456,320 | 0 / 0 | 6.14–6.40 / 6.83–7.88 |
| village | 9.5–10.7 / 10.2–10.6 | 14 / 14 | about 139,835 / 139,835 | 0 / 0 | 7.93–8.32 / 8.29–8.43 |

A chunk holds the same vertices as before (38,879, 29,842 and 52,628 in the three scenes). The bake figure is taken
while the client starts, so it holds the compiling of the new methods: 16 chunks baked 40 times over in a warm test cost
1.36–1.38 ms each on the base and 1.40–1.42 ms on the branch.

At 1920×1080 the whole-frame test (`The_marks_of_the_weather_stay_in_their_budget_and_allocate_nothing`) holds the
marks to 1,200 quads over the same ground gone dry, one more draw call at most and no byte. With four players running
over the snow their prints may bring the marks to 1,800 quads (prompt 338).

### A land that keeps the weather

One wind, hanging cloth, wet shine and prints in sand and mud (prompt 338). `master` at `76c1ff86` against the branch,
three alternating runs each of `graphics_perf.txt` on High at 1280×720, one cloud container with software OpenGL. Each
figure is the range of the median window of the three runs.

| Scene | cpu p50 base / branch (ms) | draws | vertices base / branch |
| :--- | :--- | :--- | :--- |
| abyss | 12.2–12.8 / 12.2–12.7 | 16 / 16 | about 35,700 / 35,800 |
| day | 12.9–13.6 / 13.1–13.4 | 16 / 16 | about 71,600 / 71,400 |
| dusk | 21.4–22.2 / 22.4–23.1 | 20 / 20 | 452,900 / 452,900 |
| night | 21.9–22.3 / 21.9–22.6 | 20 / 20 | 452,900 / 452,920 |
| rain | 19.3–19.4 / 20.7–21.5 | 19 / 19 | 456,220 / 456,150 |
| village | 14.6–14.9 / 15.2–15.4 | 16 / 16 | 140,450 / 140,460 |
| village_night | 16.8–17.7 / 17.4–17.6 | 18 / 18 | 152,590 / 152,590 |
| water | 12.7–13.1 / 12.8 | 17–18 / 17–18 | 51,200–53,800 / 52,100–52,500 |

The terrain shader does more for each pixel (the shine of wet paving, the swing of cloth). A software driver runs that on
the CPU, which shows in rain (1.4 to 2.1 ms) and less in the villages and at dusk; no scene draws more calls, and the
vertices of a chunk are the same in number and size.

### The drawing of shapes

`ShapeDrawingBenchmarks` before and after the drawing of shapes was split (prompt 322): range of three alternating runs
of each side on one cloud container with 4 vCPU, mean times, nothing allocated on either side. The armed hero is the one
case that got slower.

| Change | Armed hero (µs) | Twenty monsters (µs) | Wood of forty trees (µs) | A chunk's details, baked (µs) |
| :--- | :--- | :--- | :--- | :--- |
| Shapes in parts, before → after | 11.5–11.7 → 11.9–12.4 | 85.7–86.5 → 83.1–85.2 | 504–515 → 451–473 | 37.2–39.4 → 34.7–35.6 |

### Client start

Before (`master` at `6a1dc9d`) and after the client stopped decoding sounds, compiling vector art and building its
session in front of the window. Release, not AOT-published, on a cloud container (4 vCPU Intel Xeon, software OpenGL
under Xvfb, OpenAL on its null device). Three interleaved runs of each side, range across the runs, in milliseconds from
process start. Timing lines were added for the runs and are not in the tree. "Menu" starts normally; "world" signs in
automatically against a local server.

| Point | Before | After |
| :--- | ---: | ---: |
| First frame, menu (boot splash) | 1,660–1,789 | 809–1,021 |
| Title screen, menu (after the splash) | 1,800–1,836 | 1,392–1,438 |
| First frame, world (title screen) | 1,727–2,116 | 1,067–1,205 |
| Longest frame on the first world entry | 731–788 | 518–581 |

What took the time before, on `master` (three runs):

| Part | Time | Thread before | Now |
| :--- | ---: | :--- | :--- |
| Runtime start to `Main` | 123–153 | main | unchanged |
| `Main` to the load event: session (about 340), window and OpenGL | 520–610 | main | session on a worker |
| Sound effects decoded and uploaded (130 clips) | 746–819 | main | decoded on workers |
| World entry: vector art compiled | 231–306 | main | on a worker from start |
| World entry: rest of the scene load | about 130 | main | unchanged |
| World entry: first rendered frame | 399–438 | main | unchanged |

The first rendered world frame is now the largest part of world entry. It is in `desktop/Carbon.Desktop.Rendering`.
All sounds are in about 1.1–1.4 s after process start; a sound asked for earlier is silent.

### Earlier measurements

Everything below was measured on another cloud container: 4 vCPU Intel Xeon at 2.80 GHz (KVM), 15 GB RAM, Linux, .NET SDK 10.0.405, software
OpenGL (Mesa llvmpipe under Xvfb). Compare runs on one machine only; a desktop CPU and a GPU give different numbers.

#### Spatial lookups

Three interleaved runs of each side, range across the runs, in milliseconds.

| Players | p50 before | p50 after | p99 before | p99 after | Mean before | Mean after | Bytes per tick (both) |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0.35–0.54 | 0.23–0.36 | 0.68–0.79 | 0.33–0.61 | 0.37–0.51 | 0.23–0.35 | 81 |
| 50 spread | 44.9–56.7 | 16.3–27.8 | 73.8–87.7 | 26.1–42.0 | 49.6–58.2 | 17.0–27.6 | 666 |
| 50 together | 1.18–2.09 | 1.10–1.85 | 2.36–2.96 | 2.21–3.13 | 1.43–2.14 | 1.28–1.89 | 54 |
| 200 spread | 97.9–116.4 | 35.9–43.3 | 152.5–154.9 | 59.4–73.9 | 100.5–112.0 | 36.8–44.3 | 623 |
| 200 together | 9.76–10.37 | 5.75–8.56 | 12.69–13.40 | 10.04–12.50 | 9.08–9.94 | 6.53–7.99 | 42 |

The 50-together rows are within noise: no gain there. 200 spread players exceeded the tick budget on that machine.

#### Benchmarks

Two interleaved rounds of each side with `--job short`, range of the two means. Short jobs are noisy: read them as sizes,
not as exact figures. No benchmark allocates.

| Benchmark | Before | After |
| :--- | ---: | ---: |
| `SpatialHashGridRegionBenchmarks`, radius 1 cell | 166–250 ns | 74–87 ns |
| `SpatialHashGridRegionBenchmarks`, radius 10 cells | 14.1–14.5 µs | 1.2–1.4 µs |
| `WorldCollisionBenchmarks.ResolveCircle` | 1.06–1.32 µs | 0.50–0.72 µs |
| `WorldCollisionBenchmarks.Raycast` | 2.75–3.07 µs | 2.47–2.48 µs |
| `WorldCollisionBenchmarks.PeekTile` | 31–35 ns | 30–32 ns |
| `WorldTickBenchmarks`, 1 player | 0.40–0.74 ms | 0.29–0.38 ms |
| `WorldTickBenchmarks`, 50 together | 0.49–0.59 ms | 0.32–0.44 ms |
| `WorldTickBenchmarks`, 50 spread | 44.9–50.0 ms | 19.7–24.0 ms |
| `WorldTickBenchmarks`, 200 together | 0.96–1.71 ms | 0.45–0.51 ms |
| `WorldTickBenchmarks`, 200 spread | 63–110 ms | 24.0–29.7 ms |

#### What the tick was spent on

One instrumented run of 200 spread players before the changes (95–113 ms, about 3,550 entities and 3,350 AI brains):
AI behaviour 52–56 ms (of it circle overlap queries 44 ms and raycasts 11 ms), replication 22 ms, movement 13–17 ms,
entity collision 5–6 ms.

#### What changed

Mean tick at 200 spread players, each step added to the one before, same three interleaved runs:

| Step | Mean (ms) | Saved | Share of the original tick |
| :--- | ---: | ---: | ---: |
| Before | 100.5–112.0 | | |
| Spread hashes for spatial cells and chunk keys | 73.4–77.2 | about 30 ms | 28 % |
| Occupancy bitmask: region queries skip empty cells | 43.2–46.1 | about 31 ms | 29 % |
| Packed prop collision circles | 36.8–44.3 | about 4 ms | 4 % |

The last step is inside the spread at 200 players. It is outside it at 1 player (mean 0.49–0.55 to 0.23–0.35 ms) and at
50 spread players (31.7–34.6 to 17.0–27.6 ms).

- The default .NET hash of a 64-bit key is the XOR of its two halves. Cell and chunk keys pack two coordinates into one
  word, so 40,000 cells shared 256 hash codes and lookups walked long chains.
- A target search covers a few hundred cells, most of them empty. One bit per cell, 64 cells to a word, lets a query
  visit only the occupied ones, in the same row-major order as before.
- Circle collision copied every whole prop to read its centre and radius.

Simulation results are unchanged: every message the server sent over 1,200 ticks (1 player, 50 together, 50 spread) was
identical byte for byte before and after.

#### Client frame

CPU time per frame (`cpu_ms`, update and render) at High quality, range across three interleaved runs of `master` and of
this work; seven for the two villages. The client reports p50 and p95, not p99.

| Scene | p50 before (ms) | p50 after (ms) | p95 before (ms) | p95 after (ms) | Draw calls (both) | Allocated per frame (both, B) |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| day | 14.0–16.5 | 13.2–16.4 | 19.4–22.7 | 17.3–20.8 | 14 | 7,759–7,863 |
| dusk | 32.5–33.1 | 31.3–31.8 | 39.2–42.8 | 39.3–39.8 | 20 | 1,504 |
| night | 29.3–33.8 | 32.0–33.4 | 36.3–41.7 | 38.5–41.2 | 20 | 1,504–1,505 |
| rain | 31.4–34.4 | 29.4–34.7 | 38.0–45.0 | 37.5–42.2 | 20 | 1,504 |
| water | 13.5–15.8 | 12.8–14.3 | 19.1–22.6 | 18.2–19.8 | 15.5–15.7 | 9,585–11,529 |
| village | 15.7–19.7 | 15.7–20.2 | 20.3–26.5 | 22.3–29.5 | 14 | 7,791 |
| village_night | 25.9–31.4 | 24.1–30.2 | 31.7–41.1 | 30.4–38.9 | 18 | 1,504–1,506 |
| abyss | 13.3–15.3 | 14.3–15.9 | 19.6–22.2 | 20.4–22.4 | 14.2–14.3 | 11,527–11,533 |

No scene moved outside the spread. The village median of seven runs is higher after (18.3 against 16.9 ms p50); the
ranges overlap and no rendering code changed.

Nothing on the client was changed, because nothing measured was worth it. Instrumented runs of `master`:

| Scene | `glDrawElements` | Composite `glDrawArrays` | Buffer upload | Our managed world passes, apart from GL draws |
| :--- | ---: | ---: | ---: | :--- |
| day | 4.4 ms (13 calls) | 3.0 ms (1 call) | 0.07 ms | about 0.5 ms |
| village_night | 6.5 ms (17 calls) | 3.4–3.5 ms (1 call) | 0.18 ms | about 1 ms or less each |

The frame is draw calls executed by the software rasterizer: the light map and composite pass is the largest (6 ms of a
day frame, 16–18 ms at night), then terrain (2–4 ms). A machine with a GPU needs its own measurement before any
rendering work.

#### Hitches while exploring and gathering

Single slow frames on the client, measured on a cloud container (4 vCPU, software OpenGL, 1280x720, Release client,
default quality) with temporary probes that are not in the repository: a walker that turns when blocked, a hit on the
nearest prop every 20 frames, and 4,000 made-up explored chunks. Three interleaved runs of `master` and of the change.
"Worst" is the slowest CPU frame of a run, p95 the median of the 120-frame windows, bytes the mean per frame on the
loop thread. These four runs do not yet have the HUD closure fix below, which takes about 480 B off each frame.

| Scene | Worst before (ms) | Worst after (ms) | p95 before (ms) | p95 after (ms) | Bytes before | Bytes after |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| walking, plains | 42–66 | 27–32 | 10.7–13.3 | 12.5–12.8 | 4,898–6,640 | 3,491–3,589 |
| walking, desert | 40–60 | 37–49 | 9.1–12.5 | 11.9–12.2 | 1,476–9,052 | 3,041–6,673 |
| gathering | 21–24 | 17–23 | 10.0–11.5 | 9.5–14.0 | 1,419–2,018 | 619–640 |
| 4,000 explored chunks | 28–46 | 17–22 | 10.2–10.5 | 10.1–12.7 | 74,624–74,637 | 564–637 |

The walker does not take the same route twice (4 to 18 chunk borders a run), so the walking rows compare loosely. The
p95 of walking can rise: the frames that used to load nothing after a border now load one chunk each.

- A hit on a tree rebuilt the terrain meshes around it (62 bakes in a gathering run, none after).
- Crossing a border generated 9 chunks in a frame (17 diagonally), 22–47 ms in isolation. Now the outer ring arrives
  one chunk a frame: usually 2–4 ms a frame, with single frames up to 17 ms.
- The explored map was serialized on the frame every 8 seconds: 15.8 MB and 4–14 ms at 1,000 chunks, 62 MB and
  15–27 ms at 4,000. Now the frame takes under 1 ms and 1 KB at 4,000.
- The 7.7–11.5 KB per frame of the table above is that save averaged over a window. Without it a quiet scene
  allocated 544–690 B per frame, from a closure in the HUD's resources and one callback; now 64–150 B on average.
  What still allocates in steady state is deserialization on the network thread (Nalix and the packet formatters).

### Cost that grows over a long run

Measured on a cloud container (Linux, Release) with throwaway harnesses, before and after prompt 95:

| What | Before | After |
| :--- | ---: | ---: |
| 800 villagers in 100 places nobody is near, AI, movement and collision, ms per tick | 14.6–17.6 | 0.05–0.10 |
| Visibility of one observer with 188 entities in view and nobody leaving, µs (five runs) | 7.0–7.1 | 5.9–6.2 (one run at 9.8) |
| Stats packets of a sprinting player, per 30 ticks | 30 | 3 |
| Reads of the chunk table at start, with six worlds | 6 | 1 |

A trap anywhere makes the siege step walk every actor. With 800 villagers, 200 monsters and one trap that walk is
about 8 µs per tick, so it was left as it is.

### Load bots over the real protocol

`tools/load-bots` ([its README](../../tools/load-bots/README.md)) plays 50 accounts against a host it starts itself:
walking, attacking, chatting and reconnecting for 5 minutes, the first 60 s left out. First results, on a cloud
container with 4 vCPU Intel Xeon at 2.80 GHz, 15 GB RAM, Linux, .NET SDK 10.0.405, workstation GC, SQLite, the bots
and the host on the same machine, two runs of 5 minutes:

| Figure | Range over the runs |
| :--- | ---: |
| Tick p50 | 1.9–2.0 ms |
| Tick p99 | 3.9–4.3 ms |
| Slowest tick | 8–12 ms |
| Ticks over 33.3 ms | 0 |
| Sent to each client | 38–39 KiB/s |
| Received from each client | 2.5–2.6 KiB/s |
| Server memory, after warm-up to end | 325 MiB (+18.3% to +18.8%) |

Both runs passed: 50 registrations, 238 entries of which 188 reconnects, no refusal and no lost connection.

Memory is still climbing when a 5-minute run ends, so its growth sits close below the 20% the run fails at. One run of
10 minutes shows where it goes: 264 MiB at 1 minute, 335 MiB at 5, then level at 358–360 MiB from 6.5 minutes to the
end (+18.5% after its 2-minute warm-up; tick p99 4.1 ms, 437 reconnects, passed).

The bots stand near the town they arrive in, so this is the cost of 50 players together, not spread out, and the
bytes are those of players who all see each other. The bots' own frames run on the same four cores. The server's
limits per address were lifted for the bots. In shorter and earlier runs a client request now and then never
completed, which fails a run.

## Next candidates, not taken

| Candidate | Measured cost | Why not taken |
| :--- | :--- | :--- |
| Replication of players standing together (`SpatialAoiTracker`, `PlayerObservationStep`) | about 4 ms of a 7–9 ms tick at 200 together; 22 ms of the 200-spread tick before these changes | Server files outside the paths of this work |
| AI behaviour of the monsters that still think | 4.2 ms of a 15.7 ms tick at 200 spread | The budget is met |
| Movement of every entity | 3.7 ms of the same tick | The budget is met |
| Monster steering raycasts and navigation clearance | about 11 ms at 200 spread before the spatial changes | Fewer rays would change monster behaviour; needs its own measurement and proof |
| Entity collision broadphase and pairs | 5–6 ms at 200 spread | Smaller than the three taken |
| GPU cost of the light map and composite passes | 6–18 ms of a frame on software OpenGL | Not measurable here as a GPU cost |
| World tick on several threads | the tick uses one of the machine's cores | Changes the threading model: needs an ADR |
