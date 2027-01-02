# Tick and frame performance

How to measure the server tick and the client frame, what they cost, and what is worth looking at next.

## How to measure

Run one measurement at a time on an idle machine. To compare a change, run `master` and the branch alternately on the
same machine, at least three times each, and report the spread. A difference smaller than that spread is not a result.

**Server tick** (p50, p99, mean and bytes per tick for a few crowd sizes, spread out and together):

```bash
CARBON_TICK_TIMING=1 CARBON_TICK_TIMING_FILE=$PWD/tick.txt \
  dotnet test -c Release tests/server/Carbon.Host.Tests --filter TickTimingReport
```

The test does nothing unless `CARBON_TICK_TIMING` is `1`. It fills the world first, then times a stretch of ticks.
Players are god mode and walk a small circle. "Spread" places them far out of each other's view, "together" a step
apart. The pet case gives each spread player one pet out; `--filter PetTickTests` times players standing together with
and without pets. The last case puts 100 players spread over the surface and 100 walking the underworld and times both
worlds as one tick ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md)).

**Hot paths in isolation:** `tools/benchmarks` ([its README](../../tools/benchmarks/README.md)). `WorldTickBenchmarks`
runs the engine tick of a populated world, without replication and the other server systems.

`WorldCollisionBenchmarks` times a push and a ray, in the open and among the walls of a village. A ray in the open runs
at one of two speeds, fixed for a process by how the JIT lays it out, so compare with `--launchCount 3` or more and read the medians.

**Client frame** (CPU time and draw calls for the scenes of `tools/screenshots/graphics_perf.txt`):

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
up; the budget for bytes is the same small number in every
scene, since a quiet frame allocates nothing. A change that needs more spends
less, or raises the number in the same pull request with the reason. One more draw call does not cross a fifth: the whole-frame tests (`WorldFrameAllocationTests`,
`HudFrameAllocationTests`) hold the exact draw-call ceiling and zero bytes for a still world and HUD.

An outlined letter costs two quads, its edge and its face, at every UI scale and text scale, and a plain letter costs
one. The edge is baked into the font atlas when the fonts are ([ADR-146](../adr/ADR-146-a-letter-with-its-edge.md)), so it
costs load time and texture memory, not frame time.

## Numbers

Each table names the commit it was measured on and the machine. Where a change was measured against that commit, the
numbers are those of the change on top of it. A cloud container differs from a desktop CPU and a GPU, and runs on one
differ by up to a third, so read small differences as none.

### Server tick

A tick has 33.3 ms at 30 Hz. The whole server tick (`TickTimingReport`), in milliseconds, the median of three runs:
monster spawning by budget ([ADR-118](../adr/ADR-118-monster-spawning-by-budget.md)) on `f2b74ce7`, cloud container,
4 vCPU.

| Players | Mean | p99 |
| :--- | ---: | ---: |
| 1 | 0.12 | 0.24 |
| 50 spread | 9.0 | 12.9 |
| 50 together | 1.46 | 2.3 |
| 200 spread | 13.5 | 18.3 |
| 200 spread, pets out | 11.9 | 14.4 |
| 200 together | 6.3 | 7.8 |

Players standing together cost the more the more of them share an area, which holds several budgets of monsters. Without
a world total the monsters of spread players outgrow the tick even while most rest, because most of a budget stands near
enough to matter; `spawning.json:worldBudget` holds them back.

One spawner scan (`WorldTickBenchmarks`, `SpawnerScan`, `--job short`), same commit and machine. A scan reads one monster
in eight afresh and goes by the position it kept for the others; before it removes one it reads it again.

| Players | Time |
| :--- | ---: |
| 1 | 3.7 µs |
| 50 together | 86 µs |
| 50 spread | 176 µs |
| 200 together | 467 µs |
| 200 spread | 214 µs, 2,396 monsters |

Where a tick of 200 spread players goes, one instrumented run with monsters far from everybody thinking less often
([ADR-112](../adr/ADR-112-thinking-rate-of-distant-monsters.md)) on `f3d3166`, cloud container, 4 vCPU Intel Xeon at
2.10 GHz, .NET SDK 10.0.405, in milliseconds. The parts not listed are smaller than 0.1 ms or were not timed.

| Part | Mean |
| :--- | ---: |
| AI behaviour | 4.2 |
| Movement | 3.7 |
| Entity collision | 1.3 |
| Replication | 0.9 |
| Monster brain (attacks and positioning) | 0.17 |
| Whole tick | 15.7 |

