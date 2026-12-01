# Prompt #16 — Enchanting system for weapons, armour and tools (balanced, ADR-052)

## Findings & Evidence
- Owner request: Minecraft-like enchanting for weapons, armour and tools, "not OP"; XP is scarce so enchanting uses an Enchanting Scroll + gold; each use adds ONE random enchant with a random level; 3–4 lines max (expandable later); repeatable with rising cost; many enchant types. Design must be ORIGINAL (own enchant names, numbers and UI), only the general idea (spend XP/materials at a table to roll per-item bonuses) is borrowed.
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
Players enchant weapons, armour and tools by consuming an **Enchanting Scroll + gold** (no XP cost — XP is scarce). Each use adds **exactly ONE** random enchantment line with a **random level (rank)** to the item. Items hold up to **3 lines by default, 4 for high tiers** (data-driven cap so it can be raised later). Enchanting can be repeated; **each additional enchant on the same item costs more**. Many enchant types exist, but totals are budget-capped so nothing is OP.

# TASKS
1. **ADR-052 "Enchanting"** (Status: Accepted; `carbon-docs-style`): scroll + gold model, data model, wire bump 12→13, persistence, budget, interaction with Forge +N (separate axis), alternatives rejected (XP-cost table).
2. **Data** `resources/config/enchantments.json` (validated, fail-fast):
   - `limits`: `maxLinesDefault: 3`, `maxLinesHighTier: 4`, `highTierMinItemTier: 4` (data only, so future patches can raise caps), `offenseBudgetPercent: 15`, `defenseBudgetPercent: 15`, `utilityBudgetPercent: 25`.
   - `ranks`: levels I–V with roll weights depending on scroll grade (e.g. Minor scroll: I 60 / II 30 / III 10; Greater: I 25 / II 40 / III 25 / IV 10; Ancient: II 20 / III 40 / IV 30 / V 10). Rank V only from Ancient scrolls. Each enchant has its own `maxRank` (≤ 5) and per-rank values.
   - `enchants[]`: `id` (lower_snake, ORIGINAL names), `category` (offense/defense/utility), `appliesTo` (weapon/armor/tool/any + slot filters), `maxRank`, per-rank `values`, `weight`, `minItemTier`, `incompatibleWith`. A duplicate id cannot appear twice on one item.
   - Pool of **≥ 24 enchants**, e.g.:
     - Weapon (≥ 8): keen_edge (+% damage), swift_hand (+attack speed), bleed_rune (chance bleed/poison via existing status effects), life_thirst (lifesteal ≤ 3%), beast_bane / undead_bane / elemental_bane (+% vs. monster families from existing tags/archetype lists), crit_focus (+crit chance), mana_siphon (mana on hit), executioner (+% vs. targets < 25% HP), cleave_echo (small splash on melee), long_reach (bows/staffs: +projectile speed/range).
     - Armour (≥ 8): warding (+armor %), vitality (+HP scaled by item `RequiredLevel`), arcane_lining (+mana), thorns_veil (reflect ≤ 5%), featherstep (feet: −jump/fall stamina), swift_boots (feet: +move speed ≤ 4%), poison_ward / burn_ward / frost_ward (−duration of matching status), second_wind (stamina regen), steadfast (knockback/recoil resistance).
     - Tool (≥ 5): efficiency (+harvest damage), fortune_touch (+chance of +1 drop ≤ 15%), steady_grip (−stamina cost), lumberjack / prospector (bonus vs. wood / ore), gatherers_luck (rare drop chance).
     - Any (≥ 3): unbreaking (−durability loss ≤ 40%), mending_glow (slow self-repair, must not trivialise ADR-028 repair), lightweight (−stamina while equipped tiny %).
