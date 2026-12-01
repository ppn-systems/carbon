# Carbon Economy Model

Server-authoritative currencies, loot, crafting, and gold sinks. All tuning lives in `resources/config/{items,loot,recipes,economy,repair}.json` and is verified by `tests/engine/Carbon.Economy.Tests`.
Code: `engine/Carbon.Economy` (wallet, loot, vendor, fees), `engine/Carbon.Items` (catalog, recipes, atomic crafting).

## 1. Core Invariants

1. **Faucets vs sinks**: Faucets (monster gold, vendor sales, diamonds) are balanced by sinks (vendor spread, consumable upkeep, repair fees, station fees, death drops) targeting **35–60% sink share** from level 10+.
2. **Sub-linear income**: Gold grows as `level^0.6`; gear prices and repair/fee sinks scale by tier.
3. **No arbitrage**: Vendors buy at `100%` (consumables scale up to `790%` by level band) and pay `floor(25%)` on sell. Crafting never destroys base value (`outputs >= ingredients`).
4. **Gray mob rule**: Monsters > 8 levels below the player are *trivial* (20% gold, 0 diamonds, no pity progress).
5. **Deterministic & server-authoritative**: Rolls use `DeterministicRandom` seeded with the server-only epoch subkey ([ADR-026](adr/ADR-026-server-secret-gameplay-entropy.md)).
6. **Atomic mutations**: Wallet, vendor, and craft operations commit all-or-nothing on the world tick thread, returning `OpStatus` + reason (`EconomyError` / `CraftFailure`).

## 2. Currencies (`Carbon.Economy.Currency`)

Stored in `Wallet` (not inventory slots): **Gold** (cap `2,000,000,000`), **Diamond** (cap `1,000,000`).
- Balances are non-negative `long`; over-cap credits reject in full.
- Every change increments gap-free `Sequence` and emits `CurrencyLedgerEntry` (`ICurrencyLedger` / `CurrencyLedgerBuffer`).

## 3. Loot (`Carbon.Economy.Loot`)

Tables in `loot.json` (keyed by `lootTableId`, including `water` tables and `rich_ore_vein`):
1. **Guaranteed** entries matching `[minLevel, maxLevel]`.
2. **Weighted** draws (`rolls` + `eliteExtraRolls` [1] / `bossExtraRolls` [3]) from level-eligible entries + `nothingWeight`.
3. **Gold** and **Diamonds**.

Roll path is zero-allocation (`Span<LootDrop>`) using precomputed integer lookup tables. Each table only drops items tagged with its theme or `generic`.

## 4. Gold Faucet

```
mean(level) = round(goldBase × level^0.6)                 (≥ 1 if goldBase > 0)
multiplier  = ×3 elite | ×12 boss, ×(100 + 10×distanceTier)%, ×20% if trivial
gold        = mean × multiplier × uniform(75%..125%)      (70% chance normal; 100% elite/boss)
```

Expected normal income at 120 kills/hour: L1 `slime` ~84 g/h (band 50–900) → L35 `skeleton` ~1,428 g/h (800–3,500) → L100 `demon` ~4,032 g/h (2,000–6,000).

## 5. Diamond Faucet

```
ppm(level) = diamondBasePpm × (100 + 10 × level) / 100
chance     = ppm × 5 elite | × 40 boss, ×(100 + 25×distanceTier)%, cap 50,000 ppm (5%)
trivial    = 0 (no pity)
```

- **Soft pity (`LootPityState`)**: +1 ppm per eligible kill after 10,000 dry kills; guaranteed at 30,000; resets on drop.
- Normal targets: ~0.011–0.035 diamonds/h (L1–100). Tested via 1,000,000-kill Monte Carlo in `EconomySimulationTests`.

## 6. Crafting (`Carbon.Items.Crafting`)

Instant server-side craft on world tick (`InventoryService.Craft` → `CraftingCheckout.TryCraft`), staged atomically on `InventoryDraft`:
- **Stations**: `none` (hand), `workbench`, `forge` (or blacksmith), `stove` (or campfire), `alchemy` (Shrine Keeper NPC). Reach: 5 tiles.
- **Gates**: `unlockLevel` (and `skillLevel`).
- **Multi-output**: `outputs[0]` primary + byproducts; never consumes forge-upgraded gear.
- **Furnace** ([ADR-053](adr/ADR-053-smelting-furnace.md)): `furnace` recipes are never instant crafts. A placed furnace smelts them over time and burns fuel instead of gold (no crafting fee). The `forge` is the anvil only: it forges gear from ingots. See [smelting.md](smelting.md).

