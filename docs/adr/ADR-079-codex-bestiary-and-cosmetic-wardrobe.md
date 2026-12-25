# ADR-079 — Bestiary / Codex (`[J]`)

- **Status**: Accepted
- **Date**: 2026-12-13
- **Branch**: `feature/codex-bestiary-wardrobe`
- **Update 2026-12-25**: `SqliteCodexStore` and `PostgresCodexStore` are one class, `SqlCodexStore`, on both databases.
- **Update 2026-12-25**: `InMemoryCodexStore` is test code, in `tests/shared/Persistence`.

## Context
Carbon already features 45 monster archetypes across 16 biomes (including the procedural subterranean Cavern biome), status-effect procs, crafting/cooking/alchemy progression, and equipped armor visuals. Players needed a unified in-game encyclopedia to track discovered monsters, explored biomes, and crafted/eaten items, while keeping equipped combat armor visually honest (Minecraft-style: no hiding or overriding equipped armor visuals and no vanity titles).

## Decision
1. **Codex / Bestiary (`[J]`)**:
   - Bound to `J` by default (`GameAction.Codex`), opening a 3-tab modal (`Bestiary`, `World Atlas`, `Compendium`).
   - **Bestiary**: Tracks per-character kill counts across all 45 monster archetypes (`ArchetypeId` 101–145) with animated `VectorRigRenderer.DrawPortraitRig` previews and 3 progressive knowledge tiers:
     - Tier 1 (`>= 1` kill): Name, level range, rank, preferred biomes.
     - Tier 2 (`>= 5` kills or Boss `>= 1`): Base vitals, combat attributes, and status-effect procs.
     - Tier 3 (`>= 10` kills or Boss `>= 1`): Possible drop item IDs served by the server (never exposing `loot.json` weights to the client).
   - **World Atlas**: Tracks all 16 `BiomeKind` values (`0..15`) via a 32-bit `DiscoveredBiomeMask`.
   - **Compendium**: Tracks discovered foods, consumables, weapons, and armor (`DiscoveredItemIds`).
2. **Wire Protocol (100% Server-Push) & Zero-Allocation Hot Paths**:
   - Opcodes in `ItemOpCode`: `CodexStatus = 0x40EC` (S2C snapshot pushed on world entry and Creative Mode toggle), `CodexProgress = 0x40ED` (S2C live update pushed on kill/biome/item discovery, attaching the precomputed `ushort[]` Tier-3 drop list on the kill that reaches Tier 3); zero C2S packets (`[J]` opens locally).
   - `WireProtocol.Version` and `GeneratorVersion` remain unchanged (`1`).
   - `PlayerCodexState` uses fixed pre-allocated arrays (`uint[256]`, `uint`, `ulong[16]`) so monster kills (`KillRewardAllocationTests` = 0 B) and fixed ticks (`ServerTickAllocationTests` <= 32 B/tick) remain allocation-free.
3. **Persistence (`0033_character_codex`)**:
   - `ICodexStore` backed by `InMemoryCodexStore`, `SqliteCodexStore`, and `PostgresCodexStore` (`character_codex` table).
