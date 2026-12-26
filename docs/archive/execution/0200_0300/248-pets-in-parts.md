# 248 — Pets in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 164 (part 2)
> **ADR:** none (ADR-104 keeps its rule)
> **Declared paths:**
> - `server/Carbon.Application/World/Pets/**`
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` (construction and the calls into pets only)
> - `engine/Carbon.Creatures/Pets/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Creatures.Tests/**`

## Context

Read on master ffc0319e; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

`PetService` (853 lines, a constructor of some thirty dependencies) has six jobs:

- **Taming:** the bait, the search for a tameable beast in reach, who hurt it (`TameClaim`), the roll.
- **The stable:** summon, dismiss, release and feed on request; growing from kills.
- **The pet in the world:** spawning and despawning its entity, hunger, being knocked out and coming back, hiding when the owner rides, swims, duels or is dead, following and teleporting.
- **Fighting:** which monster it goes for, its bite as the owner's hit, what it takes, the distraction.
- **Traits:** fetching, warning, prospecting, distracting, slowing.
- **What is sent:** the status of the stable, the identity of a pet to those who see it.

`PetCompanion` is one bag of twenty settable properties that all six write. `AuthoritativeWorld.Features.cs` holds ten private methods that only hand a call on. `TryResolvePetIdentity` builds a whole `SpawnIdentity` from a dictionary that the service keeps beside the companions. Rules without any need of the server stand among the server's code: how fullness falls, what a bite costs a pet, when it is knocked out and recovers, how much it heals a second, which presence it has.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **One class per job** (ADR-111): taming; the stable's commands and growth; the pet in the world (spawn, despawn, presence, moving); its fight; its traits; what is told about it. The tick step that joins them does nothing itself.
2. **The state goes with its job.** `PetCompanion` splits into the parts that belong to one job each (whom it fights and until when; what it distracts; what is to be told), or its setters become methods that say what happens (`Engage`, `KnockOut`, `Tell`). No job writes the state of another.
3. **Rules of the domain go to `engine/Carbon.Creatures/Pets`**: hunger, damage taken, being knocked out and recovering, healing, the presence that follows from the owner's state. `PetRecord` changes through methods, not through settable numbers.
4. **The world calls the class that knows** (ADR-130): the methods of `AuthoritativeWorld` that only hand on go where the caller can take the class itself. No cycle of constructors and no new `Late<T>`.
5. **Behaviour stays:** the same rolls with the same keys, the same order within a tick, the same messages, the same saved bytes. The values of the constants stay; those that say something about play (reach of the bite, tiles to fetch, warn and prospect, times of the distraction) get names in one place in the engine, not in `pets.json`.

## Tasks

1. Missing tests on the old code first, each red when its rule is broken: a pet left behind by more than the teleport distance comes to its owner; a pet does not bite what stands behind a wall; the slow trait does nothing to the event boss; a warning hint that drifts within a tile sends no second status; the prospector finds the nearest ore; a hungry pet neither fights nor grows but recovers; two pets of two owners at one monster each count for their own owner; an owner who leaves takes the pet out of the world and frees its identity.
2. The rules into the engine with tests of their own.
3. The parts, one commit each.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no reader for an older format.
- Zero warnings, no suppression, no new package, no new project or layer edge, no wire change, no schema change.
- The tick with pets allocates no more than today (`StepFixedTick_SteadyStateWithPets_StaysWithinAllocationBudget`).
- Everything runs under the world lock as today; `TryPetCommand` takes it.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched has more than 250 lines, no constructor of a part more than about ten dependencies; where one needs more, the pull request says why.
- [ ] The numbers of `WorldCompositionTests` do not rise.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types, lines and constructor sizes before and after, and what was not run.

## Verification

```bash
dotnet test tests/engine/Carbon.Creatures.Tests -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~Pet"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New species, traits and values; the pet window and how a pet is drawn. Faults you find: list them.