3. **Enchant scrolls** (new items, icons, en/vi): `enchant_scroll_minor` (item tier ≤ 3), `enchant_scroll_greater` (tier ≤ 5), `enchant_scroll_ancient` (any tier, rare). Sources: crafted from Arcane Dust + monster materials (incl. #12 materials), rare monster/boss drops, limited trader stock. Also `cleansing_scroll` (removes one chosen line, refunds nothing) and `reroll_scroll` (rerolls the rank of one chosen line).
4. **Enchant action** (server authoritative, entropy service ADR-026, deterministic in tests): use a scroll on an item in the Enchanting UI → validate item type/tier vs scroll grade, line cap, gold, budget caps → pick ONE enchant from the weighted, compatible pool (excluding ones already on the item and incompatible ones) → roll its rank by scroll grade → append the line. If the pool is empty or caps would be exceeded, the attempt is refused BEFORE consuming anything.
5. **Cost**: gold cost = `base(itemTier) × 1.6^(enchantCountEverAppliedToThisItem)` (track a per-item enchant counter, capped growth e.g. ×20), so each repeat costs more; scroll is always consumed on success. Document the table. Keep gold sinks consistent with `docs/economy.md`.
6. **Balance rules** (code + tests): per-item category budgets (offense ≤ 15%, defense ≤ 15%, utility ≤ 25% where % applies); a fully enchanted item of tier N must stay weaker than an unenchanted +0 item of tier N+2 and less than ~25% stronger than unenchanted tier N; under-levelled items (prompt #15) give no enchant bonuses.
7. **Item storage**: compact unmanaged enchant data on `ItemSlot` — up to 4 × (byte enchantId, byte rank) + byte enchantCounter, no heap allocation, non-stackable items only; update codec, persistence/SQLite, all item packets; bump `WireProtocol.Version` to 13.
8. **Stat aggregation**: apply enchant effects where equipment stats are summed (server authoritative; client prediction mirrors if it mirrors item stats today); status/elemental hooks only via existing systems.
9. **Client**: Enchanting UI (opened from the Forge/anvil or a new Enchanting Table placeable — pick the lower-cost option and justify): item slot, scroll slot, shows current lines, next cost, line cap, possible pool hint; result animation; enchanted items get a subtle pixel-art glint (respects graphics quality); tooltip lists lines as "Keen Edge III (+6% damage)" with roman ranks; en/vi localization.
10. **Docs**: `docs/enchanting.md` (pool table, ranks/values, scroll grades & rank odds, cost curve, budgets, line caps) and link from `docs/enhancement.md` + `docs/economy.md`.
11. **Tests** (deterministic):
    - `Enchant_AddsExactlyOneLinePerUse`
    - `Enchant_RankDistributionMatchesScrollGrade` (many seeds, tolerance)
    - `Enchant_RespectsLineCap_ThreeDefault_FourHighTier`
    - `Enchant_CostGrowsWithEachEnchant`
    - `Enchant_NeverDuplicatesOrViolatesIncompatibility`
    - `Enchant_NeverExceedsCategoryBudgets` (property-style over many seeds)
    - `Enchant_FullyEnchantedTierN_WeakerThanTierNPlus2` 
    - `Enchant_RefusedAttempt_ConsumesNothing`
    - `ItemSlot_EnchantRoundTrip_CodecAndPersistence`
    - `UnderLevelItem_GivesNoEnchantBonus`
    - `EnchantCatalog_HasAtLeast24Enchants_AllCategories`
    - `WireProtocol_Version_Is13`

# CONSTRAINTS
- Based on master after prompt #15 merged (verify `RequiredLevel` exists; else stop and open an issue).
- Zero allocations on combat/stat hot paths. Layer boundaries per AGENTS.md. Original names/numbers only.
- Follow `carbon-packets`, `carbon-handlers`, `csharp-style`, `performance-aot`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] ADR-052 Accepted; `WireProtocol.Version == 13`.
- [ ] `enchantments.json` (≥ 24 enchants, ranks I–V, line caps 3/4, budgets) + validator; scrolls (minor/greater/ancient/cleansing/reroll) with icons, recipes, drops, trader stock.
- [ ] Enchanting UI + server command; one line per use; rising gold cost.
- [ ] 12 named tests pass.
- [ ] `dotnet build`/`dotnet test` for Engine, Server, Host, Contracts, Desktop test slnx (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/16]`; draft PR to `master` with balance/budget tables and screenshots of the Enchanting UI and an enchanted item tooltip.

=== PROMPT END ===
