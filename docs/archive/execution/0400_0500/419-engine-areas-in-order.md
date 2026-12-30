# 419 — Break the pairs of areas in the engine, but for the maps

> **Type:** refactor
> **Scope:** `engine`
> **Depends on:** 417 (merged). Prompts 414, 415 and 418 run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `engine/` except `engine/Carbon.Maps/`
> - `tests/engine/`
> - `tests/architecture/Carbon.Architecture.Tests/`
> - `engine/Carbon.Maps/`, `server/`, `graphics/`, `desktop/`, `tests/`, `tools/`: only `using` lines and names that a move forces
> - `docs/adr/ADR-217-*.md`
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/419-engine-areas-in-order.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-215 and ADR-216 keep the areas of the server's application and of the client's projects from hanging on each other, and `AreaDependencyTests` holds it. The engine, which both sides share, has no such rule. New items, monsters and tables land there first.

## Findings

- Verified by a text scan, not by the guard: pairs of areas in Items 18, Economy 13, Progression 8, Creatures 6, Survival 4, AI 2, and one each in Combat, Physics and Simulation. Configuration, Data, Prediction, Primitives and Social have none. `Carbon.Maps` has 15 and gets a prompt of its own.
- Verified: about half of them are one shape. A project's `Serialization` area holds the source-generated JSON context, which must name every document, and each loader names the context. That is how the generator works, not a knot.
- Verified: in Items nearly every other pair runs through `Catalog`. It names the tables of crafting, enchanting, enhancement, repair, sets, sockets and the lucky wheel, and each of them names `ItemCatalog`, `ItemRules` or `PlayerInventoryLayout`.
- Verified: smaller ones are single misplaced types: `PriceBook` (Trading and Vendor), `CrowdControlMask` (Combat), `RaycastHit2D` (Physics), `KillReward` (Progression), `GuildVaultRules` (Economy).
- Suspected: Catalog holds two levels, what an item is and what puts all item tables together (`ItemRules` and its loading), and parting them ends most pairs of Items.

## Tasks

1. Write ADR-217, status Proposed: an engine project's areas follow the rule of ADR-215 that two areas do not name each other; a project needs no shared or composition area unless it has such types; the area of the generated JSON context is no partner in a pair, and holds nothing but the context and what only it uses. Say why a project of its own for each feature is not chosen.
2. Bring every project of `engine/` into `AreaDependencyTests` with one list per project that has pairs, `Carbon.Maps` with all its measured pairs. A project of the engine that is not in the guard fails a test that names it.
3. Break the pairs of all projects but Maps, one pair or one group with the same cause per commit, and shorten the list in the same commit. Items first.

## Constraints

- Moves and dependencies only. No figure, roll, order of draws, component layout, saved format, JSON key, load order or error text changes. No golden, hash or fingerprint is written again.
- The plausible wrong result: a table compiled before the one it reads, so that a mod's fault is reported differently or not at all. Where no test holds the order, write one first and see it pass on the old code.
- The systems of the ECS and the tick stay free of allocations; no interface on a hot path where there was a direct call; no new type for a component.
- Native AOT: nothing new uses reflection, and the JSON contexts stay source-generated.
- Move a misplaced piece first; a narrow interface only when no move is right, with its reason in one line. No forwarding type, no copy under the old name.
- No new edge between projects of the engine, and no new project.
- The rules and lists of the server and the client are not loosened.
- A pair that needs a change of behaviour stays in the list; the pull request names it and says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] ADR-217 exists, status Proposed, and the code follows it.
- [ ] The guard covers every project of `engine/` and fails there on a new pair, a stale entry and a project left out.
- [ ] The pull request states per project the pairs when the guard first measured them and at the end, and a reason for each pair that is left outside Maps.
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

- The pairs of `Carbon.Maps`, and the engine's classes in `ConstructorSizeAllowlist.txt`.
- Unread members (prompt 414) and faults you find on the way: list them in the pull request, do not repair them.
