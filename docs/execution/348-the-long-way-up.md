# 348 — The long way up

> **Type:** balance, with one new rule in the engine (what a kill pays above stage 155)
> **Scope:** tools (balance simulation), resources/config, engine
> **Depends on:** 327 pull request 1 (blows in the simulation, `docs/balance`), 331 pull request 2 (the economy and the tables of the items), 341 (how a document keeps its defaults). Start from a master that holds all three
> **ADR:** ADR-186 (how long the way up is), written here, Accepted by delegation of the owner; it builds on ADR-080 and ADR-101, and ADR-080 gets one dated line that points to it
> **Declared paths:**
> - `tools/balance-sim/**`, `tests/tools/Carbon.BalanceSim.Tests/**`, `docs/balance/**`
> - `resources/config/{progression,economy,props}.json`, and `resources/config/recipes.json` only as D9 allows (amounts only)
> - `engine/Carbon.Progression/Config/{KillExperienceConfig,ProgressionConfig}.cs`, one new file beside them, `engine/Carbon.Progression/Rewards/KillReward.cs`
> - `engine/Carbon.Economy/Config/Modeling/DesignTargets.cs`, one new file beside it, `engine/Carbon.Economy/Config/EconomyConfig.cs` (the check of the new table)
> - `tests/engine/{Carbon.Progression.Tests,Carbon.Economy.Tests,Carbon.Configuration.Tests,Carbon.Items.Tests}/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/gameplay/progression.md`, `docs/gameplay/economy.md`, `docs/gameplay/smelting.md`, `docs/adr/ADR-186-*.md`, `docs/adr/ADR-080-*.md` (one dated line), `resources/config/README.md`, `ARCHITECTURE.md` (one line in its ADR table, if 346 has left one)

## Context

`tools/balance-sim` plays a character kill by kill to stage 155 and estimates the hours above. On master stage 155 comes after 318 hours, with the changed blows of 327 after 325. Two things in its report look wrong to a player:

| | today |
| --- | --- |
| Stage 133 on master | 8.6 h; its neighbours take 4.2 and 4.5 |
| Stage 130 with 327 | 14.6 h; its neighbours take 4.2 and 4.7. By its kills about 3 h are fights, 11 are minutes at a vein |
| Realms 9, 10, 11, 12 | 1,791 / 11,470 / 36,909 / 97,075 h |

**The wall at 120 to 133 is half real.** The armour and sword of tier 6 need 112 starfall ingots. The tool mines 4 ore an hour, so 28 hours, and that is what stages 120 to 133 spend beside their fights. The same count for the kits of tiers 1 to 5 gives 0.1, 0.6, 0.1, 0.8 and 8.2 hours. But the model makes it worse than a player would:

- `Gathering.Gather` spreads the 15 % gathering time evenly over every vein in reach. Plant fibre and logs keep their share for the whole run, the scarce ore gets one of several.
- `BalanceProfile.Veins` holds ore per hour as fixed numbers. The yield of a vein in `props.json` is not read, so a change there moves nothing in the report. `GearGrindModel` in the economy tests has the same numbers a second time, with its own `OrePerVein = 2`.
- Only spawned monsters, land bosses and veins give anything in the run. The quest chain pays 2,714,500 Power and as much Potential up to stage 80, where a character has 10.6 million: not counted. A week of the tower pays 4 starfall ingots on its two highest milestones: not counted. Neither are world bosses and the treasures of maps. They have models of their own that compare gold and give the run nothing.
- A skill in training advances only while the character plays. In the game it goes on while the player sleeps.
- One run with one key is judged. Counting the bolts of eleven monsters otherwise moved the longest stage from 133 to 130 and from 8.6 to 14.6 hours; that is luck as much as balance.

**The hours above 155 are partly an error of the model.** At stage 154 the run earns 1.31 million Power an hour. The estimate for realm 9 lets a better dressed hero earn 0.84 million. `EndgamePace` takes one sample half way: monsters of the middle stage, a hero with the middle Power. Power grows by 4.5 % a stage, so that hero stands 8, 9 and 7 stages above these monsters for realms 9, 10 and 11 and is paid 64, 52 and 76 % for each kill. A player walks further out. It also leaves out the ranks the run rolls.

