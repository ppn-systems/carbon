# Whole-game balance simulation (ADR-080 / ADR-081)

`tools/balance-sim` plays one average character from equivalent stage 1 (`100 SM`) across the Dark Fantasy Power Realms against the shipped `resources/config`, kill by kill. It checks every progression and economy target together: uncapped `SM` + `TN` kill rewards, 9-attribute `TN` cost curves, realm-gated step caps, 7-rank timed skill mastery, loot and gold, sequential gear and accessory crafting without level locks, smelting, forge, enchant, repair, deaths and boss lairs. `balance-report.md` and the CSV files in this folder (`realms.csv`, `levels.csv`, `gold-bands.csv`, `gear-tiers.csv`, `upgrades.csv`, `builds.csv`, `ttk-by-monster.csv`, `materials.csv`, `income-sources.csv`, `violations.csv`) are its output for the standard profile.

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release              # writes docs/balance
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release -- --key 7   # another deterministic run
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release                       # CI: BalanceSim_StandardProfile_NoCriticalViolations_AndCoversAllTwelvePowerRealms
```

The tool exits 1, and the CI test fails, on any critical violation.

## What is real and what is assumed

Every rule comes from the engine. The tool loads the config through `ConfigCatalog` and then calls `GameEconomy.Load`, `CreatureContent.FromJson` and `ProgressionConfig.LoadFromJson`. It uses the following engine code:

- Monsters: `MonsterScaling`, `MonsterRankPolicy` (rank roll, stats, `SM`/`TN` multiplier, bonus loot rolls) and the spawn tables with the spawner's elite-variant swap.
- Character (`ADR-080`): kill `SM + TN` from `KillReward.ComputeRankedKillReward` and `ScaleKillReward` against `GetEquivalentStage(power)`, per-attribute escalating `TN` costs (`GetAttributeCost`) and Power Realm step caps (`GetRemainingSteps`), 7-rank timed skill training (`SkillTrainingConfig.TryGetScaled`), `LootRoller` with pity, `CharacterStatCalculator` (`effectiveLevel = ushort.MaxValue`, zero equip level lock), `MitigationConfig.Mitigate` and evasion.
- Weapons and repairs (`ADR-081` `#281`): `ToolUsagePolicy` damage and tier-scaled per-strike combat wear (`repair.json -> weaponStrikeWearByTier`), `ArmorDamageMitigation` on a probe entity, `RepairTable` quotes and `DeathGoldPenalty`.
- Gold and gear: `PriceBook` and `VendorExchange`, the recipe and smelting catalogs (no recipe `unlockLevel` gate per `ADR-080`), `ForgeEnhancer` and `Enchanter`.

Every gold movement goes through a real `Wallet`. The gold table is its ledger, not a formula.

The server's fight rules stand in the engine, and the tool calls them:

- The swing cooldown: `SwingInterval`, `0.5 s` at `30 Hz` before attack speed.
- The bane and executioner lines: `WeaponEnchantDamage` (executioner below `25 %` health). Bane lines only count against their `enchantments.json` family (`EnchantmentCatalog.GetBaneFamily`).

How close to the spawn a land boss lair can be is asked of the engine (`LandBossLairSource.NearestLairDistance`).

The player's behaviour is set in `BalanceProfile` and printed at the top of the report:

- `15` hours of play a week: a skill goes on training while the player is away.
- `18 s` between fights; time split `75 %` fighting, `15 %` gathering foliage & veins, `10 %` in town.
- Gathering goes to the ore the next kit and the forge still lack, scarcest first, and is spread over the veins worth working when nothing is missing. An hour at a vein gives the veins an hour times the yield in `props.json`.
- Quests pay once each, in order; a week of the tower pays the milestones whose boss floor the hero clears in time; the world boss gives one turn every `2` hours played; treasure maps drop from kills. Each costs its time.
- Gear: it wears the highest tier it can pay for now, in any slot. It farms only for the next piece of its lowest kit (`1 → 2 → … → 6`): `85 %` of fights target the monster (or vein) that drops a missing material, and low-cap biome drops are banked on the way up. A melee or bow build never upgrades to a magic focus.
- Surplus materials above the gear reserve floor become accessories, potions, wards, station masonry, and a stock of scrolls: up to `16` minor, `40` greater and `24` ancient enchanting scrolls and `32` blessed forge scrolls.
- An enchantment takes the scroll only when the wallet can also pay the gold.
- Repairs at the blacksmith when spare gold covers the fee (keeping a 2-repair weapon reserve), otherwise station repairs with materials.
- Bosses: a party of four (`1/4` damage and `SM`/`TN` pool share per member), a quarter of a lair attempt per hour, prioritizing lairs that drop a needed kit catalyst.
- Quests are paid when their level is due, with one trip each; they never hold the run up, only the tower and the world boss do (ADR-186).
- All **12 Dark Fantasy Power Realms** (`forsaken_stray` `0 SM` → `abyssal_elder_god` `200B SM`) are reported in `realms.csv`: realms reached during the kill-by-kill run use direct run snapshots; the hours of the others are estimated (below).

