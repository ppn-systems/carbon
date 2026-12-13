# ADR-079 — Bestiary / Codex (`[J]`) & Cosmetic Wardrobe

- **Status**: Accepted
- **Date**: 2026-12-13
- **Branch**: `feature/codex-bestiary-wardrobe`

## Context
Carbon already features 45 monster archetypes across 16 biomes (including the procedural subterranean Cavern biome), status-effect procs, crafting/cooking/alchemy progression, and equipped armor visuals. Players had no unified in-game encyclopedia to track discovered monsters, explored biomes, crafted/eaten items, or to customize their visual appearance without sacrificing combat armor stats.

## Decision
1. **Codex / Bestiary (`[J]`)**:
   - Bound to `Key.J` (`ControlBindings.Codex`), opening a 4-tab modal (`Bestiary`, `World Atlas`, `Compendium`, `Cosmetic Wardrobe & Titles`).
   - **Bestiary**: Tracks per-character kill counts across all 45 monster archetypes (`ArchetypeId` 101–145) with animated `VectorRigRenderer.DrawPortraitRig` previews and 3 progressive knowledge tiers:
     - Tier 1 (`>= 1` kill): Name, level range, rank, preferred biomes.
     - Tier 2 (`>= 5` kills or Boss `>= 1`): Base vitals, combat attributes, and status-effect procs.
     - Tier 3 (`>= 10` kills or Boss `>= 1`): Possible drop item IDs served by the server (never exposing `loot.json` weights to the client).
   - **World Atlas**: Tracks all 16 `BiomeKind` values (`0..15`) via a 32-bit `DiscoveredBiomeMask`.
   - **Compendium**: Tracks discovered foods, consumables, weapons, and armor (`DiscoveredItemIds`), permanently unlocking discovered armor appearances for the Cosmetic Wardrobe.
2. **Cosmetic Wardrobe & Unlockable Titles**:
   - 4 vanity armor slots (`Head`, `Chest`, `Legs`, `Feet`) using `CosmeticSlotIds`:
     - `0` (`None`): Render actual equipped armor and its forge/enchant VFX.
     - `0xFFFF` (`Hidden`): Visually hide the slot while preserving 100% of underlying combat stats.
     - `1..65534`: Unlocked armor `ItemId` override (all unlocked in Creative Mode).
   - 12 unlockable Codex Titles (`EquippedTitleId` `1..12`, `0` = none) replicated on `EntitySpawn` (`[SerializeOrder(36)]`) and `EntityEquipmentChanged` (`[SerializeOrder(18)]`) and rendered above player nameplates.
3. **Wire Protocol & Zero-Allocation Hot Paths**:
   - Opcodes in `ItemOpCode`: `CodexAction = 0x40E8` (C2S), `CodexStatus = 0x40EC` (S2C snapshot), `CodexProgress = 0x40ED` (S2C scalar-only live update).
   - `WireProtocol.Version` and `GeneratorVersion` remain unchanged (`1`).
   - `PlayerCodexState` uses fixed pre-allocated arrays (`uint[256]`, `uint`, `ulong[16]`, `ulong`) so monster kills (`KillRewardAllocationTests` = 0 B) and fixed ticks (`ServerTickAllocationTests` <= 32 B/tick) remain allocation-free; `CodexProgressSync` is strictly scalar-only.
4. **Persistence (`0033_character_codex`)**:
   - `ICodexStore` backed by `InMemoryCodexStore`, `SqliteCodexStore`, and `PostgresCodexStore` (`character_codex` table).
