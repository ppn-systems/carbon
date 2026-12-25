# ADR-077: Dungeon Lighting, Boss Crypts & Traps, Alchemy & Cooking, Bounty Board, and Waystones

- **Status:** Accepted
- **Date:** 2026-12-13
- **Branch:** `feature/procedural-caverns`
- **Update 2026-12-25:** `SqliteBountyStore` and `PostgresBountyStore` are one class, `SqlBountyStore`, on both databases.
- **Update 2026-12-25:** `InMemoryBountyStore` is test code, in `tests/shared/Persistence`.

## Context

Procedural subterranean caverns (ADR-076) introduced dark underground pockets, mineral veins, decorative props, and cave monsters, while Skyhaven and Overworld settlements serve as player hubs. Five gameplay pillars were requested together to deepen subterranean exploration, hub utility, and base progression without breaking wire compatibility, Native AOT safety, or deterministic world generation (`GeneratorVersion == 1`):

1. **Dynamic Lighting & Handheld/Placeable Torches** — Carrying or equipping torches and lanterns, plus placing permanent torches, to push back cavern and nighttime darkness.
2. **Cavern Boss Lairs, Guarded Crypt Chests & Floor Traps** — Meaningful risk-reward endpoints inside each cavern pocket's primary `GrandHall`, plus destructible corridor hazards.
3. **Alchemy & Cooking Stations with Status Buffs/Cleanses** — Craftable and hub-placed stations (`AlchemyBench`, `CookingPot`) and consumables granting `night_vision`, `dungeon_ward`, `hearty_meal`, or cleansing `poisoned`/`bleeding`.
4. **Daily Rotating Settlement & Skyhaven Bounty Board** — `BountyBoard` landmarks offering 4 deterministic daily contracts backed by database persistence (`0032_character_bounties`).
5. **Waystones & Home Recall** — Craftable `Waystone` anchors and `home_recall_scroll` reusing `PortalInteract` / `WorldZoneTransfer` for cross-world and intra-world fast travel.

## Decisions

### D1. Dynamic Lighting (`StandingTorch`, `WallTorch`, `hand_torch`, `iron_lantern`, `soul_lantern`)
- Add non-solid (`StructureTile.IsSolid == false`, `"passability": "Standable"`) placeable structures `StandingTorch = 29` and `WallTorch = 30`.
- Add `hand_torch` (`353`), `iron_lantern` (`354`, `Accessory1`), and `soul_lantern` (`355`, `Accessory1`) with `"heldVisible": true` so players can hold them in the active hotbar slot (replicated to remote peers via `EquippedWeaponId`) or equip lanterns hands-free in Accessory slots `40..41`.
- Torches and lanterns also reduce incoming `Blindness` duration in `StatusDurationWard` (`-25%` / `-45%` / `-70%`).

### D2. Cavern Boss Lairs (`GrandHall`), Guarded `CryptChest` & Subterranean Traps
- Expose deterministic walkable `GrandHallBossTile` and `GrandHallChestTile` per cavern pocket via `ICavernPocketSites` (implemented by `CavernWorldGenerator`).
- `CavernBossLairSource : ILairSource` spawns boss `crypt_warden` (`archetypeId = 145`, `isBoss: true`) at `GrandHallBossTile`.
- `CavePortalMaterializer` places `StructureKind.CryptChest = 35` (`StructureOwners.World`, `"buildable": false`) at `GrandHallChestTile`; `CavernChestLootRoller` (keyed via `IGameplayEntropy`, zero `WorldSeed` leakage) seeds its loot once; `ChestService` returns `OpStatus.Forbidden` while any boss is alive within `22` tiles (`704f` px).
- `CavernPropPopulator` scatters non-solid destructible `FloorSpikeTrap = 33` and `ToxicSporeVent = 34` away from exit pads; `CavernHazardService` evaluates player tile overlap zero-alloc on the world tick with a 30-tick cooldown.

### D3. Alchemy, Cooking & Status Effect Potions/Meals
- Add `AlchemyBench = 32` (`CraftingStation.Alchemy`, `RoomRole.Workshop`) and `CookingPot = 33` (`CraftingStation.Stove`, `RoomRole.Kitchen`).
- Extend `ItemCatalogEntry` / `ItemArchetype` with optional `GrantsStatusEffect`, `GrantsStatusDurationSeconds`, `GrantsStatusLevel`, and `CleansesStatusEffects`.
- Add status effects `18: night_vision`, `19: dungeon_ward` (halves incoming `poisoned`, `bleeding`, `blindness`, `weakness`), and `20: hearty_meal`.

### D4. Daily Rotating Bounty Board (`BountyBoard = 34`)
- Add non-buildable (`"buildable": false`, enforced in `PlacementValidator` & `BuildPaletteWidget`) `StructureKind.BountyBoard = 34` to `skyhaven.json` and every Overworld village plaza (`VillagePrefabTemplates.CreatePlaza`).
- Add `ItemOpCode.BountyAction = 0x40E0` (C2S) and `ItemOpCode.BountyStatus = 0x40E4` (S2C, zero `string` fields per `ServerTextNeutralityTests`).
- Add `IBountyStore` (`SqliteBountyStore`, `PostgresBountyStore`, `InMemoryBountyStore`) with schema migration `0032_character_bounties`.
- Derive 4 daily contracts from `IGameplayEntropy` + `dayNumber` (Overworld hunt, Cavern hunt, Ore delivery, Boss hunt) via `BountyService`.

### D5. Waystones (`Waystone = 31`) & `home_recall_scroll` (`362`)
- `WaystoneTravelService` resolves player-owned intact `WoodBed` and `Waystone` coordinates across `WorldDirectory` plus Skyhaven's plaza `Waystone`.
- Fast travel reuses `PortalInteract` (`0x110C`) -> `WorldZoneTransfer` (`0x1134`) for both intra-world and cross-world teleports, requiring zero new wire opcodes and zero database migrations.

## Consequences
- `ProceduralWorldGenerator.GeneratorVersion` remains `1` with zero legacy cleanup logic.
- All S2C packets stay strictly numeric/enum-driven (`ServerTextNeutralityTests`), and all gameplay randomness outside `Carbon.Maps` uses `IGameplayEntropy` (`GameplayEntropyGuardTests`).