## Hours above the kill-by-kill run

The run stops at its target stage. For each Power Realm above it, `EndgamePace` counts the hours stage by stage: at each stage a hero in a maxed top kit with that stage's Power hunts the monsters of the stage, with the ranks the run rolls, paid as every kill is (`KillPower`). The time the run spent on trips (quests, the tower, the world boss and treasures) is added in the same share. The hours are in `balance-report.md` and `realms.csv`.

## The way up (ADR-186)

`economy.json → designTargets.wayUp` holds the hours the last realms should take, how far a stage may stand above its neighbours, how much of it may go to veins and the hours of a kit's ore. The stage and realm rules read the median of the run keys `22, 1, 2, 3, 4` (`BalanceProfile`); the report shows key `22`. The report also prints the `farStages.growthPerStage` that meets the realm hours best.

## Sources the run does not count

Quests, the tower, the world boss and treasure maps give the character gold, items and Power. Bounties, rifts, the party bonus, guilds, the lucky wheel, the wandering trader, boss crypt chests, the auction house and mail are not in the run. The gold of the four counted sources is kept apart from the hunting income, which `income-source` compares against.

## Rules

| Rule | Severity | Check |
| --- | --- | --- |
| `income-source` | Critical | A repeatable source (treasure maps, fishing, bounties) brings more than `1.5×` the hunting income (looted gold and sales) of the same gold band. The quest chain is reported and, paying once, not limited. |
| `wheel-stake` | Critical from stage 35, Warning below | A lucky wheel spin is worth more gold and sale value than the capped bounty gold, at the gold band's stage, that its ticket is rolled in place of. The prizes do not scale with the stage, so below stage 35 a rare spin is luck, not an income. |
| `pacing` | Critical | A stage of an hour or more takes over `stageOverNeighbours` times the mean of its neighbours, or spends over `veinShare` of its time at veins (medians of the judged keys). |
| `realm-hours` | Critical | A realm of `realmHours` is reached outside its hours by more than `realmHoursTolerance`. |
| `kit-ore` | Critical | The ore of a tier's kit takes over `kitOreHours` at its ore veins. |
| `gear-missed` | Critical | A gear tier `1..6` kit is not completed during the progression run. |
| `tier-skip` | Critical | A slot wears a tier while a lower tier it never wore lies below it. |
| `gear-order` | Critical | Higher gear tiers complete out of chronological order. |
| `rift-clock` | Critical | One member, or two, under the slowest pair of rift rules: the fighting time of any tier leaves less than `5 %` of `runSeconds`, or tier 1 with every estimated death charged overruns it (ADR-106). The report's clock with deaths is an upper bound (no potion, food or dodging), so no other tier is judged by it. The detail names how many members (ADR-189). |
| `realm-order` | Critical | Higher Dark Fantasy Power Realms fail to require strictly increasing play hours. |
| `op-boss` | Critical | A legal build (`+0`/`+10`, no or best legal enchant) kills a same-stage land boss in under `60 s`, solo, whether or not it survives, at any stage a lair can exist. |
| `op-ladder` | Critical | Tier `N` at `+10` with its best enchants is as strong as a `+0` tier `N+2` character at the same stage. |
| `gold-inflation` | Critical | The wallet grows over the last three bands while endgame sinks fall below `designTargets.sinkShare`. |
| `forge-grind`, `enchant-grind` | Critical | `+10` or a full enchant falls outside the owner's hour targets (prompts `#19` and `#16`), priced in the kill gold earned in the band. |
| `ttk-outlier` | Warning | A biome monster takes more than `2.5×` the stage's median time-to-kill, or less than `0.4×`. |
| `gold-sinks`, `dead-material`, `realm-survival` | Warning | Sinks are under the design share; an obtained material (`≥ 100` units) is under `5 %` used by crafts, upgrades, repairs and consumables; or normal TTK exceeds normal TTD at a realm threshold. |

