# Prompt #19 — Forge +N rebalance (not OP, tier-scaled grind) and distinct Forge vs Enchant visuals

## Findings & Evidence
- Verified: Forge enhancement is a flat **+12% per level** to weapon/harvest/defense — `ItemEnhancementPolicy.GetStatMultiplier` (`engine/Carbon.Items/Catalog/ItemEnhancementPolicy.cs:30-31`), so +10 = **×2.2**. Used by `ToolUsagePolicy.cs:44,74,140` and `CharacterStatCalculator.cs:69,83`. Durability +10%/level (`:41`).
- Verified (PR #271 review): a +10 copper sword (26 × 2.2 = 57) beats an unenhanced tier-4 demon cleaver (52) — Forge breaks the tier ladder.
- Verified: costs ignore item tier — `resources/config/enhancement.json` levels 0→9 cost 20…2000 gold + stone/iron_ore/iron_ingot/mana_crystal/rough_gem regardless of tier (only `goldRarityPercent` by rarity). Success odds 100%→20%, downgrade from +5, destroy from +8 (ADR-024, `docs/enhancement.md`).
- Owner: "don't let Forge +10 be OP"; MMORPG long grind (same rule as enchanting #16 and gear #13).
- Visuals today: slot background fill + overlay by level (`desktop/Carbon.Desktop.Rendering/Hud/Crafting/EnhancementSlotDecor.cs`, `EnhancementTierStyles.cs`), forge VFX on the anvil (`Effects/ForgeEnhancementVfx.cs`). PR #271 adds an enchant glint. Owner wants Forge and Enchant to look clearly different: **Forge = the item's own colour/sheen changes by level; Enchant = a coloured aura/outline surrounding the weapon/item**, both animated and pretty, in inventory and in hand.

> Scope: `engine/Carbon.Items/Catalog/` (enhancement policy), `resources/config/enhancement.json`, `desktop/Carbon.Desktop.Rendering/` (item icon/slot render, held-weapon render, VFX), `docs/enhancement.md`, `docs/adr/` (amend ADR-024 or new ADR-054), `tests/`.

=== PROMPT START ===

# ROLE
Gameplay Balance Engineer + Client VFX Engineer.

# GOAL
Forge +N becomes a meaningful but bounded, tier-scaled long grind that never lets an item jump the tier ladder, and Forge and Enchant each have a distinct, beautiful pixel-art look on icons and held weapons.

# TASKS — Balance
1. Replace the flat curve with a data-driven per-level table in `enhancement.json` (`statBonusPercentByLevel`), diminishing, total **+35% at +10** (e.g. 0,4,8,12,15,18,21,24,27,31,35). `GetStatMultiplier` reads it (no allocation). Durability bonus: max +50% at +10 (data).
2. **Ladder rule** (test): for every weapon/armour slot and tier N, `+10 tier N` < `+0 tier N+2`, and `+10 tier N + max legal enchant (#16 budget)` < `+0 tier N+2 + 10%`. If a tier gap is too small in item data, report it in the PR rather than bending the curve.
3. **Tier-scaled cost**: gold = `levelGold[lv] × tierGoldMultiplier[itemTier]` (steep, e.g. ×1, ×3, ×10, ×30, ×80, ×200); materials use the item tier's ingot from #18 (copper/iron/steel/silverthorn/emberite/starfall) plus rare catalysts at +7..+10 (rough_gem → tier-specific rare drops). Derive from `economy.json` income like #16 and document hours: +10 on a tier-N item ≈ 10–20 h at tier 1–2, 40–80 h at tier 3–4, 120+ h at tier 5–6 (expected value including downgrade/destroy risk; protection scrolls cost included).
4. Keep ADR-024 outcome odds unless the hours targets need tuning; document any change. Amend ADR-024 (or ADR-054) with the new curve, ladder rule and cost model.
5. Tests: `ForgeCurve_PlusTen_Is35Percent`, `ForgeLadder_PlusTenTierN_WeakerThanTierNPlus2`, `ForgeLadder_WithMaxEnchant_StillBelowTierNPlus2Plus10Percent`, `ForgeCost_ScalesWithItemTier`, `ForgeCost_HoursToPlusTen_MeetsGrindTargets`.

# TASKS — Visuals (pixel-art, respect graphics quality, zero per-frame allocation)
6. **Forge = the item itself changes** (icon in every slot/tooltip AND held weapon/worn armour on the rig): a colour sheen / metal tint by level band — +1–3 subtle bright edge highlight, +4–6 cool steel-blue sheen, +7–8 violet sheen with a slow light sweep across the item, +9 amber, +10 radiant gold with a periodic shine sweep and 2–3 sparkle pixels. Keep a small `+N` badge. Replace the current full slot-background fill (`EnhancementSlotDecor`) with a thin tier-coloured corner/frame so the icon itself carries the effect.
7. **Enchant = a coloured aura surrounding the item** (does not recolour the item): an animated 1-px outline/halo + a few orbiting rune motes around the icon and around the held weapon/armour silhouette; colour by dominant enchant category (offense = crimson, defense = azure, utility = emerald, mixed = shifting), intensity/mote count by number of lines (1–4). Replace/merge the PR #271 glint into this system.
8. Both together must read clearly (forge sheen inside, enchant aura outside). Forge success VFX at the anvil keeps working; add an enchant-success burst matching the aura colour.
9. Screenshots: regenerate an icon sheet showing +0…+10 for one weapon and one armour, enchant 1–4 lines per category, and a combined +10 + 4-line example; plus an in-world held-weapon shot. Look at them yourself and iterate until they are beautiful.
10. Tests: `ForgeVisual_LevelBand_MapsToExpectedStyle`, `EnchantAura_Category_MapsToColour`, `EnchantAura_LineCount_ScalesMotes`, render-path allocation guard if the repo has one.

# CONSTRAINTS
- Based on master after PRs for #18 (smelting) and #16 (enchanting) are merged (verify `CraftingStation.Furnace` and `enchantments.json` exist; else stop and open an issue).
- No wire change expected (levels already on the wire). Layer rules per AGENTS.md. Original visual design.
- Follow `csharp-style`, `performance-aot`, `carbon-engine-ecs`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] Curve/cost in data; ADR amended; `docs/enhancement.md` tables (bonus by level, cost by tier, hours).
- [ ] All named tests pass.
- [ ] Screenshots committed and reviewed.
- [ ] `dotnet build`/`dotnet test` Engine, Server, Desktop test slnx (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/19]`; draft PR to `master`.

=== PROMPT END ===