The server sent from 40 bytes a tick and player (standing together) to 665 (spread) in the same runs.

### A body's last word said again

A body that changed and then stayed quiet is told again a few ticks later
([ADR-169](../adr/ADR-169-what-others-see-of-you.md) D6). Bytes sent per second and player by the real sinks, 50 players
together on connections that only count, recorded in `70cb101` on a cloud container. The repeats add at most about 3 % to
them and no frame.

| What the 50 players do | Bytes per second |
| :--- | ---: |
| Walk all the time | 38,033 |
| Walk 6 s, stand 3 s | 33,631 |
| Walk 2 s, stand 2 s | 40,169 |
| Walk 1 s, stand 1 s | 45,084 |
| Stand all the time | 16,950 |

### Exploring and standing outdoors

What the tick pays when players travel or stand outdoors, which `TickTimingReport` does not show. Range across three
runs on `6a1dc9d`, cloud container, 4 vCPU. Everything except the two benchmarks was timed with a throwaway console
harness, not with a test in the tree.

| Case | Cost |
| :--- | ---: |
| Room comfort, 200 players standing apart on open ground, per tick | 0.022–0.030 ms, no scan |
| The same with a wall placed far away every tick | 0.095–0.13 ms, no scan |
| Ten players walking into new land, a tick in which one crosses into a new chunk, median ([ADR-214](../adr/ADR-214-land-made-ahead.md)) | 1.0–1.4 ms |
| The same, p95 | 2.9–4.2 ms |
| The same, worst of 181 | 15–23 ms |
| Client step into a new chunk (chunks and generated sites, without drawing), median ([ADR-214](../adr/ADR-214-land-made-ahead.md)) | 0.21–0.24 ms |
| The same, p95 of 32 | 1.2–1.8 ms |
| Client frame while the ring fills after a step, p95 | 0.03 ms |
| One crossing with 200 others resident (9,884 chunks, no terrain generation) | 0.16–0.17 ms, 0.3 KB |
| River cache after 200 players in one square and 160 lookups far away | 79 MB |
| Importing 20,000 stored deltas | 46–54 ms, 31 MB |
| Looking once a second for props that are due among 20,000 edited chunks, none due (on `1ec90246`, Intel Xeon at 2.30 GHz) | 0.2 ms |

| Benchmark (`--job short`, range of three means) | Cost |
| :--- | ---: |
| `ChunkGenerationBenchmarks.PopulateChunk` (on `fe296212`, Intel Xeon at 2.10 GHz) | 0.71–0.78 ms, 0 B |
| `ChunkStreamingBenchmarks.CrossOneChunk` | 0.20–0.25 ms, 294 B |

- Landmark sites are resolved on the thread pool ahead of the player
  ([ADR-114](../adr/ADR-114-landmark-sites-ahead-of-the-player.md)), so that work costs CPU the tick does not.
- The same workers make the chunks one beyond what a player has loaded
  ([ADR-214](../adr/ADR-214-land-made-ahead.md)). The ADR-214 rows are four runs on a cloud container, 4 vCPU Intel Xeon
  at 2.30 GHz: ten players moving 300 units a second in eight headings, 1,800 ticks in real time after 300 to warm up,
  and six client routes of 900 frames at 60 frames a second. A teleport or a first entry still makes its chunks on the
  streaming thread.
- The same workers look for boss lairs in the cells within 4,096 units beyond a lair scan
  (`BossLairSystem.PrepareDistance`). A cell that nobody looked at ahead, such as one a player is teleported to, costs the
  tick 80 ms in the median and up to 293 ms, for the search may build river regions far from every player.
- Every tile that movement, sight or pathfinding reads looks up its chunk and asks whether something is built there. A
  table of recent chunks (`ResidentChunks`) and one bit per 16 by 16 tiles (`BuiltCells`) answer most of these reads.
