# ADR-081: Tier-Scaled Weapon Combat Wear, Band-Averaged Upgrade Calibration, and Potential Attribute Respec

- **Date**: 2026-12-15
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Entities`, `engine/Carbon.Items`, `engine/Carbon.Progression`, `engine/Carbon.Economy`, `server/`, `desktop/`, `resources/`, `tools/balance-sim/`, `tests/`
- **Amends**:
  - [ADR-024](ADR-024-forge-enhancement-outcomes.md) & [ADR-052](ADR-052-enchanting.md) (band-averaged kill-gold calibration for Tier 1–2 upgrade grind targets; closes `#285`)
  - [ADR-028](ADR-028-material-repair-per-item.md) & [ADR-035](ADR-035-items-break-at-zero-durability.md) (data-driven per-tier weapon combat wear in `repair.json`; closes `#281`)
  - [ADR-034](ADR-034-retire-gold-attribute-reset.md) & [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md) (delivers consumable Potential Attribute Respec via `marrow_cleansing_elixir` and `CharacterRespecRequest` `0x120A`)

## Context

1. **Fixed Per-Strike Weapon Wear (`#281`)**: `ToolUsagePolicy.EvaluateCombatStrike` deducted a constant `1.5` durability per melee strike (`0.8` hardcoded on ranged shots in `PlayerActionService`) regardless of weapon tier, while `EconomySimulator` (`economy.json -> playerModel.stages`) assumed `2–3` strikes per kill. In real 15–30 strike fights, high-tier blacksmith fees (`30%` of `5,000–10,000g` base price × rarity) required an 8× `maxDurability` workaround (`2,720–3,520`) on Tier 5–6 weapons in `items.json`.
2. **Formula vs. Live Band Income Conflict (`#285`)**: `ForgeBalanceTests` and `EnchanterTests` priced `+0 → +10` and full-enchant grind hours using `ExpectedGoldPerKill × 120` evaluated solely at the *minimum* stage of each tier (`1, 8, 20, 35, 55, 75` — e.g. `126 g/h` at Stage 1 where only `slime`/`crab` spawn for `<5` minutes), whereas `Carbon.BalanceSim` measured `356 g/h` across Tier 1 (`1..7`) and `712 g/h` across Tier 2 (`8..19`), forcing `forge-grind` and `enchant-grind` to remain allowlisted in `BalanceAnalysis.PendingOwnerDecision`.
3. **Post-ADR-080 Build Experimentation**: ADR-034 retired the gold attribute reset UI/wire path specifically to reserve attribute resetting for a consumable item. Now that ADR-080 ships 9 direct attributes (`0..8`) with escalating `Potential (TN)` curves across 12 Dark Fantasy Power Realms, players need an authoritative, zero-exploit way to refund `100%` of spent `TN` and re-specialize between Physical, Arcane, Tank, and Crit/Agility builds.

## Decision

- **D1 — Data-Driven Per-Tier Weapon Combat Wear (`repair.json`, `#281`)**:
  - Extend `RepairDocument` / `RepairTable` (`Carbon.Items.Repair`) with optional `weaponStrikeWearByTier` (indexed `0..6` matching `tierPercent`; default `[1.5]`; shipped `[1.5, 0.3, 0.12, 0.05, 0.05, 0.01, 0.01]`) and `toolCombatStrikeWear` (default `2.2`).
  - `ToolUsagePolicy.EvaluateCombatStrike` resolves `rules.Repair.GetCombatStrikeWear(def.Category, rules.GetItemTier(def.Id))`, and `PlayerActionService` ranged attacks apply `rangedEval.DurabilityLoss` instead of a separate hardcoded constant.
  - Revert Tier 5–6 weapon `maxDurability` in `items.json` from `2,720–3,520` back to natural `340–440` progression, update `economy.json -> playerModel.stages.strikesPerKill` to realistic combat strike counts (`[9, 18, 22, 22, 18]`), and restore `fightSeconds`-derived strike wear in `Carbon.BalanceSim`.
- **D2 — Band-Averaged Kill-Gold Calibration & Zero `PendingOwnerDecision` (`#285`)**:
  - Add `GameEconomy.EstimateBandKillGoldPerHour(int minLevel, int maxLevel)` averaging normal monster gold across each tier's full reference stage band (`1..7, 8..19, 20..34, 35..54, 55..74, 75..100`) at the combat engagement pace implied by `playerModel.stages.strikesPerKill`.
  - Calibrate Tier 1–3 upgrade bases (`enhancement.json` `goldMultiplier`: `[8, 24, 160, 320, 1100, 2200]`; `enchantments.json` `baseGoldByTier`: `[530, 1280, 1850, 1850, 2400, 3000]`), emptying `BalanceAnalysis.PendingOwnerDecision` (`Count == 0`).
