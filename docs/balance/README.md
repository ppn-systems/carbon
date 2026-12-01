# Whole-game balance simulation (prompt #22)

`tools/balance-sim` plays one average character from level 1 to 99 against the shipped `resources/config`, kill by
kill. It checks every grind target together: XP curve, loot and gold, gear recipes, smelting, forge, enchant, repair,
deaths and boss lairs. `balance-report.md` and the CSV files in this folder are its output for the standard profile.

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release              # writes docs/balance
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release -- --key 7    # another deterministic run
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release                         # CI: BalanceSim_StandardProfile_NoCriticalViolations
```

The tool exits 1, and the CI test fails, on any critical violation that no pending owner decision covers (below).

## What is real and what is assumed

Every rule comes from the engine. The tool loads the config through `ConfigCatalog` and then calls
`GameEconomy.Load`, `CreatureContent.FromJson` and `ProgressionConfig.LoadFromJson`. It uses the following engine code:

- Monsters: `MonsterScaling`, `MonsterRankPolicy` (rank roll, stats, XP, bonus rolls) and the spawn tables with the
  spawner's elite-variant swap.
- Character: kill XP from `ProgressionConfig`, `LootRoller` with pity, `CharacterStatCalculator`,
  `ProgressionConfig.Mitigate` and evasion.
- Weapons and repairs: `ToolUsagePolicy` damage and wear, `ArmorDamageMitigation` on a probe entity, `RepairTable`
  quotes and `DeathGoldPenalty`.
- Gold and gear: `PriceBook` and `VendorExchange`, the recipe and smelting catalogs, `ForgeEnhancer` and `Enchanter`.

Every gold movement goes through a real `Wallet`. The gold table is its ledger, not a formula.

Three engine or server values are mirrored because the tool may not reference them:

- The swing cooldown: `PlayerActionService.GetAttackCooldownTicks`, 0.5 s at 30 Hz.
- The executioner threshold: `EnchantStrikeHooks.ExecuteHealthFraction`, 25 % health. Bane lines only count against
  their `enchantments.json` family.
- The lair minimum distance: `LandBossLairSource`, `max(1800, activationRadius × 1.4)`.

`tests/server/Carbon.Host.Tests/BalanceSimMirrorTests.cs` pins the first two against the server.

The player's behaviour is set in `BalanceProfile` and printed at the top of the report:

- 18 s between fights; time split 75 % fighting, 15 % mining, 10 % in town.
- Gear first: 85 % of kills go to the monster (or vein) that drops a missing material, at the best level up to the
  character's own. The next tier is made ahead in the last 30 % of a band.
- Repairs at the blacksmith when there is spare gold, otherwise station repairs with materials.
- Bosses: a party of four, a quarter of a lair attempt per hour.
- Deaths scale with how dangerous the fights are.

## Rules

| Rule | Severity | Check |
| --- | --- | --- |
| `gear-late` | Critical | A kit is complete more than 30 % of its band (at least 2 levels) after the tier's required level. |
| `gear-missed` | Critical | A kit is not complete before its band ends. |
| `gear-early` | Critical | A piece is worn more than 30 % of the previous band (at least 2 levels) before its tier. Whole kit affordable that early: warning. |
| `tier-skip` | Critical | A slot jumps past a tier it never held. |
| `op-boss` | Critical | A legal build (+0/+10, no or best legal enchant) kills a same-level land boss in under 60 s, solo, whether or not it survives, at any level a lair can exist (level 2+). |
| `op-ladder` | Critical | Tier N at +10 with its best enchants is as strong as a +0 tier N+2 character at the same level. |
| `gold-inflation` | Critical | The wallet grows over the last three bands while endgame sinks are below `designTargets.sinkShare`. |
| `forge-grind`, `enchant-grind` | Critical | +10 or a full enchant falls outside the owner's hour targets (prompts #19 and #16), priced in the kill gold the character earned in the band. |
| `ttk-outlier` | Warning | A biome monster takes more than 2.5× the level's median time-to-kill, or less than 0.4×. |
| `gold-sinks`, `pacing`, `dead-material` | Warning | Sinks are under the design share; a level takes over 3× the previous one or under ⅓ of it (the last level is skipped); a material is under 5 % used by the simulated gear path. |

### Pending owner decisions

Two pairs of owner targets contradict each other, and the data cannot satisfy both without breaking one.
`BalanceAnalysis.PendingOwnerDecision` lists the affected rules. They stay critical in the report, but CI does not
fail on them; a test pins that list to exactly these five rules.

| Rules | Conflict | Record |
| --- | --- | --- |
| `gear-missed`, `gear-late`, `tier-skip` | ~100 h time-to-level (`docs/progression.md` §5) against kit grind targets totalling at least 136 h | [ADR-055](../adr/ADR-055-leveling-vs-gear-grind-targets.md) (Proposed) |
| `forge-grind`, `enchant-grind` | The targets are priced on the formula kill gold; the character earns 2.5–3.4× that, from rank bonus loot rolls | #285 |

## Findings on the shipped config (`master` d0e87e7)

1. **Levelling outruns every gear tier** (ADR-055). Level 99 takes 69 h, and no tier's kit is complete inside its
   band; tier 5 is skipped in one slot. The time-to-level model leaves out rank XP (#283). A trial curve of ~320 h put
   every kit inside its band, with five of six still more than 30 % late. The full 30 % rule needs ~700 h.
2. **Forge and enchant hours are off target** (#285). Measured in the kill gold actually earned:
   - Forge +10: tier 2 takes 9.6 h (target 10–20 h) and tier 3 34 h (target 40–80 h).
   - Full enchant: tiers 1–3 take 9–15 h (target 17–40 h); tiers 4–6 take 47–74 h (target 20–40 h), because those
     bands earn little while the character is under-geared.
3. **Low-level bosses were soft.** A tier-2 +10 enchanted build killed a level-8 `tempest_roc` in 52 s, and
   `crimson_overlord` in 55 s once the roc was hardened. Five builds were under 60 s.
4. **Repairs take 78 % of income from level 55.** Weapons lose a fixed 1.5 durability per strike (#281).
5. **Stone cores barely drop at tier 5.** The chitin set needs ~144 `stone_core`, which only level 10–40 golems drop.
   A level-55 character keeps 3 % of those drops.
6. **Oversupply, not a planner bug.** Ten materials are under 5 % used: coal, stone_chunk, gold_ore, ember_shard,
   storm_feather, salamander_scale, slime_gel and others. Each one does have recipes: tools, stone bricks,
   consumables, enchant scrolls, or tier sets the character makes once. The drop volume is simply 20–100× what those
   recipes need.
7. **Nothing else is overpowered.** Tier N maxed reaches at most 0.95× a +0 tier N+2 character, and the gold never
   inflates.

## Data-only tuning (owner targets unchanged)

| File | Change | Why | Before → after (`master` + this change only) |
| --- | --- | --- | --- |
| `monsters.json` | Land boss `hp`: crimson_overlord 2,600 → 3,100, glacial_titan 2,800 → 3,100, mire_matriarch 3,000 → 3,200, tempest_roc 2,600 → 3,200 (inside #14's 2,400–3,200 band) | Finding 3 | `op-boss` 5 → **0**; fastest lair-level kill ≥ 60 s |
| `items.json` | `maxDurability` ×8 on the eight tier 5–6 weapons (tier 5 2,720–3,040, tier 6 3,200–3,520; tier 6 stays above tier 5) | Finding 4; repair fees and rarity are unchanged | Repairs / income at L55+ 78 % → 72 % |
| `monsters.json`, `loot.json` | `rock_golem` and the `golem` table: levels 10–40 → 10–70 | Finding 5 | stone_core obtained 7 → 18 |

`RarityPercentsTests` guards two orderings: the blacksmith fee never falls with rarity, and weapon and armour
durability never fall with tier. The XP curve and `repair.json` are back to their `master` values. The ~320 h curve and the lower epic and legendary
repair fees from round 1 of review are withdrawn: the first changed an owner target, and the second broke the
rarity ladder.

### Before / after (standard profile, run key 22)

| | Before | After |
| --- | ---: | ---: |
| Hours to level 99 | 69 | 67 |
| Critical: `op-boss` | 5 | **0** |
| Critical: `gear-missed` / `tier-skip` (ADR-055) | 6 / 1 | 6 / 1 |
| Critical: `forge-grind` / `enchant-grind` (#285) | 2 / 6 | 2 / 6 |
| Critical outside pending decisions | **5** | **0** |
| Warnings | 15 | 16 |

The result holds on run keys 5, 7, 22, 99 and 1234: no critical violation outside the pending list on any of them.

## Notes from review

- The two time-to-level models differ on purpose. `TimeToLevelSimulation` (unit test) kills normal-rank monsters at
  120 kills/h. This simulation rolls ranks as the spawner does, so it earns more XP per kill (#283).
- Net gold of about 30–200 g/h between levels 8 and 54 is the character spending everything it has on gear, repairs
  and consumables, while the kits stay out of reach (ADR-055). It is not hoarding; the wallet never inflates.
- `tempest_roc` is the fastest-killed boss at most levels because it has the least armour of the land bosses.