### Gear columns

`gear-tiers.csv` has one row per tier. A stage of `0` means never.

| Column | Meaning |
| --- | --- |
| `affordable_stage` | First stage at which the wallet and the stock could pay all five pieces of the kit at once. The player buys piece by piece and spends the surplus, so a later tier usually stays `0`. |
| `first_piece_stage`, `complete_stage`, `complete_hours` | First piece of the tier worn; every slot has reached the tier. |
| `skipped_slots` | Slots that passed the tier without ever wearing it (`tier-skip`). |
| `forge_target_stage`, `full_enchant_stage` | The tier's weapon reached `+10`; it holds every enchantment line. |

### Code

`ProgressionSimulator` runs the loop of hours and stages. The character is one `CharacterState`, and each part has one job: `Hunting`, `Spoils` (what a kill gives), `Gathering`, `OreShortage`, `QuestLine`, `TowerWeek`, `WorldBossTurns`, `MapDigs`, `FarmPlan` (where missing materials come from), `Workshop`, `ReagentBench`, `Supplies`, `RepairBench`, `Wardrobe`, `GearMilestones`, `Forging`, `Training`, `Purse` and `RunRecord`.

`BalanceAnalysis` composes the report and sorts the violations. Each question has one class, whose `Measure` gives the rows and whose `Check` adds the violations: `PowerRealmModel` (with `EndgamePace`), `TierLadderModel`, `CombatBandModel`, `OutlierModel`, `MaterialUseModel`, `GearTimingModel`, `GoldInflationModel`, `WayUpModel`, `KitOre`, `GrowthFit`, `BossBuildModel`, `UpgradeCostModel` and the reward models.

### Income sources

`income-sources.csv` and the report list gold per hour and the share of hunting for each source, items at the best price a trader pays:

- Quests: all rewards once, over the hours to the chain's last level goal.
- Treasure maps: the expected treasure of the stage's map times the maps an hour of the better of hunting or fishing drops.
- Fishing: the best rod, water, hour and biome, raw or cooked.
- Bounties: the best-paying rank under the gold cap, with `BountyTripSeconds` per contract and `BossSearchSeconds` per boss or elite (`BalanceProfile`). Target pools mirror `BountyBoardPolicy`, pinned by `IncomeSourceTests`.
- Lucky wheel: Diamonds have no gold price and count for nothing.

### Accepted warnings

- `dead-material`: species that go on into the far lands drop their parts for as long as a hero hunts there, far more than the recipes use. The sinks are a balance task of their own.
- `ttk-outlier` (`bloom_moth`, `skeleton_archer`): frail species with low base health keep appearing at the high stages, next to species made for them.
- `wheel-stake` below stage 35: see the rule above.

The loot tables of the species that go on keep their old `maxLevel`: the server does not read it when it rolls loot, but `HunterIncome.GoldPerHour` does, so the estimate of kill gold at high levels leaves these species out (issue #568).

## Post-ADR-080 balance & ecosystem updates

1. **A species at every level (`ADR-080` §4)**: a species whose `maxLevel` in `resources/config/monsters.json` is `100` or more has no upper end (`MonsterDefinition.HasLevelCap`). Every land and water table of `resources/config/spawning.json` holds such a species, so nothing is empty however far out; the deep and abyssal water begin at a later level (issue #564). Which species go on, and where each lives, is the data itself and is not listed here; `FarLandsTests` guards both.
2. **Repeatable alchemy & workshop material sinks (`recipes.json` `169..175`)**: Added repeatable alchemy brewing and mid-game material refinement (`distill_salamander_ember_tonic`, `brew_chitin_ward_elixir`, `scribe_storm_ancient_scroll`, `condense_slime_core`, `split_shade_pelt_to_boar_hide`, `carve_wolf_fangs_from_bone_and_ectoplasm`, `carve_boar_tusks_from_yeti_and_bone`) so high-realm players can consume surplus monster parts (`salamander_scale`, `chitin_plate`, `ember_shard`, `storm_feather`, `ectoplasm`, `slime_gel`, `gold_ingot`, `arcane_dust`) and never hit gray-mob crafting deadlocks.
