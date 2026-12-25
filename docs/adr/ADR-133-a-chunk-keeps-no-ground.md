# ADR-133: A chunk's changes hold no ground

- **Date**: 2026-12-25
- **Status**: Accepted (on the owner's delegation)
- **Scope**: `contracts`, `engine`, `server`
- **Amends**: [ADR-001](ADR-001-map-chunk-delta-sync.md) (D2 and D6: no tile overrides)

## Context

A `ChunkDelta` could hold edited ground (`Tiles`). No program wrote it: `ChunkWorld2D.SetTileAtWorld` was the only way in and only tests called it. It still cost a section of the stored chunk, five arrays of `MapChunkDelta`, the enum `MapTileTraits`, and a look into the delta store for every tile read outside a loaded chunk. A stored tile did not survive the way to a client, because the packet carried no elevation, temperature or moisture.

## Decision

- **D1: no ground in the delta.** The ground of a chunk is what the generator makes from the seed. `ChunkDelta` holds what players and the world changed on top of it, never the ground itself. `PeekTileAtWorld` reads the resident chunk, else the generator's sample.
- **D2: the wire.** `MapChunkDelta` keeps its opcode. The five tile arrays and `MapTileTraits` go, and the serialization orders run on from 5 without a gap.
- **D3: the stored chunk.** The tile section and its two count bytes go; every other byte is unchanged. The chunk format number and the schema version of both databases rise by one, and an older database is refused at start (ADR-119).
- **D4: a feature that reshapes the land** brings its own section, with every value a client needs to show the tile, and raises the format number.

## Alternatives considered

- **Keep the layer for a later feature.** Rejected: nobody knows what that feature has to store, and the layer as it was could not be shown to a client.

## Consequences

- A chunk packet and a stored chunk are smaller, and reading ground outside a loaded chunk no longer asks the delta store.
- Tests lay ground by writing it into the loaded chunk (`tests/shared/TestGround.cs`).