### 6.1 Smelting value (base prices, `items.json`)

Traders buy at `basePrice × buyRatio` (ore broker: ores and charcoal; blacksmith: ingots), so the tier-scaled base prices below set the sell prices. One smelt of fuel costs at most 2g (a plank, 2g, burns 1 smelt; a log, 2g, burns 2; coal, 3g, burns 8). An ingot is always worth more than the ore and fuel it takes.

| Tier | Ore (base) | Ingot (base) | Ore per ingot | Fuel per ingot (smelts) | Inputs (ore + fuel) | Ingot − inputs |
| :---: | :--- | :--- | :---: | :---: | ---: | ---: |
| 1 | copper ore (4) | copper ingot (14) | 2 | 1 | 8 + ≤2 | ≥ +4 |
| 2 | iron ore (6) | iron ingot (18) | 2 | 1 | 12 + ≤2 | ≥ +4 |
| 3 | iron ingot (18) + coal flux (3) | steel ingot (28) | 1 | 2 | 21 + ≤4 | ≥ +3 |
| 4 | silverthorn ore (14) | silverthorn ingot (32) | 2 | 1 | 28 + ≤2 | ≥ +2 |
| 5 | emberite ore (24) | emberite ingot (66) | 2 | 1 | 48 + ≤2 | ≥ +16 |
| 6 | starfall ore (45) | starfall ingot (120) | 2 | 1 | 90 + ≤2 | ≥ +28 |
| — | gold ore (20) | gold ingot (55) | 2 | 1 | 40 + ≤2 | ≥ +13 |
| fuel | wood log (2) | charcoal (5) | 1 | 1 | 2 + ≤2 | ≥ +1 |

## 7. Gold Sinks & Balance Simulation

| Sink | Formula / Rule (`economy.json`, `repair.json`) |
| :--- | :--- |
| **Vendor spread** | Buy 100% (`consumablePriceBands`: 100% L1–14 up to 790% L95–100); sell `floor(25%)`. |
| **Repair** | Blacksmith fee: `ceil(basePrice × 30% × rarity% × restored/max)`, min 1g (`rarity%`: 50/100/175/300/400) + materials. Player stations charge 0g ([ADR-028](adr/ADR-028-material-repair-per-item.md)). Items at 0 durability break ([ADR-035](adr/ADR-035-items-break-at-zero-durability.md)). |
| **Station fee** | `(flat + 10% outputs base value) × rarity%` (flat: hand/bench 0, stove 1, forge 2, alchemy 5; rarity%: 100/150/250/400/600). |
| **Death drop** | Level ≥ 10: `clamp(10% carried gold, 2×level, 30×level)` dropped in 1–5 piles (120s owner lock, 300s despawn). Diamonds never drop ([ADR-031](adr/ADR-031-player-death-state-respawn-and-gold-drop.md)). |

`EconomyBalanceSimulatorTests` (seed 2026, 20h across 25 levels) enforces net gold/h bands, **35–60% sink share** (L10+), and **inflation slope 10–40** (both land-only and with ADR-032 water creatures).

## 8. Integration & Tuning

- **Config ownership**: `GameEconomy` builds immutable `ItemRules` from `items.json` + `recipes.json` (hot-reloaded atomically on server, synced to client `SyncedItemCatalog` per ADR-014). `StarterGameCatalog` holds id constants only.
- **Persistence & Sync**: `CharacterRecord` persists `Gold`, `Diamonds`, `WalletSequence`, `DiamondPity` (`0005_character_wallet`). `WalletSync` (`0x1237`) updates client wallet; trading uses village traders (`TraderBuyBatch` / `TraderSellBatch`, ADR-025).
- **Tuning**: Edit `resources/config/*.json` (`economy`, `loot`, `items`, `recipes` hot-reload; `structures`, `monsters`, `spawning` require restart) and verify with `dotnet test tests/engine/Carbon.Economy.Tests`.
