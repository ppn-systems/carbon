# ADR-214: Land made ahead of the players

- **Date**: 2026-12-29
- **Status**: Accepted (the owner accepted it on 2026-12-30)
- **Builds on**: [ADR-114](ADR-114-landmark-sites-ahead-of-the-player.md), [ADR-045](ADR-045-prewarm-road-sites-off-the-tick.md)
- **Scope**: `engine/Carbon.Maps`, `server/Carbon.Application/World`, `desktop/Carbon.Desktop.Networking/World`
- **Amended by**: [ADR-227](ADR-227-a-world-under-the-mines.md) (2027-01-02: the underworld has background workers as well)

## Context

A step into new land makes a row of chunks on the thread that streams: the server's tick, or the client's frame. ADR-114
resolves the sites of those chunks ahead and left out making the chunks themselves, for want of a measurement. With ten
players exploring, the ticks in which somebody crosses into new land take several times as long as an ordinary tick of
many more players.

A chunk is what `IWorldGenerator.PopulateChunk` makes from the seed, with the recorded changes (`ChunkDelta`) applied
on top. The first part can be done anywhere and at any time.

## Decision

- **D1 — What is made ahead.** When a stream moves, the chunks one beyond the radius it loads are queued, nearest first,
  and made from the seed alone on the background workers of ADR-114. A stream is a named one (a player on the server),
  or one that says what it goes on to fill (the client). A one-off call has nothing made ahead. Only
  `ProceduralWorldGenerator` has workers; the other generators make every chunk when it is loaded.
- **D2 — Publishing.** The streamer takes a finished chunk, applies the recorded changes under the chunk lock and
  publishes it as one it made itself.
- **D3 — Never waited for.** A chunk that is not finished when it is wanted is made on the spot. A worker's result for it
  is thrown away.
- **D4 — Bound.** At most `ChunksAhead.Capacity` chunks of a world are queued, being made or waiting to be taken. When
  there is no room, one that no worker is writing is dropped, going round the slots.
- **D5 — Ownership.** A buffer comes from the streamer's pool. It belongs to the worker that writes it until the worker
  has finished, and only the worker gives it back if it was not wanted any more. A finished one belongs to the store until
  it is taken or goes back to the pool.
- **D6 — Order.** Sites come first. A job makes one chunk and queues itself again, and no more than
  `SitePrewarmer.MaxWorkers` such jobs are queued, so sites and other work get between two chunks.
- **D7 — Stopping.** A stream that moved on or left takes with it what no other stream wants. A stopped world drops
  everything and queues nothing more. Workers take no world lock (ADR-114 D4).
- **D8 — No allocation to start a worker.** The tick starts one on every crossing, so the workers are started as
  thread-pool work items instead of tasks.
- **D9 — The client's sites** are prewarmed for the radius it fills, not only the radius it loads at once.

The world is the same byte for byte with and without work ahead (ADR-114 D3).

`ProceduralWorldGenerator.PopulateChunk` is safe on several threads at once, each with its own chunk. Each stage and what
it calls was read:

- **Elevation, climate, biome.** Read-only seeds and noise objects, written only when built.
- **Hydrology.** Read-only fields. River regions and relief blocks are built once each, behind `Lazy` values in
  concurrent caches; a built `RiverRegion` is only read. The builder's working arrays are rented for one build. Pins sit
  behind their own lock.
- **Landmarks and props.** Sites are resolved once each in `SiteCache`; village layouts are built in objects of their own
  and published to a concurrent cache. Lists and stack buffers belong to the call, catalogs and tables are only read, and
  the lazy spawn and catalogs are published once.
- **Spawn clearing.** Writes only its chunk, after reading the lazy spawn.

The one buffer shared between calls, the chunk's samples, is thread-static.

## Alternatives considered

- **Wait for a chunk that is being made.** Rejected: waiting for a job that has only just started can be slower than
  making the chunk.
- **Make only the chunks on the side the player is heading for.** Rejected: a turn or a diagonal step finds nothing
  ready, and the ring costs only background time.
- **Workers of their own.** Rejected: two sets of workers would compete with each other and need their own stopping.

## Consequences

- Exploring costs more background CPU than before, for some chunks are made and never loaded.
- A world keeps up to `ChunksAhead.Capacity` more chunks in memory.
- When more streams explore at once than the bound covers, some of their chunks are dropped before they are wanted and
  are made on the spot, and the background work spent on them is lost.
- A teleport, a first entry and a machine with no spare core still make their chunks on the streaming thread.
- In the measurement with ten players, the worst tick in which nobody crosses a chunk edge was 21-26 ms, against 7-10 ms
  without work ahead. Both trees had one gen2 collection of about 20 ms. Background work sharing the cores with the tick
  was not ruled out as a part of it.
