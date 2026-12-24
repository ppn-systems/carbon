# 107 — Furnaces belong to their owner, and building does what the ghost shows

> **Type:** fix
> **Scope:** `server/world`, `client`
> **Depends on:** 96
> **Declared paths:**
> - `server/Carbon.Application/World/**`, `tests/server/**`, `tests/shared/**`
> - `engine/Carbon.Maps/**`, `tests/engine/**`
> - `desktop/**`, `tests/desktop/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `docs/building.md`, `docs/smelting.md`, `docs/performance.md` (only what a task makes untrue)

## Context

A fourth audit read building and what stands in a home; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Prompt 100 changes `MapMutationApplier` and the chunk deltas at the same time (structure records and the lit furnace on live changes are its work), prompt 103 closes the ground around arrival points in `PlacementValidator` or beside it, prompt 97 edits `RefusalNotices`, prompt 106 `AuthoritativeWorld`. Keep edits narrow in the types you share.

## Findings

1. Verified: `FurnaceService.Resolve` checks life, tile and reach, never the owner. Anybody can open another player's furnace and take ore, fuel and ingots. `ChestService.Resolve` refuses the same person at the chest beside it (ADR-072 D5). No document says that furnaces are shared.
2. Verified: `BuildPaletteState.Rotation` survives a change of piece and closing the palette. After R was pressed for a door, a wall, floor, chest or furnace shows a green ghost pointing north, the input sends the old rotation, and the server refuses it. A festival kit turned in the hand goes to `TryPlaceStructure`, which wants a Builder's Hammer on both sides; unturned it needs none.
3. Verified: `RefusalNotices.ActionOf` does not know `StructurePlace`, `StructurePlaceBatch` and `RoofToggle`. Their refusals are dropped, so a click behind a wall, over somebody else's wall or on closed ground does nothing and says nothing.
4. Verified: the prompt at a door that opened by itself says "Close door". `DoorService.TryToggleLocked` turns every state except `HoldOpen` into `HoldOpen`, so the key pins the door open.
5. Verified: a door that opened by itself is saved open, and its closing timer lives in memory only (`DoorAutomationService`). After a restart it stands open for everybody until somebody with the right walks up and leaves.
6. Verified, cost estimated only: a tree that is felled or grows a crown puts its chunk on the one list of changed chunks for the maps, and `WorldGameplayScene` hands that list to the terrain too, which draws no tree. `ChunkTerrainRenderer.InvalidateChunk` then drops nine meshes, and the visible ones are baked in one frame. A door or a wall does the same.

## Tasks

1. A furnace with an owner answers like a chest: the owner and whoever may build there open and use it, others get the refusal of a chest, also when the right is taken back while the window is open. Furnaces of villages and without an owner stay open to all. `docs/smelting.md` says so.
2. What the ghost shows is what is built. A piece that cannot be turned is sent unturned, alone and in a drag. A kit in the hand can be placed turned without a hammer.
3. Every refused placement, batch and roof order says why, once for a batch.
4. The key does what the prompt says: an open door closes, whichever way it was opened, and a closed one is held open. A door closed by hand does not open again at once, as today.
5. A door that opened by itself is closed after a restart. A held one stays open, and a lit furnace stays lit.
6. A tree changes the maps and bakes no terrain. A structure bakes only the chunks whose picture it can change: the baked roof tint reaches six tiles (`RoomDetector.DefaultMaxRoofSpan`), walls and floors join across the border. A chunk that arrives works as today.

## Constraints

- No wire, schema or config change. An old saved chunk still loads.
- The test that pins `Open` to `HoldOpen` in `ConstructionPhase2BuildTests` changes with task 4.
- The frame allocates nothing new.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of task 1 has a stranger, a trusted friend, a village furnace, and a right that is taken back.
- [ ] The test of task 2 goes through every buildable piece with every rotation, from the palette to the server's answer.
- [ ] The test of task 6 counts bakes for a felled tree, a wall in the middle of a chunk, one at its edge, and a roof whose tint crosses it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Who may open a door by hand: everybody, as today.
- What a live change lacks on the client: prompt 100.
