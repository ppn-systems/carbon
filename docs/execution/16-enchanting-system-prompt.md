# Prompt #16 — Enchanting system for weapons, armour and tools (balanced, ADR-052)

## Findings & Evidence
- Owner request: Minecraft-like enchanting for weapons, armour and tools, "not OP". Design must be ORIGINAL (own enchant names, numbers and UI), only the general idea (spend XP/materials at a table to roll per-item bonuses) is borrowed.
- Verified: per-item state today is only `ItemId, Quantity, InstanceId, Durability, UpgradeLevel(0..10), FreshnessSeconds` (`engine/Carbon.Items/Containers/ItemSlot.cs:19-25`). There is nowhere to store enchantments.
- Verified: item state crosses the wire in `InventorySlotItem` (`contracts/Carbon.Contracts.Items/S2C/InventorySlotItem.cs:15+`), `InventorySlotChanged`, `EntityEquipmentChanged`, `EntitySpawn` (all carry `UpgradeLevel`), and is persisted by server infrastructure — so enchantments are a **wire + persistence change** → needs an ADR and `WireProtocol.Version` bump from 12 (`contracts/Carbon.Contracts.Common/WireProtocol.cs:28`); ADR-039 says no save compatibility before release.
- Verified: an existing per-item progression already exists — Forge enhancement +0..+10 with outcomes and protection scrolls (`docs/enhancement.md`, ADR-024). Enchanting must be a separate, complementary axis (random utility affixes), not another flat damage multiplier stacked on +10.
- Verified: item stats available to modify: `BaseDamage, CritChance, FloraHarvestDamage, MineralHarvestDamage, ArmorDefense, BonusHealth, BonusMana, AttackSpeedBonus` etc. (`engine/Carbon.Items/Definitions/ItemArchetype.cs:38-66`); status effects in `resources/config/status_effects.json`.
- Depends on prompt #15 (required levels) being merged — enchant power scales with `RequiredLevel`.

> Scope: `docs/adr/` (new ADR-052), `contracts/` (item packets), `engine/Carbon.Items/` (+ combat/stat aggregation where item stats are summed), `server/` (enchant command, persistence), `desktop/` (enchanting UI, tooltip), `resources/config/` (new `enchantments.json`, items/recipes/traders for enchanting materials and table), `resources/art/`, `resources/localization/`, `docs/`, `tests/`.

=== PROMPT START ===

# ROLE
Gameplay Systems Designer-Engineer (items, economy, balance), server-authoritative.

# GOAL
Players can enchant weapons, armour and tools at an Enchanting Table using XP levels + Arcane Dust, rolling 1–3 enchantments from a weighted, item-type-specific pool. Enchantments are meaningful but bounded so a fully enchanted item is at most ~20–25% stronger than an unenchanted +0 item of the same tier, and never better than the next gear tier.

# TASKS
1. **ADR-052 "Enchanting"** (Status: Accepted; `carbon-docs-style`): data model, wire bump 12→13, persistence, balance budget, interaction with Forge +N, alternatives rejected.
2. **Data** `resources/config/enchantments.json` (validated, fail-fast), each enchant: `id` (lower_snake), `appliesTo` (weapon/armor/tool/any + slot filters), `maxRank` (≤ 3, ≤ 5 only for durability), per-rank values, `weight`, `minRequiredLevel`, `incompatibleWith`. Starter set (original names), e.g.:
   - Weapon: `keen_edge` (+% damage, max +8%), `swift_hand` (+attack speed, max +6%), `bleed_rune` (chance to apply existing bleed/poison effect), `life_thirst` (lifesteal max 3%), `beast_bane` (+12% vs. beasts/undead — use existing monster tags or archetype lists).
   - Armour: `warding` (+armor max +8%), `vitality` (+HP flat scaled by required level), `featherstep` (feet: -fall/jump stamina), `thorns_veil` (reflect max 5%), `cold_ward` / `heat_ward` (reduce biome temperature/status duration if that system exists; else skip).
   - Tool: `efficiency` (+harvest damage max +20%), `fortune_touch` (+1 roll chance on harvest drops max 15%), `steady_grip` (-stamina cost).
   - Any: `unbreaking` (durability loss reduced up to 40%), `mending_glow` (slow self-repair; must not trivialise ADR-028 repair costs).
3. **Balance rules** (enforce in code + tests): max 3 enchantments per item; sum of offensive % bonuses ≤ 15%; sum of defensive % ≤ 15%; values scale with the item's `RequiredLevel` band (not player level); enchant cost grows with item tier (XP levels 3/6/10 for 1/2/3 enchant slots of offers, plus Arcane Dust). Re-enchanting rerolls everything (no stacking), costs more each time (+25% per reroll, capped).
4. **Item storage**: add a compact, unmanaged enchant field to `ItemSlot` (e.g. up to 3 × (byte id, byte rank) packed) without heap allocation; non-stackable only. Update every place that copies/compares/serialises `ItemSlot` (codec, persistence/SQLite, wire packets incl. remote equipment if it needs a glint). Bump `WireProtocol.Version` to 13.
5. **Stat aggregation**: apply enchant effects where equipment stats are summed (server authoritative; client prediction mirrors if it already mirrors item stats). Under-levelled items (prompt #15) give no enchant bonuses either.
6. **Enchanting Table**: new placeable structure + recipe (mid-tier materials), interaction opens an Enchanting modal: item slot, 3 offers showing cost and a hint of ONE guaranteed enchant per offer (others hidden "???"), confirm. Server command validates proximity, XP, materials, item type, and rolls with the server entropy service (ADR-026) — deterministic in tests.
7. **Materials/economy**: `arcane_dust` (from salvaging/disenchanting gear and from caster monsters' loot), `enchanting_tome` (rare drop) — add to loot/traders/recipes consistent with `docs/economy.md`. Disenchanting returns some Arcane Dust and removes enchants.
8. **Client**: enchanted items get a subtle animated glint on icon and held weapon (pixel-art friendly, respects graphics quality); tooltip lists enchantments with rank roman numerals and values; localization en/vi.
9. **Docs**: `docs/enchanting.md` (pools, ranks, values, costs, budget table) and link from `docs/enhancement.md`.
10. **Tests** (deterministic):
    - `Enchant_RollsOnlyCompatibleEnchantsForItemType`
    - `Enchant_NeverExceedsThreeEnchantsOrBudgetCaps` (property-style over many seeds)
    - `Enchant_FullyEnchantedItem_LessThanNextTierUnenchanted` (per slot/tier)
    - `Enchant_InsufficientXpOrDust_IsRejected`
    - `ItemSlot_EnchantRoundTrip_CodecAndPersistence`
    - `UnderLevelItem_GivesNoEnchantBonus`
    - `WireProtocol_Version_Is13`

# CONSTRAINTS
- Based on master after prompt #15 merged (verify `RequiredLevel` exists; else stop and open an issue).
- Zero allocations on combat/stat hot paths. Layer boundaries per AGENTS.md. Original names/numbers only.
- Follow `carbon-packets`, `carbon-handlers`, `csharp-style`, `performance-aot`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] ADR-052 Accepted; `WireProtocol.Version == 13`.
- [ ] `enchantments.json` + validator; Enchanting Table placeable + modal + server command.
- [ ] 7 named tests pass.
- [ ] `dotnet build`/`dotnet test` for Engine, Server, Host, Contracts, Desktop test slnx (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/16]`; draft PR to `master` with the balance budget table and a screenshot of the Enchanting modal + an enchanted item tooltip.

=== PROMPT END ===
