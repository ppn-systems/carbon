# 431 — Engine methods with at most seven parameters

> **Type:** refactor
> **Scope:** `engine`
> **Depends on:** 421 (merged). Prompt 430 (`Carbon.Desktop`) may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `engine/`
> - `tests/engine/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `server/`, `desktop/`, `graphics/`, `tools/`, `tests/`: only `using` lines, names and calls that a changed signature forces
> - `docs/`: only a moved path or name in a document that names it
> - `docs/execution/431-engine-methods-with-seven-parameters.md`, `docs/archive/execution/0400_0500/`

## Context

`ConstructorSizeTests` holds the classes of the repository at seven constructor parameters, and prompts 421 and 425 split those that were over. Nothing holds the methods. A call with twelve values, several of one type side by side, is where a new feature swaps two of them unseen, and a rule that needs one more value touches every layer it passes through.

## Findings

- Reported by a text scan of `master` at `35554f28a`: about 48 methods of `engine/` take more than seven parameters: `Carbon.Maps` 19, `Carbon.Economy` 11, `Carbon.Items` 5, `Carbon.Creatures` 3, `Carbon.Combat` 2, `Carbon.Progression` and `Carbon.Simulation` 1 each. The scan counts text and can miss some; the guard of task 1 gives the true list.
- Reported by the same scan, the largest: `MapProp.Create` 15 and 10, `BiomePropResolver.TryResolveProp` 14 and 12, `PropRegrowth.TryProcessSingleRespawn` 12, `TraderBook.TryBuyBatch` 12, `Enchanter.Enchant` and `EditLine` 12, `CreatureSystems.Register` 12, `CavernFurnishing.Furnish` 11, `RoomDetector.TryEnqueueNeighborZeroAlloc` 11.
- Verified: in `PropRegrowth` the same values (`rules`, `tickRate`, the two checks of a tile, the retry tick, the destination) pass unchanged through three methods.
- Verified: `server/` has about 38 such methods and `desktop/` far more. They are not part of this prompt.

## Tasks

1. Write the guard first, beside `ConstructorSizeTests`: a method of `engine/` declared in source takes at most seven parameters. Leave out what the compiler makes and overrides whose shape another type gives. The methods that are over stand in a list that only shrinks, named with their type and parameter count. Prove the measure with small cases, as `ConstructorSizeTests` does.
2. Bring the methods under the limit, one project per commit or a few that belong together, beginning with `Carbon.Maps`. Shorten the list in the same commit. For each, take the first that fits:
   - values that always travel together become a `readonly record struct` named after what they are (the site, the offer, the order, the moment), passed with `in`;
   - a method that does two jobs becomes two;
   - a private chain that hands the same values on becomes a small type that holds them for the length of the call.
3. When the list is empty, remove it with the code that reads it.

## Constraints

- Behaviour stays the same: the same world for the same seed, the same results, the same order of checks and of refusals.
- The plausible wrong result: two values of one type swapped while they move into a record. Name the arguments where two of one type stand side by side.
- Another: a roll drawn earlier, later or once more. The order in which a method draws from its random source is part of the result; the golden and determinism tests are not written again.
- Another: a record that gathers whatever is over seven. A record has a name that a player or designer would understand, and its parts are used together; `Args`, `Context`, `Data` and `Params` are signs of a bag.
- Hot paths (tick, chunk generation, physics, hit tests) allocate nothing new: no class, closure or boxed struct per call, and no interface call that was not there. Pass a struct larger than two words with `in`.
- No budget, benchmark threshold or golden file is changed.
- Where a method states a contract in its comment, the parts move to the new type with their words.
- No test loses an assertion.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard measures `engine/` and was seen to fail with a planted method of eight parameters.
- [ ] The list is gone, or the pull request gives the reason for each method left on it.
- [ ] The pull request names each new type with the methods it serves.
- [ ] The allocation, determinism and golden tests of the engine pass unchanged.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Methods of `server/`, `graphics/` and `desktop/`: later prompts.
- Faults you find on the way: list them in the pull request, do not repair them.
