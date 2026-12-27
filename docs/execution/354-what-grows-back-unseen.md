# 354 — What grows back, grows back unseen

> **Type:** fix
> **Scope:** engine, server, resources
> **Depends on:** nothing. 353 (contracts, usings everywhere), 347 part 2 and 340 part 2 (`desktop/`) and 346 (documents) are at work.
> **ADR:** none new; one dated note at the end of ADR-040
> **Declared paths:**
> - `resources/config/props.json`
> - `engine/Carbon.Maps/Props/Growth/**`, `engine/Carbon.Maps/Streaming/PropEditing/PropRegrowth.cs`, `engine/Carbon.Maps/Props/MapPropKind.cs` (its comments only)
> - `server/Carbon.Application/World/Props/{PropRegrowth,TilePresence}.cs`
> - `tests/engine/Carbon.Maps.Tests/**`, `tests/server/Carbon.Host.Tests/**`, `tools/**` (only a reader of `props.json`)
> - `docs/adr/ADR-040-tree-regrowth-stages-saplings-and-permanent-stone.md` (the note), `docs/{world,gameplay,technical}/**` (lines on what grows back)

## Context

The owner saw a fallen branch appear on the beach by itself and asked for it to stop. `props.json` brings a `fallenBranch` back whole 600 s after it was picked up, on the same tile. `PropRegrowth.TryProcessSingleRespawn` asks `isTileWatched` only for a tree that is not mature, so a branch, a bush, a mushroom or a cactus appears before the eyes of whoever stands beside it; only a player exactly on the tile, a structure or a site holds it back. Dead wood coming back from nothing is wrong as well: no tree stands on a beach but palms.

`spawnForage.respawnSeconds` (ADR-040 D2, D3) is read, checked and used by nobody but tests: `SpawnClearingStage` keeps the clearing empty.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner chose the following; do not widen it.

- **D1.** A fallen branch that was picked up does not come back, like loose stones. `fallenBranch` leaves `regrowSeconds`. The world generator and what a branch gives do not change.
- **D2.** Every other plant that comes back whole (`cactus`, `bush`, `mushroomCluster`, `dryBush`, `duneGrass`, `cobwebCluster`, `deadTree`) keeps its time, and once due it waits while a living player is near enough to see its tile. "Near enough" is one number in `props.json`, `unseenWithinTiles`, checked on load. Set it so that the tile is off the screen at the widest zoom and window shape the client offers; derive it from the camera's limits, and give the sum in the pull request. If the client can be made to see farther than players stream chunks, the stream's reach is the limit.
- **D3.** A waiting plant tries again after `blockedRetrySeconds`, as one held back by a structure does. A plant whose chunk is not loaded comes back as today.
- **D4.** Trees keep their stages and `trees.deferWithinTiles`: a player who planted a tree beside the house shall see it grown in time.
- **D5.** `spawnForage` goes: the key, the property, its checks and the tests' copies. ADR-040 gets one dated note that says D1, D2 and D5.

## Tasks

1. Tests first, red before the change: a picked branch is still gone after the longest delay; a due bush within sight waits, and comes back at the next try once the player has left; a due bush out of sight comes back while somebody else is far away; a dead player holds nothing back; a tree's stages are unchanged; a missing or absurd `unseenWithinTiles` is refused by name.
2. The change. Who watches a tile is one question with a radius; the rule which radius belongs to which prop stands in the engine, not in the server.
3. Cost: many plants come due together where many players stand. Asking every player for every due plant once in ten seconds must stay within the tick's budget and allocate nothing; say what you measured with 100 players and 2,000 due plants, and look up by area if it does not.
4. The documents that say what grows back.

## Constraints

- No wire, store or generator change. No compatibility with older versions.
- Domain-driven design, SOLID and one responsibility per class (ADR-111). Zero warnings, no suppression.

## Definition of done

- D1 to D5 hold, each with a test that fails without the change.

## Verification

- `tests/Carbon.Engine.Tests.slnx` or the solution that holds `Carbon.Maps.Tests`, the tests of `Carbon.Host.Tests` that touch props, `tests/Carbon.Architecture.Tests.slnx`, and `tools/ci/verify.sh --merge-master` once at the end.

## Out of scope

- How many branches a beach has, what gathering gives, new plants, an animation of growing.