**The rest is real.** A rough count at the run's pace still gives about 1,000, 4,300, 17,000 and 58,000 hours. Above stage 99 each stage costs 4.5 % more Power than the one before (`PowerStageCurve`), while a kill pays less than 1 % more.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the player has a week.** `BalanceProfile` says that an active player plays 15 hours a week. From it follow how often a weekly or two-hourly thing comes round and how much time passes for a skill in training while the player is away.
- **D2, four sources join the run**, one class each, called from the loop: the quest chain (each quest once, in order, spread between the level goals that hold it up), the tower week (the milestones whose boss floor the hero of the moment clears in time), the world boss (one turn in each two hours played, with the roll of the engine's table), and the treasures of the maps the kills drop. Each costs the time it takes and gives what the engine's rules give: Power, Potential, gold, items. The rule for "cleared in time" stands once, for the run and for `TowerRewardModel`.
- **D3, what stays outside is said**, in the report and in `docs/balance/README.md`: bounties (they pay gold for the hour in which one could hunt), rifts, the party bonus and guilds (the profile is one player alone), wheel, wandering trader, crypt chests, auction and mail (luck, or somebody else's work). The gold of the four sources is kept apart in the ledger: `income-source` goes on comparing with hunting only.
- **D4, a gatherer gathers what is missing.** The gathering time goes to the ore the next kit and the forge still lack, in reach and scarcest first, and to the old spread only when nothing is missing. An hour of gathering is veins (bushes, trees) an hour times the yield in `props.json`, read through `PropHarvestTable`, and for a tree through its mature stage in `trees` (`TreeGrowthRules`), as the harvest table holds no amount for trees. The hourly amounts of today stay, so starfall is two veins an hour. `GearGrindModel` reads the yield there too.
- **D5, the hours above the run are counted stage by stage**: at each stage a hero with that stage's Power fights monsters of that stage, with the ranks as the run rolls them. The single half-way sample goes, and `EndgamePaceTests`, which pins it and its two ranks, is written anew: each kill still pays what the server pays. The first stage above the run must take within 25 % of the last stage in it (the hero above wears the finished kit, the one in the run nearly).
- **D6, the targets are one table**, `economy.json → designTargets.wayUp`; nothing else in code, tests or tools repeats a number of it:

  | Target | Value |
  | --- | --- |
  | Hours at which realms 9, 10, 11, 12 are reached | 750 / 1,400 / 2,400 / 3,800, each ± 15 % |
  | A stage against the mean of its two neighbours | at most 2 times |
  | Share of a stage spent at veins | at most half |
  | Hours at its vein for the ore of one kit | at most 10 |

  In words: every stage takes a little longer than the last and none is a wall. With 15 hours a week realm 9 is reached after about one year, 10 after two, 11 after three and 12 after five. The last realm is a place an active player can reach, not an endless aim. What is endless comes behind it: Power, attribute steps and stages have no end. The owner has not chosen these hours. ADR-186 says so, gives this reason, and says how to change them (D8).
- **D7, the checks.** `pacing` becomes critical and judges the two stage targets for every stage that takes an hour or more, on the median of five runs with fixed keys, the report's key among them. New critical rules `realm-hours` and `kit-ore` judge the other two. `levels.csv` gets the hours at veins and the median hours of a stage. The report still shows the run of its own key. The gate test in the suite may judge one key; the five keys run in the tool's own check, and the pull request shows their result. If one growth value cannot bring all four realms within the limit once the model is honest, keep the one value that fits the last realm best, set the other targets to what it gives if they stay within 25 % of D6, and say so in ADR-186; do not add a second growth value.
- **D8, a far kill pays more, by one rule in the engine.** `experience.kill.farStages` in `progression.json` holds `fromStage` (155) and `growthPerStage`. The reward of a kill is multiplied by `(1 + growthPerStage)` to the power of *s* − `fromStage`, never below 1, where *s* is the lower of the monster's level and the stage of the one who is **paid**. So a weak friend beside a strong hero gains nothing by it. It is applied where the stage difference is, so a hit, a last blow, a party share and a world boss ask one place. Power and Potential rise alike: at a given Power a character is as strong as today, and up to stage 155 nothing changes. Start with 0.025, which came near the table in a rough count. The report prints the growth that would meet the table best; the shipped number is that one, to three decimals. To choose other hours later: change the table, run the tool, copy the printed number.
- **D9, the numbers move by rule, in this order.** First the ore: the yield of a vein is the smallest whole number that keeps the kit of its tier at 10 hours or less. That is 6 instead of 2 for starfall and leaves the other veins alone. Then run the checks. If a stage still breaks a target, take the one material the character waited for and lower its amount by one common factor in all pieces of that tier, no more than needed; at most two such factors. If that is not enough, stop, and open a blocker issue with the table.
- **D10, no fight gets easier.** No health, damage, armour, attribute, cap, realm threshold, forge chance, drop chance or stat of an item changes.

## Tasks

1. On the old code: keep the report and the CSV files of the shipped key and of the four other keys. Keep the reward of a hit, a last blow and a party share for monster levels 1 to 400 × payee stages 1 to 400 in steps of 7.
2. The model, one commit each, red test first, and after each one a line on what moved:
   - D5: the first stage above the run against the last one in it, and no hero paid less because of a stage gap the sample made;
   - D4: a hero who lacks only starfall spends the whole gathering time on it; a changed yield in an edited `props.json` changes the run; no ore missing gives the old spread;
   - D2: each source gives exactly what its engine table gives, once per quest, week or turn, and costs time; a boss floor that is not cleared in time pays nothing;
   - D1: a rank of seven days is trained after 15 played hours, not after 168.
3. The report of the honest model with **no number of the game changed**, in the pull request: it says how much of each wall was the model.
4. D6 and D7, with an edited configuration in which each rule fires and one in which it is silent.
5. D8 in the engine: table tests at stages 154, 155, 156 and 300, for a payee far below and far above the monster, and for each of the four ways to be paid; a missing or impossible value is refused by name.
6. D9, then the documents: `docs/gameplay/progression.md` (the reward, and the hours of the realms by a link to the report), `docs/gameplay/economy.md` and `docs/gameplay/smelting.md` where they name the yield or the hours of a kit, `docs/balance/README.md`, ADR-186.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, and finished prompts lie in `docs/archive/execution/`.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once, a constructor takes at most seven parameters, more partial files are not a split. `ProgressionSimulator` stays the loop.
- The tool asks the engine's rules and repeats none. Old code goes in the commit that replaces it; no option for the old model.
- The same configuration and key give the same bytes. The tests of the tool take at most three times as long as today; the pull request shows both times.
- No allocation where a hit or a kill is paid. No wire or stored-form change.
- No critical violation of any rule, no rule loosened, no key chosen because it passes.
- `GearCost_HoursToObtain_MeetsGrindTargets` keeps its hours. By a rough count the kit of tier 6 goes from 72.9 to about 54 of its 50 to 100.
- 324 also edits `docs/gameplay/progression.md`: change only the sentences this prompt needs.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tool ends with 0 critical violations for each of the five keys, and with the targets of D6 met.
- [ ] No stage of an hour or more takes over twice the mean of its neighbours or spends over half of its time at veins, on the medians.
- [ ] Realms 9 to 12 are reached within 15 % of 750, 1,400, 2,400 and 3,800 hours.
- [ ] Up to payee stage 155 the reward record of task 1 did not change; above it only the factor of D8 stands between the two.
- [ ] `builds.csv` did not change, nor any column of `realms.csv` for realms 9 to 12 but the hours.
- [ ] `git grep -nE "PerGatherHour|OrePerVein" -- tools tests` finds nothing.
- [ ] The pull request shows three columns, today, honest model, new numbers: hours of every realm, the longest stages, hours at veins per tier, gold and its sinks per band; and every changed number of the configuration with the rule that moved it.
- [ ] No existing assertion got weaker (`EndgamePaceTests` changes with D5), and the pull request says what was not run.

## Verification

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
git status --short docs/balance
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The way to stage 99 beyond the checks above, new items or tiers, new sources, the rewards of tower, rifts, bosses, quests and maps, gold prices, where veins stand and how many there are.
- The accepted warnings `dead-material`, `ttk-outlier` and `wheel-stake`. Faults you find: list them in the pull request, do not repair them.
