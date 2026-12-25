# 262 — A field, in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 164 part 2 (its second pull request)
> **ADR:** none (ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Farming/**`
> - `server/Carbon.Application/World/Persistence/**` (the characters whose save is owed)
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs`, `server/Carbon.Application/World/Defence/BaseDefenceService.cs` (where they call the farming)
> - `engine/Carbon.Maps/Farming/**`
> - `tests/server/Carbon.Host.Tests/**`, `tests/engine/Carbon.Maps.Tests/**`

## Context

`FarmingService` (1,039 lines, 32 constructor parameters, one of them the whole bag of the world's dependencies) is everything that has to do with a field, and something that has not:

- the four things a hand does (plant, water, harvest, clear) and filling the can, with the checks before them and the bag after them;
- the rules of a plot, spread over all methods: a crop is taken out by setting two fields in one place and three in another, "settle first, then change" stands at six places and is a duty of the caller, because `FarmPlot` is a bag of settable fields;
- how plots follow what is built: new, broken, rebuilt, under a roof, reached by a sprinkler;
- whether a new plot or sprinkler may be built, together with the notice to everyone who bears the owner's id;
- what players are told: the change and the state of a chunk, filled into the packet by hand;
- when a harvest is saved: at most once a second, before a hold, with a task and three flags;
- **the characters whose save is owed** (`_owedTransfers`): nothing of it is about fields. The transfer between worlds, the save of the world and the treasure hunts use it through the farming because a harvest was the first to need it. `WorldSaveService` reaches the farming, which reaches `WorldSaveService` through a `Late<T>`;
- the debug field.

It assigns itself to `ConstructionService.PlotGate` and `FootprintChanged` in its constructor, so that a building service without farming is one with holes.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a plot keeps its own rules.** `FarmPlot` moves to `engine/Carbon.Maps/Farming` and says in methods what can happen to it: planted, watered, harvested, cleared, broken, standing again, under a roof or not, wet from a sprinkler or not. Each settles the growth first by itself, answers whether it was possible, and says whether something changed. Nobody outside sets a field. What the growth needs from outside (rules, rain, the time) comes in as an argument.
- **D2, the parts on the server**: the work of a hand on a plot; the can; plots that follow what is built; the permission for a new plot or sprinkler; what players are told; the pace of the saves after a harvest; reading the plots back at the start. Each a class with a name of its subject, none called service unless it is one.
- **D3, owed characters go home.** They are a class of `World/Persistence`, asked and told by the transfer, the save of the world and the harvest. The farming no longer stands between two saves. If this ends the `Late<WorldSaveService>` of the farming, count it in ADR-130's guard.
- **D4, narrow constructors**: at most seven parameters per class, and none takes `AuthoritativeWorldDependencies`. A world without fields (not the Overworld, no rules) has no farming parts instead of parts that ask on each call; the callers ask one time, in the composition.
- **D5, the building asks, the composition answers**: `PlotGate` and `FootprintChanged` are given where the world is composed, not taken by a constructor.
- **D6, nothing a player sees or a store holds changes.** The order of messages in a tick, the numbers of the random draws and the rows stay the same.

## Tasks

1. Before the split, on the old code: a recorded run over a field with all four crops, rain, a roof built and torn down, a sprinkler, a ruin and its rebuilding, a full bag, a stranger's hand, a transfer in the middle of a save and a failed store; written down are the packets, the rows and the bag after each step. It must pass before and after.
2. D1 with its own table tests in the engine: each thing that can happen × empty, growing, ripe, broken.
3. D3, with the tests that name it today, then the parts of D2 one by one, each its own commit that deletes the old code.
4. D4 and D5.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation on the tick in steady state; a tick with 1,000 plots is not slower than today.
- The world's lock is held where it is held today; say so where a class expects it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched under `World/Farming` or `engine/Carbon.Maps/Farming` has more than 250 lines; `FarmingService` is gone or only starts the parts.
- [ ] `git grep -n "_owedTransfers"` finds nothing outside `World/Persistence`.
- [ ] The recorded run of task 1 did not change.
- [ ] ADR-130's numbers are equal or lower, and the guard holds the new ones.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New crops, other odds or times, the look of a field, `SprinklerCoverage` beyond its callers. Faults you find: list them in the pull request, do not repair them.
