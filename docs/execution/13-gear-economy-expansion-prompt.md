# Prompt #13 — Gear & economy expansion: endgame sets, accessories, material sinks, trader buy lists

## Findings & Evidence
- Verified (`resources/config/items.json`, 95 items): armour exists only as tier 1–2 full sets (4 slots) and a partial tier 3 (head+chest) plus two loose heads (tier 3, tier 5); weapons top out at tier 4; only **2 accessories** (tiers 2 and 4) and only one accessory slot is used (`Accessory1`).
- Verified: player level cap 99 (`progression.json:3`), monsters scale to L100 (`economy.json` `maxLevel`), endgame band L50–80 (`spawning.json` `level.bands`) — no gear tier targets L50+.
- Verified (script over `loot.json`/`recipes.json`/`traders.json`): most monster materials (`ash_essence`, `beast_pelt`, `blood_vial`, `bone_dust`, `demon_horn`, `ectoplasm`, `ember_shard`, `orc_tusk`, `slime_core`, `slime_gel`, `stone_core`, `wolf_fang`, ...) cannot be sold to any trader and feed only 1–3 recipes, so surplus drops are dead weight.
- Prompt #12 adds 16 new monster materials (ids 231–246) — this prompt runs AFTER #12 is merged and must use them.
- Docs: `docs/economy.md` (sub-linear income, tier-scaled sinks), `docs/enhancement.md`, `docs/villages-and-traders.md`.

> Scope: `resources/config/` (items, recipes, traders, loot, economy, repair), `resources/art/items/`, `resources/art/catalog.cvg.json`, `resources/localization/`, `docs/economy.md`, `tests/`.

=== PROMPT START ===

# ROLE
Game Economy Designer + Technical Artist.

# GOAL
Every monster material has at least one meaningful use and a trader sell price; players have a gear path to level 99 with themed sets built from biome materials; accessories become a real build choice.

# TASKS
1. Material sinks: every resource dropped by any loot table must be (a) an ingredient in ≥ 2 recipes and (b) sellable to ≥ 1 trader at a tier-scaled price (follow price rules in `docs/economy.md`). Add recipes as needed.
2. Armour sets — complete tier 3 (legs+feet) and add 3 new 4-piece sets, each crafted from biome materials of #12/#existing monsters and themed to a playstyle:
   - Tier 4 "Wildhide" (boar/panther/lurker hides — evasion/speed, L35–55)
   - Tier 5 "Chitin Warplate" (chitin_plate, heartwood, golem cores — armour, L55–75)
   - Tier 6 "Stormscale" (storm_feather, salamander_scale, demon/abyss mats — damage/mana, L75–99)
   Use only existing stat fields; scale numbers smoothly from existing tiers (show the curve in the PR).
3. Weapons: one tier 5 and one tier 6 weapon per existing weapon family (sword, axe, bow, staff, hammer as present), recipes from the same materials.
4. Accessories: add 8 rings/amulets (tiers 2–6) with distinct small bonuses using existing stat fields; enable `Accessory2` only if the slot already exists in contracts/inventory — otherwise keep one slot and do NOT add a wire change.
5. Consumables: 4 new biome potions/foods using new materials (e.g. resin salve, venom antidote, silk bandage, ember tonic) using existing effect hooks (`food.json`, `status_effects.json`).
6. Traders: add buy lists for monster materials and sell lists for new consumables in the appropriate villages (`traders.json`), keep the gold economy sub-linear.
6b. Every new equippable item gets `requiredLevel` from the tier→level table added by prompt #15 (`docs/progression.md`); tier 4 L35, tier 5 L55, tier 6 L75.
7. Icons for every new item (`resources/art/items/`, ≥ 6 shapes for gear, ≥ 4 for consumables/materials, style per `resources/art/README.md`), catalog entries, en/vi localization.
8. Docs: update `docs/economy.md` with a gear-tier table (tier → level band → set → key materials) and a "material → uses" table.
9. Tests:
   - `Loot_EveryDroppedResource_HasTwoRecipeUses`
   - `Loot_EveryDroppedResource_IsSellableToATrader`
   - `Armor_EveryTier1To6_HasFullFourPieceSet`
   - `GearStats_IncreaseMonotonicallyByTier` (per slot)
   - item art tests already in repo must pass for new icons.
   - regenerate `docs/screenshots/items_showcase.png` and look at it.

# GRIND / PACING (owner rule — overrides softer numbers above)
- This is an MMORPG: progression must be a long-term grind. Derive costs from the real income formulas (`economy.json` gold per kill, `loot.json` drop rates, smelting fuel/time from #18) and document hours-to-obtain per tier.
- Targets: a full tier-N armour set + weapon ≈ 3–6 hours of play at tier 1–2, ≈ 15–30 h at tier 3–4, ≈ 50–100 h at tier 5–6 (materials + gold + smelting time). Rarer tiers must need rare drops (elite/boss/rare veins), not only common mats.
- Add test `GearCost_HoursToObtain_MeetsGrindTargets` computing expected hours per tier from config.

# CONSTRAINTS
- Must be based on master AFTER prompts #12, #15 and #18 (smelting) are merged; tier 4/5/6 metal gear must use silverthorn/emberite/starfall ingots from #18 (also verify `RequiredLevel` exists) (verify `boar_tusk` exists in items.json; if not, stop and open an issue).
- No wire changes; no new stat fields; no new equipment slots unless already present.
- Follow `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] 4 named tests pass; existing Items/Economy/art tests pass.
- [ ] Gear tier table + material-uses table in `docs/economy.md`.
- [ ] `dotnet build`/`dotnet test` `tests/Carbon.Engine.Tests.slnx` + `tests/Carbon.Desktop.Tests.slnx` (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/13]`; draft PR to `master` with stat-curve table and showcase.

=== PROMPT END ===
