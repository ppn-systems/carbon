# ADR-077: Dungeon Lighting, Boss Crypts & Traps, Alchemy & Cooking, Bounty Board, and Waystones

- **Status:** Accepted
- **Date:** 2026-12-13
- **Branch:** `feature/procedural-caverns`
- **Update 2026-12-25:** `SqliteBountyStore` and `PostgresBountyStore` are one class, `SqlBountyStore`, on both databases.
- **Update 2026-12-25:** `InMemoryBountyStore` is test code, in `tests/shared/Persistence`.
- **Update 2026-12-26:** A hero's board is one row of `bounty_boards` ([ADR-167](ADR-167-one-schema-text-for-both-databases.md) D5); `character_bounties` and the board's own rows are gone.
- **Update 2026-12-26:** A claimed bounty is written with the record that holds its pay, in one commit ([ADR-175](ADR-175-what-a-server-keeps-and-how-it-ends.md) D7).
- **Update 2026-12-26:** [ADR-187](ADR-187-a-journey-takes-time.md): a journey by waystone, recall scroll or balloon takes its time, and leads back where it began.
- **Amended by:** [ADR-195](ADR-195-bounty-ticket-stage-gate.md) (2026-12-27: daily bounties below `bounty.minTicketStage` pay capped gold instead of `lucky_spin_ticket`).
- **Amended by:** [ADR-224](ADR-224-a-bounty-worth-its-rank.md) (proposed 2027-01-02: gold by rank, several rewards in one contract).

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
- Amended by [ADR-194](ADR-194-mines-worth-the-way-down.md): chest loot and trap strength by tier, a trap for each kind of mine, miner's caches.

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

#### Update 2026-12-25: a contract waits for its hunter

- A contract that is accepted, or finished and not collected, keeps the character's board on the day it was accepted, with its slots, progress and turn count. Collecting or giving it up turns the board to the current day at once. Without one the board changes with the day.
- A board is loaded by its newest day that holds such a contract, else by the current day. The cleaning of old days, and the start's cleaning, keep the whole board of that day on both databases.
- The day of a board is the server's: the worlds tick together and a world's clock offset (`/time`) does not move it. The day count still starts again with each run.
- A rank means a strength. The pools follow the starting level alone, for cavern species as for all others: Wood up to 6, Bronze up to 12, Iron 6 to 20, Silver 12 to 30, Gold from 18, Platinum from 24. A hunt is a cavern contract exactly when its species lives there.
- Rolls take the bounty key, derived from the persisted gameplay secret alone (`GameplayDomain.Bounty`), so an accepted contract is the same after a restart. So that a new run offers new contracts, each board has a stamp from the boot-salted key.
- A board keeps rows of its own beside its slots (`BountyBoardRows`): the held contract's target and count, which a changed monster pool must not swap, the stamp and the turns used. No schema change. (Replaced 2026-12-26 by ADR-167 D5: they are columns of the one row.)
- An offered contract is sent with its slot's kind, never the kind of the hidden species.

## Consequences
- `ProceduralWorldGenerator.GeneratorVersion` remains `1` with zero legacy cleanup logic.
- All S2C packets stay strictly numeric/enum-driven (`ServerTextNeutralityTests`), and all gameplay randomness outside `Carbon.Maps` uses `IGameplayEntropy` (`GameplayEntropyGuardTests`).
