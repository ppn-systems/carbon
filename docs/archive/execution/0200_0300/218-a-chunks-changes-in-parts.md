# 218 — What players change in a chunk is kept, stored and sent in parts

> **Type:** refactor
> **Scope:** `maps`
> **Depends on:** 164 (part 1), 197 (part 1); pull request 2 also on 164 (part 2), 183, 185, 211
> **ADR:** ADR-133 (written first, in pull request 1)
> **Declared paths:**
> - `engine/Carbon.Maps/Streaming/**`
> - `engine/Carbon.Maps/Networking/**`
> - `contracts/Carbon.Contracts.Maps/S2C/MapChunkDelta.cs`
> - `contracts/Carbon.Contracts.Maps/MapTileTraits.cs`
> - `server/Carbon.Infrastructure/Persistence/Postgres/PostgresSchema.cs`
> - `server/Carbon.Infrastructure/Persistence/Sqlite/SqliteSchema.cs`
> - `docs/adr/ADR-133-a-chunk-keeps-no-ground.md`
> - `docs/adr/README.md`
> - `docs/building.md`
> - `tests/shared/TestGround.cs`
> - `tests/engine/Carbon.Maps.Tests/**`
> - `tests/contracts/Carbon.Contracts.Tests/MapOpCodeCoverageTests.cs`
> - every test that calls `SetTileAtWorld` (33 files on master 966892c1)

## Context

`ChunkDelta` keeps what players changed in one chunk. `ChunkDeltaCodec` writes it to the database, `ChunkDeltaColumns` and `ChunkDeltaPacketMapper` send it to clients. Read on master 966892c1; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

- **A layer that no program writes.** A delta can hold ground: `_tiles`, `SetTile`, `Tiles`, `RawTiles`. `ChunkWorld2D.SetTileAtWorld` is its only way in, and only tests call it. For this the stored chunk has a section, the packet five arrays (`SerializeOrder` 5 to 9) and the enum `MapTileTraits`, and every look at ground outside a loaded chunk (`PeekTileAtWorld`) asks the store first. A stored tile would not even survive the way to a client: the packet drops elevation, temperature and moisture.
- **Everything in one class.** `ChunkDelta` (591 lines) holds eleven kinds of state: prop states, their respawn ticks and growth stages, planted trees; structures, sites, ownership records, tiles without a roof, names; furnaces and chests; ruins and marks of a battle. Six of them are sent and raise `Revision`; furnaces, chests, names, ruins and marks stay on the server and raise nothing. The class does not say which is which.
- **Offsets by hand.** `ChunkDeltaCodec` (869 lines) holds ten pairs of methods that count bytes (`span[(o + 27)..]`), a size sum of eleven lines and ten nested `Math.Max` for one shared key buffer. The state of a furnace is written by two pairs of methods. `ChunkDeltaColumns` (418 lines) and `ChunkDeltaPacketMapper` (290) hold the two halves of each group in two files.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

**Pull request 1: no ground, and one class per section.**

- **ADR-133 first**: a chunk's changes hold no ground. What follows for a later feature that reshapes the land: it brings its own section and raises the format number. It amends ADR-001.
- **The ground layer goes**, everywhere at once: in `ChunkDelta`, `ChunkDeltaStore.TryGetTile`, `PeekTileAtWorld`, `SetTileAtWorld`, the codec, the columns, the mapper, the packet and `MapTileTraits`. `Chunk2D.SetTile` stays: the generators write with it.
- **The packet** keeps its opcode; its orders run on from 5 without a gap, and `PropGrowthStages` stands beside the other columns of the props.
- **The stored chunk** takes the next format number after master's (226 raises it too, with the owner of the floor beneath in each record). Apart from the first byte and the two bytes that counted tiles, a stored chunk is the same byte for byte: the pinned blobs of `StoredFormatTests` lose exactly these. The schema version of both databases goes up by one from what master has at your last merge (190 raises it too), so that a server refuses an older database at its start and not chunk by chunk. No reader for an older format.
- **One class per stored section** (`engine/Carbon.Maps/Streaming/Stored/`): props, structures, sites, records, planted trees, tiles without a roof, furnaces, chests, names, defence. Each knows how large it is, how it is written and how it is read, and nothing else. `ChunkDeltaCodec` keeps the header, the order of the sections and what happens after them.
- **No offset by hand.** A writer and a reader (`ref struct`) move along the bytes: `UInt16`, `Single`, `Guid` and so on. The reader is the one place that finds a chunk cut short and a tile index out of range. The furnace has one written form, for the section and for the ruin.
- **Sorted keys** come from one place that rents its buffer per section. The nested `Math.Max` goes.
- **One class per group of columns** (`engine/Carbon.Maps/Networking/Columns/`): props, planted trees, structures, sites, records, tiles without a roof. Each fills itself from a delta, puts itself into a packet and takes itself out of one, so that both halves of the wire form stand together. `ChunkDeltaColumns` holds the groups, `ChunkDeltaPacketMapper` the order. The pool, the ceiling of 1,024 entries and `ClearPacket` stay.
- **Tests lay ground with one helper**, `tests/shared/TestGround.cs`: it loads the chunk and writes the tile there. Where client and server both need the ground, the test lays it on both; until now the packet carried it over. A test whose chunk is left and loaded again wraps the generator instead. `ToPacket` and the two readers of `ChunkDeltaServer` that only tests call stay for pull request 2.

**Pull request 2: the delta says who it is for.** A separate session; its branch starts after the prompts named above have landed.

- `ChunkDelta` keeps place, revision and generator version and holds its parts: what is sent (`PropChanges`: states, ticks, stages, planted trees; `BuildingChanges`: structures, sites, records, tiles without a roof, what was left out) and what stays on the server (`ChunkContents`: furnaces, chests, names; `BattleTraces`: ruins and marks). Only a change in the first two raises the revision, and that rule stands in one place.
- The `Raw…` dictionaries go: a section and a group of columns take the part they are about, not the whole delta.
- Callers name the part (`delta.Contents.SetFurnace(…)`); no forwarding member stays on `ChunkDelta`.
- `ToPacket`, `TryCreateChunkDeltaPacket` and `TryReadChunkDelta` serve only tests: tests read a chunk the way a client does, through the packet the handler fills.

## Tasks

Pull request 1:

1. ADR-133.
2. Tests first, on the old code: a delta with every sent group through packet bytes and back; the bytes of `ChunkWithEverySection`; a chunk cut at every length throws `FormatException` and nothing else.
3. The ground layer goes, with `TestGround`.
4. Writer and reader, then one section after the other; the bytes are compared after each.
5. The groups of columns.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no reader for an older format.
- A chunk is sent in the tick and in the packet handler: filling and sending allocate nothing in steady state, as today. `Serialize` allocates its result and nothing else.
- Follow the skills `carbon-packets` and `carbon-repo-navigation` (schema change) and `testing-style`.
- Keep out: `BuildingGrid`, the collision and the generators (197), the store classes of the databases (190, 195), `AuthoritativeWorld` (164).
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists; say which were red on the old code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE "SetTileAtWorld|MapTileTraits|RawTiles|TileIndices" -- '*.cs'` shows nothing.
- [ ] No file of `Carbon.Maps/Streaming` and `Carbon.Maps/Networking` that this pull request touches is longer than 250 lines, `ChunkDelta` and `ChunkWorld2D` excepted until pull request 2.
- [ ] The pull request shows the types before and after with their lines, the size of the pinned chunk and of its packet before and after, the bytes allocated per chunk sent, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
