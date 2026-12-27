# ADR-082: Lucky Wheel, Fortune Teller NPC, and 16-Wedge Multi-Tier Prize Pool

- **Date**: 2026-12-15
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Items`, `engine/Carbon.Primitives`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `engine/Carbon.Progression`, `engine/Carbon.Configuration`, `server/`, `desktop/`, `resources/`, `tests/`
- **Amends**:
  - [ADR-014](ADR-014-server-authoritative-game-config-sync.md) & [ADR-069](ADR-069-modding-platform-and-mod-packs.md) (adds client-synced `lucky_wheel.json` layout document and server-only `lucky_wheel_odds.json` roll-weight document, both Tier-1 moddable on `"wedges"`)
  - [ADR-026](ADR-026-server-secret-gameplay-entropy.md) (adds `GameplayDomain.LuckyWheel` `"GK_WHEEL"` keyed prize rolls)
  - [ADR-077](ADR-077-daily-bounties-alchemy-and-waystones.md) (consumes `lucky_spin_ticket` `id: 369` awarded by daily bounties and subterranean Boss Crypts)
  - **Amended by:** [ADR-195](ADR-195-bounty-ticket-stage-gate.md) (2026-12-27: daily bounties issue `lucky_spin_ticket` only from `bounty.minTicketStage` up).

## Context

`lucky_spin_ticket` (`id: 369`, *"Lucky Spin Ticket / Vé Vòng Quay May Mắn"*) is already awarded by repeatable 8-tier daily bounty contracts (`BountyBoardPolicy`) and subterranean Boss Crypts (`boss_crypt_warden`), but had no authoritative sink, NPC venue, or Desktop UI. Players accumulated tickets in their backpacks without a reward loop.

## Decision

- **D1 — Split Public 16-Wedge Layout (`lucky_wheel.json`) vs. Server-Only Drop Weights (`lucky_wheel_odds.json`)**:
  - Add `LuckyWheelDocument`, `LuckyWheelTable`, `LuckyWheelWedge`, and `LuckyWheelRewardKind` (`Item`, `Gold`, `Diamond`) under `Carbon.Items.LuckyWheel`, compiled into `ItemRules.LuckyWheel` (and synced via `SyncedItemCatalog` + mod-mergeable on `"wedges"` in `DefaultMergeKeyPolicy`). `lucky_wheel.json` carries **zero** `weight` fields (`JsonUnmappedMemberHandling.Disallow` rejects any accidental weight property), so neither client DLLs nor `ConfigDocument` wire frames ever reveal server drop rates.
  - Add `LuckyWheelOddsDocument`, `LuckyWheelOddsTable`, and `LuckyWheelRoller` under `Carbon.Economy.LuckyWheel` (never referenced by `Carbon.Desktop`), compiled from `resources/config/lucky_wheel_odds.json` into `GameEconomy.LuckyWheelOdds` and listed in `Program.ServerOnlyDocuments` alongside `loot` and `traders`.
  - Shipped `lucky_wheel.json` + `lucky_wheel_odds.json` define **16 distinct wedges** (`weights` summing to `10,000` = `100.00%`) spanning 14 high-utility items (`greater_health_potion`, `dungeon_ward_elixir`, `forge_ward_scroll`, `enchant_scroll_minor`, `ember_tonic`, `rough_gem`, `cleansing_scroll`, `reroll_scroll`, `blessed_forge_scroll`, `enchant_scroll_greater`, `emberite_ingot`, `marrow_cleansing_elixir`, plus 2 Legendary Jackpot wedges `starfall_ingot` ×3 and `enchant_scroll_ancient` ×1) alongside direct `Gold` (`2,000g`, lowered to `1,000g` by prompt 121 to hold the income limit) and `Diamond` (`30`) pouches (`CurrencyReason.LuckyWheel = 19`).
  - Supports both **`1×` spin** (`singleSpinCost: 1`) and **`10×` multi-spin** (`multiSpinCount: 10`, `multiSpinCost: 10`).
- **D2 — Server-Secret Keyed Entropy (`GameplayDomain.LuckyWheel`) & Zero-Bias Pre-Flight Capacity Check**:
  - Add `GameplayDomain.LuckyWheel = 0x4C454548575F4B47UL` (`"GK_WHEEL"`). `LuckyWheelRoller.RollWedge` derives `DeterministicRandom` strictly from `(GameplayKey, tick, playerNetworkId, spinNonce)` — never `WorldSeed` or client-supplied seeds.
  - Before rolling any RNG, the tick-drained spin execution validates: (1) player is alive and bag is not frozen by an open P2P trade ([ADR-059](ADR-059-player-trade.md)), (2) player stands within `VendorRangeSq` (`175 px`) of an NPC bearing `NpcCapabilities.LuckyWheel`, (3) backpack holds `>= ticketCost` tickets (`CreativeMode` spins free), (4) backpack has `>= spinCount` free slots *after* deducting tickets so every possible item roll fits 100% atomically without post-roll rerolling or ground spillage, and (5) `Wallet` has headroom for maximum possible Gold/Diamond payouts.
- **D3 — `FortuneTeller` NPC (`id: 210`, `NpcCapabilities.LuckyWheel`) in Skyhaven & Villages**:
  - Add `NpcCapabilities.LuckyWheel = 1 << 6` and NPC archetype `210` (`fortune_teller`, *"Fortune Teller / Nhà Tiên Tri Vận Mệnh"*) in `npcs.json` with dedicated vector art `resources/art/npcs/fortune_teller.cvg.json`.
  - Place `fortune_teller` in Skyhaven Sanctuary (`resources/maps/skyhaven.json` at south plaza `(0, 5)`) and spawn one dynamically in Overworld village plazas via `SettlementNpcSpawner` (`TraderProfileId: null`).
- **D4 — Wire Contract (`0x40F0` / `0x40F1`) & Tick-Queued Execution**:
  - Add `ItemOpCode.LuckyWheelSpinRequest = 0x40F0` (`C2S`: `NpcNetworkId`, `SpinCount`, `SequenceId`) and `ItemOpCode.LuckyWheelSpinResult = 0x40F1` (`S2C`: `Status`, `Error`, `SequenceId`, `SpinCount`, `WedgeIndices[]`, `RewardItemIds[]`, `RewardQuantities[]`, `TotalGoldWon`, `TotalDiamondsWon`, zero `string` fields).
  - Route through `IWorldInventoryService.SubmitLuckyWheelSpinAsync`, drained on the world tick inside `AuthoritativeWorld`.
- **D5 — Centered Animated Radial Wheel Modal & Prize Showcase on Desktop**:
  - `InteractionKind.LuckyWheel` (`[E]` or Left-Click on `fortune_teller`) opens `LuckyWheelModalWidget` (`HudModalKind.LuckyWheel`), a focused centered window, the wheel beside the list of its prizes (the two jackpots by name in large cells, the others in cells, the item card beside the one under the pointer, and an item wedge in the colour of the item's own rarity), featuring a 16-segment procedural `GeometryBatch` radial wheel with rotating item/currency vector icons, pulsing carnival perimeter bulbs, spring-deflected 12-o'clock pointer with per-peg audio ticks, quintic ease-out landing on the authoritative server wedge (or best wedge on `10×`), `Skip` / `1×` / `10×` controls, celebratory reward showcase tray, and direct hover tooltips on all 16 wheel wedges and reward cards (without exposing raw drop-rate percentages on the HUD).

## Alternatives Considered

- **Placing a New `StructureKind` Tile Instead of an NPC**: Rejected because `VillageMaterializer` stamps structure tiles only once onto unbuilt chunks, whereas `SettlementNpcSpawner` populates existing worlds dynamically without chunk schema churn.
- **Packing Outcomes into `MutationResult.Revision`**: Rejected because a `10×` spin requires 10 wedge indices (`>= 40` bits) plus item/currency totals.

## Consequences

- **Positive**: Completes the Daily Bounty & Boss Crypt ticket loop with 16 diverse rewards, full mod-pack customization, zero client drop-rate leakage (even under binary decompilation or packet inspection), zero probability bias, and tactile animated feedback.
- **Trade-offs**: Adds 2 `ItemOpCode` entries (`0x40F0`, `0x40F1`), 1 synced layout config (`lucky_wheel.json`), 1 server-only weight config (`lucky_wheel_odds.json`), and 1 NPC archetype (`210`); `WireProtocol.Version` stays `1` per [ADR-073](ADR-073-pre-release-protocol-version-baseline.md).
