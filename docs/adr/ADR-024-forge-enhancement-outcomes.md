# ADR-024: Forge Enhancement Outcomes, Protection Scrolls and Result Packets

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md) — gameplay rolls use a server-only secret, not the world seed; amendment 2026-12-01 below (prompt #19) — data-driven +35% curve, ladder rule, tier-scaled cost
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `desktop/`, `resources/config/enhancement.json`, `tests/`, `docs/`

## Context

Forge upgrades (`+0..+10`) previously used hardcoded `ItemEnhancementPolicy` tables, charged no gold, and replied with a bare `MutationResult`. MMO enhancement requires config-driven rates, failure outcomes (no-change, downgrade, destroy), protection scrolls, and explicit result/announcement packets ([docs/enhancement.md](../enhancement.md)).

## Decision

- **D1 — Config (`resources/config/enhancement.json`):** Client-synced and hot-reloadable via `ItemRules` (`EnhancementTable`). Defines per-level weights (per mille, sum 1000) for success/no-change/downgrade/destroy, materials, base gold, `downgradeMinLevel`, `destroyMinLevel`, rarity gold % (replaced by item tier, amendment D8), protection scrolls, and announcement thresholds.
- **D2 — Atomic Engine (`ForgeEnhancer.TryEnhance`):** Validates all costs first, spends gold (`CurrencyReason.Enhancement = 11`), materials, and optional scroll once, rolls deterministically (per ADR-026 secret entropy), and writes the outcome to the slot.
- **D4 / D5 / D6 — Server, Persistence & Scrolls:** Handler tick-queues the attempt (ADR-017) and packs the outcome into `WorldMutationOutcome.Revision` (`ForgeEnhancementReceipt`). No DB schema change. Adds `forge_ward_scroll` (205, vendor) and `blessed_forge_scroll` (206, alchemy recipe 60).

## Wire

- `UpgradeInventoryItem` (`0x4005`): appends `[SerializeOrder(1)] ushort ProtectionItemId` (`0` = none).
- S2C `EnhancementResult` (`0x4031`, replaces `MutationResult` reply to `0x4005`): `Status`, `SlotIndex`, `ItemId`, `Outcome`, `PreviousLevel`, `NewLevel`, `IsDestroyed`, `ProtectionConsumed`.
- S2C `EnhancementAnnouncement` (`0x4032`): `PlayerNetworkId`, `PlayerName`, `ItemId`, `Outcome`, `Level` (broadcast world-wide on `>= announce.successMinLevel` `+7` or item destruction).
- Enum `EnhancementOutcome` (`None`, `Success`, `NoChange`, `Downgrade`, `Destroyed`) in `Carbon.Contracts.Common`.

## Amendment 2026-12-01 — Bounded Curve, Ladder Rule, Tier-Scaled Cost (prompt #19)

The flat +12% per level made +10 a ×2.2 multiplier: a +10 copper sword (57) beat an unenhanced tier-4 demon cleaver (52),
and costs ignored the item tier. The owner wants Forge to be a long MMORPG grind that is never overpowered.

- **D7 — Curve in data.** `enhancement.json` `statBonusPercentByLevel` (`0,4,8,12,15,18,21,24,27,31,35`: +35% at +10,
  diminishing) and `durabilityBonusPercentByLevel` (`0..50`, +5% per level). `EnhancementTable` precompiles both into
  multiplier arrays; `ItemEnhancementPolicy.GetStatMultiplier(rules, level)` and `GetEffectiveMaxDurability(rules, ...)`
  read them without allocating. `RepairTable` takes the enhancement table for the enhanced maximum.
- **D8 — Tier-scaled cost.** `tiers[]` gives each item tier (1..6) a `goldMultiplier` (`1, 14, 160, 320, 1100, 2200`), its
  ingot (copper, iron, steel, silverthorn, emberite, starfall; ADR-053) and a rare catalyst drop. Each `levels[]` row
  has `gold` (1 → 26), `ingots` (1) and `catalysts` (1 for the attempts toward +7..+10). The table compiles one row
  set per tier; an item uses the row set of its `items.json` tier (clamped to 1..6). The rarity gold percent is gone:
  tier already prices the item. `EnhancementStep.Gold` is the fee.
- **D9 — Ladder rule (tests).** For every weapon and armour slot and tier N: +10 tier N < +0 tier N+2, and +10 tier N
  with its best budget-legal enchant set (ADR-052) < +0 tier N+2 + 10%. The shipped items pass with no data change.
- **D10 — Grind targets (tests).** Expected cost from +0 to +10 (fee, ingot, catalyst and scrolls at base price, destroy
  restarts with a replacement item, cheapest scroll choice per level) over the gold income at the tier's level:
  10–20 h at tiers 1–2, 40–80 h at tiers 3–4, 120+ h at tiers 5–6 (shipped: 18.5 / 16.1 / 49.0 / 60.6 / 130.1 / 201.1 h).
  The outcome odds are unchanged.
- **D11 — Visuals.** Forge recolours the item itself by band (edge, steel-blue, violet + sweep, amber, gold + sweep +
  sparkles); the slot keeps only a corner frame and the badge. The enchant aura (ADR-052) is an outline and motes around
  the item, coloured by the dominant category. For other players, `WeaponEnchantLines` on `EntitySpawn` /
  `EntityEquipmentChanged` now carries a packed `EnchantGlow` (lines in bits 0-2, category in bits 4-6): same byte,
  same layout, no protocol version change; a bare line count still reads (as a mixed aura).

Consequences: existing +N items keep their level but lose stats (e.g. +10 is ×1.35, not ×2.2) and their effective max
durability shrinks; stored durability above the new maximum is clamped on load. Worn armour on other players still
shows no forge/enchant effect: the spawn and equipment packets carry no per-armour level, and adding them is a wire
change left for a follow-up ADR. Tables and hours: [docs/enhancement.md](../enhancement.md).
