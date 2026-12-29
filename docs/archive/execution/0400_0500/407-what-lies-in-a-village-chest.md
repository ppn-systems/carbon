# 407 — Move the loot of village chests to config and its rules to the engine

> **Type:** refactor
> **Scope:** `engine/economy`, `server/world/storage`, `resources/config`
> **Depends on:** none
> **Declared paths:**
> - `engine/Carbon.Economy/`
> - `engine/Carbon.Items/`
> - `server/Carbon.Application/World/Storage/`
> - `server/Carbon.Application/World/Caverns/`
> - `server/Carbon.Application/World/Hosting/`
> - `server/Carbon.Host/Composition/`
> - `server/Carbon.Host/Configuration/`
> - `server/Carbon.Infrastructure.Config/`
> - `resources/config/village_chests.json`
> - `tests/engine/`
> - `tests/server/Carbon.Host.Tests/`
> - `tests/shared/`
> - `tests/architecture/Carbon.Architecture.Tests/`
> - `docs/gameplay/`
> - `docs/balance/`
> - `docs/execution/407-what-lies-in-a-village-chest.md`
> - `docs/archive/execution/0400_0500/`

## Context

What lies in the chests of a village is written in C# in the server, while every other loot table is a config document that an operator or a mod can change and that is checked at the start.

## Findings

- Verified: `VillageChestLootRoller` holds six pools, the chance of a chest by building, the share of villages without any, the number of rolls, and the chances and weights of upgrades and enchants as literals.
- Verified: `CavernChestLootRoller` is a pure rule over the engine's `MineLootPool`, but stands in the server.
- Verified: both draw by weight and turn a drawn item into a stack in the same steps; the village one also rolls upgrades and enchants.
- Verified: `ContentStep.ServerOnlyDocuments` lists the documents no client gets; the loot of the mines (`mineBands` in `treasure.json`, compiled by `MineLootCompiler`) is the model.
- Verified: `ChestPickRecordTests` pins exact picks, and `GameplayEntropyGuardTests` names `CavernChestLootRoller`.

## Tasks

1. Write the numbers, unchanged, into `resources/config/village_chests.json`, a server-only document, compiled and checked at the start like `treasure`. An unknown item, an empty pool or a weight below one refuses the start and names the file.
2. Move both rollers to `engine/Carbon.Economy`, with one weighted draw and one way to make a stack. What places loot into the world stays in the server.
3. Delete the literals and the old classes.
4. Tests: the document is not among what a client is sent; each refusal; the shipped document gives the recorded picks.

## Constraints

- The same key gives the same chest as before: the order of random draws stays, item for item (ADR-026).
- Today an unknown code is skipped after its draw. With the check at the start it cannot occur; do not change the draws of the known ones.
- The engine is compiled into the client: a drop rate left as a constant there, or a document missing from `ServerOnlyDocuments`, is the plausible wrong result.
- At most seven constructor parameters, no partial file as a split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `ChestPickRecordTests` and `VillageChestLootTests` pass with no changed expectation.
- [ ] A search for an item code in `server/Carbon.Application/World/Storage` finds none of the old pools.
- [ ] `village_chests` stands in `ServerOnlyDocuments`, and a test proves that it is not sent.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Other numbers for the loot, new items, `VillageChestStock`'s rule of when a chest is filled.
- Crypt and mine loot tables.
- Faults you find on the way: list them in the pull request, do not repair them.
