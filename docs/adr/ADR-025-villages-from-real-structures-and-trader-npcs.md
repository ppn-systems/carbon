# ADR-025: Villages Built from Real Structures, Trader NPCs and the Village Blacksmith

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md) — gameplay rolls use a server-only secret, not the world seed
- **Amended**: 2026-11-27 — [Sell basket and buy cart](#sell-basket-and-buy-cart-d18d23) (D18–D23)
- **Scope**: `engine/Carbon.Maps`, `engine/Carbon.Economy`, `contracts/Carbon.Contracts.Items`, `server/Carbon.Application`, `server/Carbon.Infrastructure`, `desktop/`, `resources/config`, `resources/art/structures`
- **Design doc**: [`docs/world/villages-and-traders.md`](../world/villages-and-traders.md)

## Context

Villages previously used non-interactive decorative house landmarks, chunk-border NPC spawning produced duplicate village NPCs, vendors had unlimited flat stock, and `MapHandlers.HandleChunkRequestAsync` omitted `Site*` and `Record*` arrays. Replacing them with real `BuildingGrid` structures, faction ownership, deterministic restocking traders, and staged basket/cart trades unifies villages with player building.

## Decision

### Villages (D1–D11)
- **D1–D2 — Data-Driven Village Templates:** `VillagePlanner` emits `VillagePlot`s using `resources/config/village_buildings.json` (embedded in `Carbon.Maps`, style palettes + ASCII templates; furniture sized by served `structures.json`).
- **D3 — Deterministic Placement:** Stall, smithy, store, and up to 5 houses ring the well facing the square, clear of water and roads (`GeneratorVersion` 15 -> 16).
- **D4 — Idempotent Materialization:** `VillageMaterializer` places `StructureOwners.Village` tiles before serving chunk deltas (`TryCreateChunkDeltaPacket`), skipping already occupied/reserved tiles.
- **D5–D6 — Faction Ownership:** Owner IDs `>= StructureOwners.FactionRangeStart` (`0xFFFF_FFFF_FFFF_FF00`) are faction-owned (player IDs folded below via `ToPlayerOwnerId`). `BuildPermissionTable.CanModify` blocks player dismantling/damage/placement on faction tiles; doors remain usable and monster damage applies normally.
- **D7 — Generator Migration:** `ChunkDelta.MigrateTo` drops faction structures while keeping player edits.
- **D8–D11 — Structures, Roofs, Spawns & Chunk Sync:** Append `StructureType` 16–20 (`SandstoneWall`, `WoodTable`, `WoodShelf`, `MarketStall`, `PlankDeck`). `RoofRenderer` cuts away the player's current room. `SettlementNpcSpawner` spawns once per PoI. `MapHandlers.HandleChunkRequestAsync` copies `Site*` and `Record*` arrays.

### Traders & Blacksmith (D12–D17)
- **D12 — Server-Only Config:** `resources/config/traders.json` (hot-reloads with economy, arbitrage-checked) defines profiles (`merchant`, `general`, `blacksmith`).
- **D13 — Deterministic Epoch Stock:** `TraderStockRoller` rolls stock deterministically for `epoch = floor((unixSeconds + jitter(TraderKey)) / periodSeconds)`; only sold counts are state.
- **D14 — Persistence:** Table `trader_stock(trader_key, epoch, sold, updated_at_utc)` is created idempotently (`CREATE TABLE IF NOT EXISTS`) via `ITraderStockStore`.
- **D15–D17 — Trade & Blacksmith Rules:** `TradeService` runs its own `WorldCommandQueue` drained after the world queue (175 px range, 25% sell spread, stale epoch returns `Conflict`). `MasterBlacksmith` (`ForgeArtisan | Trader`) trades `blacksmith` stock, handles repairs, and opens the ADR-024 forge window.

### Sell Basket and Buy Cart (D18–D23)
- **D18 — Staged UI (`TradeBasket`):** Clicks/drags stage sell/buy lines locally (`36..41` equipment excluded; enhanced items prompt confirmation) until explicit **Sell**/**Buy** press; closing or walking out of range clears lines.
- **D20–D21 — Atomic Validation & Re-Confirm:** Server validates all lines atomically before committing wallet, bag, and sold counts; `PricesChanged` or stale epoch pushes a fresh `TraderStock` for re-confirmation.
- **D22–D23 — Tick Queue:** Batch rides in `WorldCommand.Payload`, copies into `stackalloc` during tick drain, and returns `TradeBatchReceipt` in `WorldMutationOutcome.Revision`.

## Wire (`Carbon.Contracts.Items`)

| Opcode | Packet | Notes |
| :--- | :--- | :--- |
| `0x4040` | `TraderOpen` (C2S) | `TraderNetworkId` |
| `0x4041` | `TraderBuy` (C2S) | Legacy single buy (`Trader`, `Slot`, `Qty`, `Epoch`) |
| `0x4042` | `TraderSell` (C2S) | Legacy single sell (trader, bag slot, `Qty`) |
| `0x4048` | `TraderStock` (S2C) | Profile, `Epoch`, restock timer, stock/sell prices, blacksmith repair quotes (`SerializeOrder` 11–12) |
| `0x4052` | `TraderSellBatch` (C2S) | Trader, parallel slot/item/qty arrays, confirmed total |
| `0x4053` | `TraderBuyBatch` (C2S) | Trader, `Epoch`, parallel slot/item/qty arrays, confirmed total |
| `0x4054` | `TraderBatchResult` (S2C) | Trader, kind, `OpStatus`, `TradeBatchError`, failing line index (`0x4055–0x4057` free) |