- **D3 — Exact 100% `Potential (TN)` Refund & Vital Clamping**:
  - `ProgressionConfig.ComputeTotalSpentPotential(CharacterProgressionState)` sums `GetAttributeCost(attr).ComputeBatchCost(0U, steps)` across `PrimaryAttributeId` `0..8` using 128-bit saturating arithmetic.
  - `CharacterProgressionService.TryResetAttributes(PlayerState, out ulong refundedPotential)` rejects (`OpStatus.Conflict`) when `0` attribute steps are allocated (never wasting an item), clears all 9 attribute step counts to `0`, saturating-adds `refundedPotential` to `PlayerState.Potential`, preserves `Power (SM)`, learned `SkillRanks`, `EquippedSkillSlots`, and active `TrainingSkillId`, clamps `Health`/`Mana`/`Stamina` to new derived maxima (`Health >= 1` when alive), marks persistence dirty, and queues `PlayerStatsSync` + AoI `EntityEquipmentChanged` (`MaxHealth`).
- **D4 — `marrow_cleansing_elixir` ("Tẩy Tủy Đan"), 3 Sources & Trader `diamondPrice` Override**:
  - Add `marrow_cleansing_elixir` (`id: 370`, `category: "consumable"`, `rarity: "epic"`, `tier: 4`, `basePrice: 800`, `vendorBuyable: false`, `resetsAttributes: true`, `tags: ["generic", "potion"]`) to `items.json` with a dedicated vector blueprint (`marrow_cleansing_elixir.cvg.json`).
  - Add optional `diamondPrice` (`long`) on `TraderStockEntry` / `TraderStockSlot` so `TraderStockRoller.UnitPrice` uses `diamondPrice` when `currency == CurrencyKind.Diamond` while preserving Gold `basePrice` (`800g`) for recipe value integrity (`Recipes_NeverDestroyBaseValue`).
  - Obtainable via: (1) High-tier Alchemy (`id: 192: refine_marrow_cleansing_elixir`), (2) Subterranean Boss Crypts (`boss_crypt_warden`, `CavernChestLootRoller`) & regional World Bosses, and (3) Tome Merchant (`scroll_merchant`, `25` Diamonds).
- **D5 — Dual Usage Paths & Character Sheet Confirmation Modal (`0x120A`)**:
  - **Hotbar Consumable**: Using `marrow_cleansing_elixir` on the hotbar invokes `PlayerActionService.TryUseConsumable`, consuming `1` stack unit on success.
  - **Character Sheet `[C]` Direct Respec**: Add C2S `CharacterRespecRequest` (`EntityOpCode.CharacterRespecRequest = 0x120A`), queued through `WorldCommandKind.CharacterRespec` (registered in `WorldCommandExecutor.IsBagCommand` so active P2P trades freeze bag consumption). Scans bag slots `0..35` for any `resetsAttributes` item (free in Creative Mode), consumes `1`, refunds `100% TN`, syncs the modified bag slot + stats, and triggers cleanse VFX.
  - **Desktop UI/UX**: `CharacterSheetModalWidget` renders a header `[Respec (xN)]` / `[Tẩy Tủy (xN)]` button next to `< Bag` that opens `RespecConfirmPopupWidget` (3-pass top-overlay scrim card showing exact `+{tn} TN` refund, item cost & owned count, source hint when `0` owned, and `[Confirm]` / `[Cancel]` actions).

## Alternatives Considered

- **Re-enabling Gold Attribute Resets**: Rejected per ADR-034; gold sinks are already dedicated to repairs, station fees, `+10` forging, and exponential enchanting, whereas an epic alchemy/crypt/diamond consumable creates meaningful dungeon, crafting, and trade demand.
- **Keeping `PendingOwnerDecision` for `#285`**: Rejected; evaluating tier income across the full stage band rather than Stage 1 (`slime`-only) removes the artificial mathematical contradiction and makes every `BalanceSim` critical rule active in CI.

## Consequences

- **Positive**: `BalanceAnalysis.PendingOwnerDecision` reaches `0` entries; Tier 5–6 weapon durability values return to normal `340–440` scales; players can freely experiment with all 9 ADR-080 attributes via hotbar or Character Sheet `[C]` without risking accidental 0-point consumption or P2P trade bag races.
- **Trade-offs**: Adds 1 C2S opcode (`0x120A`), 1 item (`370`), and 1 alchemy recipe (`192`); pre-release `WireProtocol.Version` remains `1` per [ADR-073](ADR-073-pre-release-protocol-version-baseline.md).
