# ADR-205: Land one wins back

- **Date**: 2026-12-28
- **Status**: Proposed
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amends**: [ADR-118](ADR-118-monster-spawning-by-budget.md) (no wandering monster inside an outpost)

## Context

The open land holds villages, shrines, mines and balloons, but no place that is one thing before a fight and another
after it. Wandering monsters appear by a budget round each player and leave nothing behind.

## Decision

- **D1 Three kinds.** A gnoll camp (lush plains, ancient forest, savanna, blossom woods), a broken watchtower held by
  the dead (tundra, alpine peaks, red mesa, dune desert) and an ashen altar held by a cult (swamp, jungle, ashland).
  `OutpostBiomes` is the one table. Each kind has three shapes, and `OutpostLayouts` draws each site's own from its tile.
  The places are drawn with pieces of their own: `GnollTent`, `SharpStake`, `SupplyCrates`, `RuinedWall`, `Rubble`,
  `RunedStone` and `AltarSlab`, none of which players build. Each site draws its own layout from its tile, in one of
  three shapes per kind, and the client paints the ground under it from the same site, so nothing of it is stored or sent.
  On the wire: `StructureKind` 63 to 70 (`WarBanner` and the pieces above), `SystemNoticeKind` 119 `OutpostFreed` and
  120 `BannerStillHeld`, and `FetchMapChunkReply.FallenIndices`.
- **D2 Where.** Cells of 600 tiles, at most one site each, from the public seed alone: 250 tiles from the first spawn,
  48 from villages, shrines, balloons and cave mouths, on level dry ground with ways out on foot.
- **D3 Strength.** The stage is that of the ground. The numbers stand in the server-only `outposts.json`.
- **D4 Garrison.** Guards and a champion leader are raised when a player comes near and leave unseen when all are far.
  They are not the spawner's: they count for no budget. A garrison with losses fills again after a time, never in view.
- **D5 The banner.** A new world-owned piece, `WarBanner`, in the middle. A blow harms it only after the leader died.
- **D6 Freed.** With the banner the place falls: the remaining guards are gone, everyone near is told, and the fighters
  record a deed (`AchievementDeed.OutpostFreed`; no quest or achievement reads it yet).
- **D7 For good.** The fall is a mark on the banner's tile in the chunk delta. It is stored in the delta and sent
  (`FetchMapChunkReply.FallenIndices`, the one wire column added, beside two `SystemNoticeKind` values).
  Neither `ProceduralWorldGenerator.GeneratorVersion` nor the delta format number rises, and nothing reads the old
  layout: by the owner's choice, worlds saved and clients built before this change are not supported.
- **D8 One owner.** `OutpostState` in `Carbon.Maps` decides held, leaderless and freed. The server raises, counts
  and tells.

- **D9 The chest.** `OldChest` comes to light when the banner falls, filled once from the `outpost_chest` table by the
  secret key for the stage of the ground, with a chance of a treasure map (`treasure.json` `outpostChestMapChance`).
  Its gold bursts out as one pile per fighter still in the world. `ChestState.Openers` lets in only those who fought;
  what is left stays. `Carbon.BalanceSim` holds it to 20 minutes of hunting.
- **D10 The fire.** Every layout has a campfire, which needs no fuel.
- **D11 Building on.** The fall marks every piece's tile and gives the pieces to nobody. None of them is materialised
  again; what still stands is kept by the delta like all building. A piece of a fallen place pays no materials when
  taken down, replaced or broken, and it cannot be uninstalled into a kit item. While the banner stands nothing is built on the place's ground.
- **D12 The map.** A held place gets an enemy sign once its chunk has been seen; a freed one a fire. The client decides
  from the chunk it has, so nothing about unseen places is sent.
- **D13 The looks.** `OutpostAmbience` draws soot over a gnoll camp, cold light and motes over a watchtower and embers
  over an altar while the banner stands, and lets the banner tip over when it goes. Low quality and Reduce Motion draw
  the light only.
- **Added for part 2**: on the wire `StructureKind` 71 `OldChest`; in the chunk delta the openers of a chest; in the
  ledger `CurrencyReason` 33 `Outpost`. As in D7, no version number rises.

A leader's name is sent in `EntityEnteredViewEvent.Name` as a localization key starting with `outpost.`; the client
prefers it to the species name.

## Alternatives considered

- **Sites by the village rules**: rejected, anything that is a landmark counts as a safe village for spawning, the
  world boss, the war horn and treasure.
- **A database table for freed places**: rejected, the chunk delta already holds what changed in a chunk, is saved
  with it and is what the client is told.
- **Garrisons on the wandering budget**: rejected, a place would thin out the land around its visitor.

## Consequences

- A chunk delta with chests saved before this change cannot be read (see D7).
- The kind of a freed place can no longer be told from its pieces once they are taken down; its ground stays free of
  wandering monsters.
- A garrison's losses and the leader's death are not stored: a restart raises a held place whole.
