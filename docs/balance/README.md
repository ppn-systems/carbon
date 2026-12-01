# Whole-game balance simulation (prompt #22)

`tools/balance-sim` plays one average character from level 1 to 99 against the shipped `resources/config`, kill by
kill. It checks every grind target together: XP curve, loot and gold, gear recipes, smelting, forge, enchant, repair,
deaths and boss lairs. `balance-report.md` and the CSV files in this folder are its output for the standard profile.

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release              # writes docs/balance, exit 1 on a critical violation
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release -- --key 7    # another deterministic run
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release                         # CI: BalanceSim_StandardProfile_NoCriticalViolations
```

## What is real and what is assumed

Every rule comes from the engine. The tool loads the config through `ConfigCatalog` and then calls
`GameEconomy.Load`, `CreatureContent.FromJson` and `ProgressionConfig.LoadFromJson`. It uses the following engine code:

- Monsters: `MonsterScaling`, `MonsterRankPolicy` (rank roll, stats, XP, bonus rolls) and the spawn tables with the
  spawner's elite-variant swap.
- Character: kill XP from `ProgressionConfig`, `LootRoller` with pity, `CharacterStatCalculator`, `ProgressionConfig.Mitigate`
  and evasion.
- Weapons and repairs: `ToolUsagePolicy` damage and wear, `ArmorDamageMitigation` on a probe entity, `RepairTable`
  quotes and `DeathGoldPenalty`.
- Gold and gear: `PriceBook` and `VendorExchange`, the recipe and smelting catalogs, `ForgeEnhancer` and `Enchanter`.

Every gold movement goes through a real `Wallet`. The gold table is its ledger, not a formula.

Two server rules are mirrored because a tool may not reference `server/`:

- The swing cooldown: `max(10, tickRate / 2)` ticks divided by attack speed.
- Bane and executioner lines (`EnchantStrikeHooks`): bane only counts against its `enchantments.json` family, and
  executioner only below 25 % health.

The player's behaviour is set in `BalanceProfile` and printed at the top of the report:

- 18 s between fights; time split 75 % fighting, 15 % mining, 10 % in town.
- Gear first: 85 % of kills go to the monster (or vein) that drops a missing material, at the best level up to the
  character's own. The next tier is made ahead in the last 30 % of a band.
- Station repairs with materials when gold is short, otherwise the blacksmith.
- Bosses: a party of four, a quarter of a lair attempt per hour.
- Deaths scale with how dangerous the fights are.

## Rules (task 3)

| Rule | Severity | Check |
| --- | --- | --- |
| `gear-missed` | Critical | A tier's kit is not worn in every slot before its band ends, so the tier is skipped. |
| `tier-skip` | Critical | A slot jumps past a tier it never held. |
| `gear-early` | Critical / warning | A piece is worn more than 30 % of the previous band before its tier (critical). The whole kit is affordable that early (warning). |
| `op-boss` | Critical | A legal build (+0/+10, no or best legal enchant) kills a same-level land boss solo in under 60 s and survives. |
| `op-ladder` | Critical | Tier N at +10 with its best enchants is as strong as a +0 tier N+2 character at the same level. |
| `gold-inflation` | Critical | The wallet grows over the last three bands while the endgame sinks fall below `designTargets.sinkShare`. |
| `gear-late` | Warning | A kit is complete more than 30 % into its band. |
| `forge-grind`, `enchant-grind` | Warning | +10 or a full enchant falls outside the owner's hour targets when measured against real income. |
| `ttk-outlier` | Warning | A biome monster takes more than 2.5× the level's median time-to-kill, or less than 0.4×. |
| `gold-sinks`, `pacing`, `dead-material` | Warning | Sinks are under the design share, a level takes over 3× the previous one (or under ⅓), or a material is used under 5 %. |

## Findings on the shipped config (before tuning)

1. **Levelling outruns every gear tier.** Level 99 took 69 h, and no tier's kit was complete inside its band
   (7 critical). The owner's kit targets add up to at least 136 h (3–6 h for tiers 1–2, 15–30 h for 3–4, 50–100 h for 5–6).
   That cannot fit in the ~100 h time-to-level of `docs/progression.md` §5. That curve's model also leaves out the rank
   XP of ADR-048: an elite or higher rank pays `eliteMultiplier` ×2 on top of the rank's ×2.2–5. The real game
   therefore levels about 3.5× faster than the documented curve.
2. **Repairs eat the late game.** Weapons lose 1.5 durability per strike (a code constant). A real fight takes 15–25
   strikes, so a tier-5 weapon needs a repair every ~7 kills. The blacksmith fee is 30 % of base price × rarity
   (epic 300 %, legendary 400 %), and #13 raised tier 5–6 prices to 6–25k. Repairs took 75–77 % of all income from
   level 55, and the character could never afford a tier-5 or tier-6 kit.
3. **Stone cores are out of reach for tier 5.** The chitin set needs ~144 `stone_core`, which only level 10–40 golems
   drop. A level-55 character keeps 3 % of those drops under the item-drop level penalty. The gear grind test misses
   this because it farms each table at the table's own level.
4. **Forge and enchant cost fewer hours than designed** when measured against real income. Vendor sales roughly double
   the kill gold that the forge and enchant tests price against. These are warnings and were not tuned.
5. **Unused materials:** `stone_chunk`, `slime_gel`, `bone_dust`, `crude_iron`, `gold_ore`, `ember_shard`,
   `storm_feather` and `salamander_scale` are almost only vendor trash (full list in `materials.csv`).
6. **Nothing overpowered.** The fastest same-level boss kill by any legal build is 41 s, but every such build dies
   first, so the kill is not reachable solo. Tier N maxed reaches at most 0.95× a +0 tier N+2 character (after #280
   raised tier 5–6 weapon damage).

## Data-only tuning

| File | Change | Why |
| --- | --- | --- |
| `progression.json` | `xpToNext` anchors L1 450 → 14,500 … L98 870k → 5.26M | Each band now lasts long enough for its kit (finding 1). The owner rule is a long grind, and the kit targets stay. |
| `repair.json` | `blacksmithFee.rarityPercent` epic 300 → 150, legendary 400 → 60 | Tier 5–6 base prices already carry their value (finding 2). Epic stays at 150 % so `EconomySimulator`'s tier-4 epic weapons keep the designed sink share. The common, uncommon and rare fees the tests pin are unchanged. |
| `items.json` | `maxDurability` ×8 on the four tier-5 weapons, ×4 on the four tier-6 weapons | A repair every 30–60 kills instead of ~7 (finding 2). |
| `monsters.json`, `loot.json` | `rock_golem` and the `golem` table: levels 10–40 → 10–70 | `stone_core` has a source at tier-5 levels (finding 3). |

### Before / after (standard profile, run key 22)

| | Before | After |
| --- | ---: | ---: |
| Hours to level 99 | 69 | 319 |
| Kills | 3,358 | 26,544 |
| Critical violations | 7 | **0** |
| Warnings | 22 | 40 |

| Hours at level | 8 | 20 | 35 | 55 | 75 | 99 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Before | 0.2 | 1.1 | 2.8 | 9.8 | 25.6 | 68.6 |
| After | 6.6 | 18.0 | 47.0 | 116.2 | 192.3 | 319.4 |

| Tier kit complete at level (band) | T1 (1–7) | T2 (8–19) | T3 (20–34) | T4 (35–54) | T5 (55–74) | T6 (75–99) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Before | never | never | never | never | never (1 slot skipped) | never |
| After | 7 | 15 | 25 | 49 | 65 | 82 |

| Levels | Repairs / income before → after | Sink share before → after | Wallet at band end before → after |
| --- | ---: | ---: | ---: |
| 1–7 | 2 % → 10 % | 9 % → 68 % | 51 → 1,266 |
| 8–19 | 13 % → 18 % | 16 % → 98 % | 764 → 1,586 |
| 20–34 | 52 % → 40 % | 89 % → 98 % | 1,087 → 2,578 |
| 35–54 | 44 % → 34 % | 78 % → 92 % | 3,807 → 23,204 |
| 55–74 | 77 % → 41 % | 99 % → 103 % | 4,052 → 10,914 |
| 75–99 | 78 % → 23 % | 101 % → 96 % | 2,427 → 47,746 |

The run is robust: keys 5, 7, 22, 99 and 1234 all end with 0 critical violations, in 311–342 h (on `master` after #280).
`TimeToLevelSimulationTests` now pins the new curve in its own model, which leaves out rank XP and gives ~1,150 h.
This simulation, which includes rank XP, measures ~320 h.

## Left open

- The remaining warnings: late kits (T1–T5 complete 30–75 % into their band), forge and enchant hours against real
  income, and unused materials. These are design choices, not owner-rule breaks.
- Code-level and pre-existing problems are filed as issues:
  - #281: the fixed per-strike wear against durability.
  - #282: three `ForgeBalanceTests` failed on `master`. #280 has since fixed them (merged here).
  - #283: rank XP stacks the elite multiplier.