- The river cache counts a region shared by several players once. The price: a region that no player is near, but that
  something still samples (a village's residents), can be trimmed and built again on the tick.

### Benchmarks

Range of the means of two `--job short` rounds, recorded in `ecf4ca5`, cloud container, 4 vCPU Intel Xeon at 2.80 GHz,
.NET SDK 10.0.405. Short jobs are noisy: read them as sizes. No benchmark allocates.

| Benchmark | Mean |
| :--- | ---: |
| `SpatialHashGridRegionBenchmarks`, radius 1 cell (on `3df5212f`, Intel Xeon at 2.30 GHz) | 14 ns |
| `SpatialHashGridRegionBenchmarks`, radius 10 cells (on `3df5212f`, Intel Xeon at 2.30 GHz) | 0.14–0.23 µs |
| `SpatialHashGridRegionBenchmarks`, what a player sees among 2,400 entities (on `ee6d5942`, Intel Xeon at 2.10 GHz) | 1.3–1.5 µs |
| `WorldCollisionBenchmarks.ResolveCircle` | 0.50–0.72 µs |
| `WorldCollisionBenchmarks.Raycast` | 2.47–2.48 µs |
| `WorldCollisionBenchmarks.PeekTile` | 30–32 ns |
| `WorldTickBenchmarks`, 1 player | 0.29–0.38 ms |
| `WorldTickBenchmarks`, 50 together | 0.32–0.44 ms |
| `WorldTickBenchmarks`, 50 spread | 19.7–24.0 ms |
| `WorldTickBenchmarks`, 200 together | 0.45–0.51 ms |
| `WorldTickBenchmarks`, 200 spread | 24.0–29.7 ms |

`ShapeDrawingBenchmarks` on `1ec90246`, Intel Xeon at 2.30 GHz, two runs, mean times, nothing allocated:

| Armed hero (µs) | Twenty monsters (µs) | Wood of forty trees (µs) | A chunk's details, baked (µs) |
| :--- | :--- | :--- | :--- |
| 8.7–8.9 | 49–65 | 282–287 | 30.6–31.6 |

### Client frame

Prompt 338 (one wind, hanging cloth, wet shine, prints in sand and mud) on `76c1ff86`: three runs of `graphics_perf.txt`
on High at 1280×720, one cloud container with software OpenGL. Each figure is the range of the median window.

| Scene | cpu p50 (ms) | draws | vertices |
| :--- | :--- | :--- | :--- |
| abyss | 12.2–12.7 | 16 | about 35,800 |
| day | 13.1–13.4 | 16 | about 71,400 |
| dusk | 22.4–23.1 | 20 | 452,900 |
| night | 21.9–22.6 | 20 | 452,920 |
| rain | 20.7–21.5 | 19 | 456,150 |
| village | 15.2–15.4 | 16 | 140,460 |
| village_night | 17.4–17.6 | 18 | 152,590 |
| water | 12.8 | 17–18 | 52,100–52,500 |

The terrain shader does work for each pixel (the shine of wet paving, the swing of cloth), which a software driver runs
on the CPU; it shows most in rain. The whole-frame test
`The_marks_of_the_weather_stay_in_their_budget_and_allocate_nothing` holds the marks of weather to a ceiling of quads,
one draw call at most and no byte.

Where a frame goes, instrumented runs recorded in `ecf4ca5` on a cloud container (4 vCPU Intel Xeon at 2.80 GHz, software
OpenGL):

| Scene | `glDrawElements` | Composite `glDrawArrays` | Buffer upload | Our managed world passes, apart from GL draws |
| :--- | ---: | ---: | ---: | :--- |
| day | 4.4 ms (13 calls) | 3.0 ms (1 call) | 0.07 ms | about 0.5 ms |
| village_night | 6.5 ms (17 calls) | 3.4–3.5 ms (1 call) | 0.18 ms | about 1 ms or less each |

The frame is draw calls executed by the software rasterizer: the light map and composite pass is the largest, then
terrain. A machine with a GPU needs its own measurement before any rendering work.

### Chunks baked ahead of the view

The terrain renderer bakes chunks ahead of the view within 2 ms a frame. **The terrain pass alone**, drawn by a
throwaway harness that is not in the tree, on `980ccdb`: cloud container, 4 vCPU, software OpenGL (Mesa llvmpipe under
Xvfb, 1920×1080), seed 1337, fixed paths of 3,600 frames, three runs, without the first second. "Wall" stands on a chunk
corner and places or removes a wall every second. No hardware GPU was measured.

| Path | Build | p50 (ms) | Worst (ms) |
| :--- | :--- | ---: | ---: |
| Coast | ReadyToRun | 3.91–3.95 | 10.6–10.9 |
| Coast | tiered JIT | 3.95–4.03 | 41.6–42.9 |
| Plains | ReadyToRun | 4.44–4.57 | 13.4–60.8 |
| Plains | tiered JIT | 4.56–4.70 | 37.8–43.2 |
| Village | ReadyToRun | 4.47–4.53 | 8.5–9.5 |
| Village | tiered JIT | 4.66–4.85 | 12.4–17.8 |
| Wall | ReadyToRun | 4.37–4.82 | 9.3–13.6 |
| Wall | tiered JIT | 4.37–4.64 | 36.2–38.7 |

ReadyToRun compiles nothing at first use, as the AOT release does. In a tiered JIT build the slowest coast frame is the
first compilation of a baker method. Baking ahead costs bakes of chunks that are never seen.

### What a bake and a house survey cost

`ChunkBakeBenchmarks` and `HouseSurveyBenchmarks`, before (`99c80d0`) and after the work of prompt 401, taken in turn
three times each on a cloud container (4 vCPU Intel Xeon 2.30GHz). The ranges are the means of the three runs.

| What | Before | After |
| :--- | ---: | ---: |
| Geometry of a chunk, open land | 619–698 µs | 577–606 µs |
| Geometry of a chunk, shore with cliffs | 1,990–2,391 µs | 1,923–1,948 µs |
| Geometry of a chunk, village | 903–1,059 µs | 864–934 µs |
| House survey after a door opens | 55–80 µs | 0.23–0.29 µs |
| House survey after a wall goes up far away | 55–66 µs | 0.32 µs |
| House survey after a wall goes up in the village | 56–82 µs | 56–58 µs |

The geometry gain is small and the village ranges overlap. The median of every bake over three seconds, from a throwaway
harness that is not in the tree, separates all three: open land 0.61–0.98 to 0.54 ms, shore 1.95–2.15 to 1.91–1.93 ms,
village 0.85–1.00 to 0.78–0.79 ms. The benchmarks draw on no driver, so the upload is not in them.

A changed chunk now keeps its buffers when they are large enough. Timed by a second throwaway harness on software OpenGL
(Mesa llvmpipe under Xvfb), new buffers against kept ones, four runs each:

| Vertices | New buffers | Kept buffers |
| ---: | ---: | ---: |
| 14,000 | 105–159 µs | 90–105 µs |
| 27,000 | 167–179 µs | 111–137 µs |
| 51,000 | 338–351 µs | 190–199 µs |

No hardware GPU was measured. Uploading new buffers in one call instead of two gained nothing.

### Hitches while exploring and gathering

Single slow frames on the client, recorded in `ecf4ca5` on a cloud container (4 vCPU, software OpenGL, 1280×720, Release
client, default quality) with temporary probes that are not in the repository: a walker that turns when blocked, a hit on
the nearest prop every 20 frames, and 4,000 made-up explored chunks. "Worst" is the slowest CPU frame of a run, p95 the
median of the 120-frame windows, bytes the mean per frame on the loop thread.

| Scene | Worst (ms) | p95 (ms) | Bytes |
| :--- | ---: | ---: | ---: |
| walking, plains | 27–32 | 12.5–12.8 | 3,491–3,589 |
| walking, desert | 37–49 | 11.9–12.2 | 3,041–6,673 |
| gathering | 17–23 | 9.5–14.0 | 619–640 |
| 4,000 explored chunks | 17–22 | 10.1–12.7 | 564–637 |

The walker does not take the same route twice, so the walking rows compare loosely. The outer ring of chunks arrives one
chunk a frame. What still allocates in steady state is deserialization on the network thread (Nalix and the packet
formatters).

### Changes of chunks

The client takes the server's changes of a resident chunk in by copying the ground and props the seed made and applying
the changes to the copy (`ChunkStreamer`); nothing is generated. A frame takes `InboxBacklog.ChunkChangesPerFrame` of them,
nearest the player first. After a world is built, the first frame that has answers about its chunks takes all that have
come. Entering a world waits for the answers about the chunks around the player before the first frame, up to
`WorldEntry.SurroundingsTimeoutMs`; a later answer is taken in like any other.

`6cd8a8ec` and the change on top of it, taken in turn three times each on a cloud container, 4 vCPU Intel Xeon at
2.30 GHz. Ranges of the three.

| `ChunkImportBenchmarks`, mean | Before | After |
| :--- | ---: | ---: |
| `Import`, felled props | 643–800 µs | 33–36 µs |
| `Import`, felled props and nine houses | 864–976 µs | 161–207 µs |
| `ImportAndBake`, felled props | 1.19–1.42 ms | 0.68–0.78 ms |

`ImportAndBake` with nine houses is left out: the bake outweighs the import, and before and after overlap, so it is no
gain. An import allocates the replaced chunk's lists, about 7 KB more than generating did.

The slowest frame of a burst, the inbox drained and the changed chunks baked, on open land with 20 felled props each.
Median of 30 bursts, timed with a throwaway test that is not in the repository.

| Changes that came at once | Before | After |
| :--- | ---: | ---: |
| 5 (a step into new chunks) | 8.7–13.9 ms, 1 frame | 2.4–3.3 ms, 3 frames |
| 25 (all around the player) | 37–39 ms, 1 frame | 2.5–3.8 ms, 13 frames |

### First use of an effect sheet

A sheet is read, decoded and halved on the thread pool and uploaded by a later frame, at most two sheets a frame
(`SpriteVfxLibrary.UploadsPerFrame`). The sheets of the monsters in view and of the hero's ground skills are asked for
ahead of their first blow. An effect whose sheet is not ready keeps its time and is drawn from the frame it is there.

Time on the loop thread for the first use of the largest sheet (`bubble_burst_large`) and a middle one
(`impact_blue_large`), on `35fe59e0` and the change on top of it, cloud container, 4 vCPU Intel Xeon at 2.30 GHz,
software OpenGL under Xvfb, `glFinish` around the timed call, a throwaway harness that is not in the tree. Each figure is
the range of the medians of three runs of 21 first uses, the two builds run alternately. "Before" is one frame; "after"
is the frame that asks and, later, the frame that uploads. "Ready" is how long after the request the sheet can be drawn
in that harness, which looks once a millisecond.

| Sheet, size drawn | Before (ms) | After: asking (ms) | After: uploading (ms) | Ready after (ms) |
| :--- | ---: | ---: | ---: | ---: |
| Largest, pixel art | 11.3–27.2 | 0.03 | 0.16 | 12.0–12.2 |
| Middle, pixel art | 1.3–3.7 | 0.02 | 0.05 | 2.2–2.3 |
| Largest, full size | 7.2–7.5 | 0.02–0.03 | 0.33–0.36 | 8.0–8.2 |
| Middle, full size | 0.75–0.84 | 0.02 | 0.08–0.09 | 1.2 |

### Client start

Recorded on `6a1dc9d`: Release, not AOT-published, cloud container (4 vCPU Intel Xeon, software OpenGL under Xvfb, OpenAL
on its null device), three runs, milliseconds from process start. Sounds are decoded, vector art compiled and the session
built away from the window's thread. "Menu" starts normally; "world" signs in against a local server. The timing lines
are not in the tree.

| Point | Time |
| :--- | ---: |
| First frame, menu (boot splash) | 809–1,021 |
| Title screen, menu (after the splash) | 1,392–1,438 |
| First frame, world (title screen) | 1,067–1,205 |
| Longest frame on the first world entry | 518–581 |

The first rendered world frame is the largest part of world entry; it is in `app/Carbon.App.Rendering`. A sound
asked for before all sounds are in is silent.

### Cost that grows over a long run

Recorded in `ecf4ca5` on a cloud container (Linux, Release) with throwaway harnesses.

| What | Cost |
| :--- | ---: |
| 800 villagers in 100 places nobody is near, AI, movement and collision, per tick | 0.05–0.10 ms |
| Visibility of one observer with 188 entities in view and nobody leaving | 5.9–6.2 µs |
| Stats packets of a sprinting player, per 30 ticks | 3 |
| Reads of the chunk table at start, with six worlds | 1 |

A trap anywhere makes the siege step walk every actor. With 800 villagers, 200 monsters and one trap that walk is about
8 µs a tick, so it is left as it is.

### Load bots over the real protocol

`tools/load-bots` ([its README](../../tools/load-bots/README.md)) plays 50 accounts against a host it starts itself:
walking, attacking, chatting and reconnecting, the first minute left out. Recorded in `ecf4ca5` on a cloud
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
| Replication of players standing together (`SpatialAoiTracker`, `PlayerObservationStep`) | about half of a 3.4 ms tick at 200 together (on `f1ee48c0`, cloud container, 4 vCPU) | The budget is met |
| AI behaviour of the monsters that still think | 4.2 ms of a 15.7 ms tick at 200 spread | The budget is met |
| Movement of every entity | 3.7 ms of the same tick | The budget is met |
| Monster steering raycasts and navigation clearance | not measured on its own since spatial lookups got cheaper | Fewer rays would change monster behaviour; needs its own measurement and proof |
| Entity collision broadphase and pairs | 1.3 ms of the same tick | The budget is met |
| GPU cost of the light map and composite passes | 6–18 ms of a frame on software OpenGL | Not measurable here as a GPU cost |
| World tick on several threads | the tick uses one of the machine's cores | Changes the threading model: needs an ADR |
