# 174 — The balance tool plays like a player, and its rules can fire

> **Type:** fix
> **Scope:** `tools`, `resources/config`
> **Depends on:** 121, 128 (approved; this branch starts from a merge of them)
> **ADR:** none (ADR-106 gets the new length of a rift run, if it changes)
> **Declared paths:**
> - `tools/balance-sim/**`
> - `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/balance/**`
> - `docs/rifts.md`
> - `docs/economy.md`
> - `docs/adr/ADR-106*`
> - `resources/config/*.json` (numbers only)

## Context

`Carbon.BalanceSim` plays one character from stage 1 to the end and guards the balance in CI. Reading it showed that it plays worse than a player and that two of its guards can never fire:

- The simulated player never stocks more than one crafted scroll of a kind: `TryBuyFromStock` plans with `TryPlan`, which takes a held unit before it crafts, and the resource floor then refuses to give up the last unit. The intended stocks of 16, 40, 24 and 32 are never built; `materials.csv` shows 3, 3, 1 and 5 in the whole run.
- `Enchant` takes the scroll first and checks the gold afterwards; with a short wallet the scroll is lost.
- The critical rule `tier-skip` cannot fire: `_slotTier` never exceeds `_slotBest`, so `nextTier` is at most one above it and `_skipped` stays 0.
- `_affordable` is never written, so the column `affordable_stage` in `gear-tiers.csv` is always 0.
- The clock of a rift run is not guarded. With the deaths the model expects, a party needs up to 910, 973 and 1,016 s in tiers 2 to 4; the run ends after 900 s (`rift.json`).

`ProgressionSimulator` is the largest type of the repository: 1,508 lines, 65 fields and 60 methods that hunt, craft, forge, enchant, train, die, sell and keep the records.

This branch starts from a merge of master with approved branches. They reach master as squash merges while you work. When you merge `origin/master`, your version is right wherever it already holds their change; `git diff <your head before the merge>` afterwards shows only what is new on master.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Faults first, on the old type, one commit and one test each.** Stock is built with a plan for new units (`CraftPlanner.TryPlanCraft`) up to the intended number. An enchantment checks scroll and gold together and takes both or nothing. The simulated player wears the highest tier it may wear and can pay now; passing a tier it never wore counts as a skip, and a test with a cheap high tier proves that `tier-skip` fires. `affordable_stage` is the first stage at which the wallet and the stock could pay the whole kit of the tier.
- **New rule `rift-clock` (Critical):** the expected party of a tier, deaths included, ends its run with at least 5 % of the time left. The length of a run (`runSeconds`) is raised to the smallest full minute that satisfies it for every tier, at most 1,200 s; if that is not enough, the health of the monsters of that tier goes down. ADR-106 and `docs/rifts.md` get the number and the reason.
- **When a critical rule fires after the faults are fixed,** the content is corrected and not the rule: the smallest change of numbers in `resources/config` (gold, recipe amounts, drop counts, prices) that makes it pass, with before and after in the pull request. At most ten numbers; if more would be needed, stop, open a blocker issue with the table and leave the rule red on the branch.
- **Then the split, with byte-identical reports.** The files under `docs/balance/` written by the last commit before the split and by each commit of the split are the same. `ProgressionSimulator` keeps the loop of hours and stages. New types with one job each: hunting (choice of monster, kill, loot, danger, death, bosses), workshop (stock, repairs, reagents, materials to farm), wardrobe (tiers per slot, upgrades, accessories, a broken weapon), forge (forge, protection, enchantment), training (potential and skills), purse (reserve, spare gold, sale of surplus) and record (levels, realms, hours, snapshots). They share one small state of the character (hero, wallet, stock, clock) and take only what they call. The random draws keep their order.
- The run stays under the time it takes today plus 20 %.

## Tasks

1. Run the tool on the base and keep its reports as the comparison.
2. The faults, one commit each; after each one the new reports and one line about what moved.
3. The rule `rift-clock` and the numbers.
4. The split, one type per commit.
5. `docs/balance/README.md` says what each rule and column means now.

## Constraints

- SOLID and one responsibility per class (ADR-111). No partial files, no type named `Manager`, `Helper` or `Util`.
- The tool reads the shipped config and the engine's rules; it does not repeat a formula of the engine.
- No old column, option or number is kept for older reports.
- Zero warnings, no new package.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a test that pins a changed number) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each fault has a test that failed before; `tier-skip`, `affordable_stage` and `rift-clock` each have a test in which they fire or change.
- [ ] The reports are regenerated, 0 critical rules fire, and the pull request shows the table of what moved (hours per realm, gold share, materials, rift clocks).
- [ ] The commits of the split leave every report byte-identical; the pull request shows the lines of the types before and after.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New content, new sources of gold, the lucky wheel's prizes, and the rules of the game's code.
