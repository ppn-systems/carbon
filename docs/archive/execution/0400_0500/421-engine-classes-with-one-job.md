# 421 — Split the engine classes that take too much

> **Type:** refactor
> **Scope:** `engine`
> **Depends on:** 420 (merged). Prompts 422 and 423 run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `engine/`
> - `tests/engine/`
> - `tests/architecture/Carbon.Architecture.Tests/ConstructorSizeAllowlist.txt`: only shorter
> - `server/`, `graphics/`, `desktop/`, `tests/`, `tools/`: only `using` lines, names and constructor calls that a split forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/421-engine-classes-with-one-job.md`, `docs/archive/execution/0400_0500/`

## Context

`ConstructorSizeTests` lets a class of `engine/` and `server/` take at most seven constructor parameters. Prompt 418 split those of the server; ten of the engine are still in `ConstructorSizeAllowlist.txt`.

## Findings

- Verified: the ten, with what they are.
  - Services: `MonsterPlacer` (10: catalog, config, scaling, surface, origin, entropy, species tables, anchor index, budgets, wandering monsters).
  - Tables put together from others: `ItemRules` (8 tables), `EnchantmentCatalog` (8: limits, definitions, scrolls, two scroll ids, reroll weights, cost, families), `LuckyWheelTable` (8: ticket, prices of a spin, wedges, two caps), `TreeGrowthRules` (9: three stages, yield, chances, digging).
  - Compiled values: `EnchantDefinition` (12), `VillageBuildingTemplate`, `HandCraftedMapTemplate`, `CavernPocketPlan`, `ModPack` (11).
- Verified: in several of them some parameters always travel together and mean one thing: the size and origin of a map, the chunk window of a cave's pocket, the folders of a mod, the digging figures of a tree, the price of one and of many spins.
- Suspected: `EnchantmentCatalog` holds two jobs, what the enchants are and what a reroll or a cleansing costs and yields.

## Tasks

1. For each class name its jobs, and move a whole job with the state it alone uses into a class of its own. Remove the entry in the same commit. One class per commit.
2. Where values always travel together and mean one thing, let one small type carry them, with the checks and questions that belong to it, and use it wherever they travel together.
3. Take `ItemRules` last; it is named across server and client.

## Constraints

- The plausible wrong result: a bag of values (`FooData`, `FooArguments`) that only moves the parameters elsewhere, or a class turned into a record to escape the count. A partial file and a property set after construction are no split either.
- The world of a seed, every roll, the number and order of draws, the order in which tables compile and check, the error text a mod author reads, the JSON keys and the saved formats stay. No golden, hash or fingerprint is written again. Where no test holds an order that a split could change, write one first and see it pass on the old code.
- No allocation on the tick, on a spawn, on a chunk load's inner loops or when a figure of an item is read; no interface where there was a direct call.
- The areas of the engine stay without pairs (ADR-217).
- An entry whose split would be artificial stays in the list, and the pull request says why. That is a good result; a poor split is not.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each of the ten classes is off the list, or the pull request gives the reason why it stays.
- [ ] The pull request names for each split class its jobs and where each went.
- [ ] No new allocation and no new entry in any list of a guard.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The seven entries of `server/`: six are of accounts, sign-in and permissions, `SocialParts` stays with its reason.
- Faults you find on the way: list them in the pull request, do not repair them.
