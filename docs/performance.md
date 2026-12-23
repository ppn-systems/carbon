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
Players are god mode and stand still. "Spread" places them 3,072 units apart in rows of 15, "together" 32 units apart in
rows of 10.

**Hot paths in isolation:** `tools/benchmarks` ([its README](../tools/benchmarks/README.md)). `WorldTickBenchmarks`
runs the engine tick of a populated world, without replication and the other server systems.

**Client frame** (CPU time and draw calls for eight scenes):

```bash
GRAPHICS_QUALITY=high SCENARIOS=tools/screenshots/graphics_perf.txt tools/screenshots/capture.sh out
```

Each scene prints one `[FrameStats]` line per 120 frames. Ignore the first line of a scene: it includes loading.

## Numbers

Measured on a cloud container: 4 vCPU Intel Xeon at 2.80 GHz (KVM), 15 GB RAM, Linux, .NET SDK 10.0.405, software
OpenGL (Mesa llvmpipe under Xvfb). Compare runs on one machine only; a desktop CPU and a GPU give different numbers.

### Server tick

Three interleaved runs of each side, range across the runs, in milliseconds. A tick has 33.3 ms at 30 Hz.

| Players | p50 before | p50 after | p99 before | p99 after | Mean before | Mean after | Bytes per tick (both) |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0.35–0.54 | 0.23–0.36 | 0.68–0.79 | 0.33–0.61 | 0.37–0.51 | 0.23–0.35 | 81 |
| 50 spread | 44.9–56.7 | 16.3–27.8 | 73.8–87.7 | 26.1–42.0 | 49.6–58.2 | 17.0–27.6 | 666 |
| 50 together | 1.18–2.09 | 1.10–1.85 | 2.36–2.96 | 2.21–3.13 | 1.43–2.14 | 1.28–1.89 | 54 |
| 200 spread | 97.9–116.4 | 35.9–43.3 | 152.5–154.9 | 59.4–73.9 | 100.5–112.0 | 36.8–44.3 | 623 |
| 200 together | 9.76–10.37 | 5.75–8.56 | 12.69–13.40 | 10.04–12.50 | 9.08–9.94 | 6.53–7.99 | 42 |

The 50-together rows are within noise: no gain there. 200 spread players still exceed the tick budget on this machine.

### Benchmarks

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

### What the tick was spent on

One instrumented run of 200 spread players before the changes (95–113 ms, about 3,550 entities and 3,350 AI brains):
AI behaviour 52–56 ms (of it circle overlap queries 44 ms and raycasts 11 ms), replication 22 ms, movement 13–17 ms,
entity collision 5–6 ms.

### What changed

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

### Client frame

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

## Next candidates, not taken

| Candidate | Measured cost | Why not taken |
| :--- | :--- | :--- |
| Replication of players standing together (`SpatialAoiTracker`, `AuthoritativeWorld.TickAndAoi.cs`) | about 4 ms of a 7–9 ms tick at 200 together; 22 ms of the 200-spread tick before these changes | Server files outside the paths of this work |
| Monster steering raycasts and navigation clearance | about 11 ms at 200 spread before these changes | Fewer rays would change monster behaviour; needs its own measurement and proof |
| Entity collision broadphase and pairs | 5–6 ms at 200 spread | Smaller than the three taken |
| AI running every tick for monsters far from any player | most of the AI cost at 200 spread | Changes behaviour: needs a design decision |
| GPU cost of the light map and composite passes | 6–18 ms of a frame on software OpenGL | Not measurable here as a GPU cost |
| World tick on several threads | the tick uses one of the machine's cores | Changes the threading model: needs an ADR |
