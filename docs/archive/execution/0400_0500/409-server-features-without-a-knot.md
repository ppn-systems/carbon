# 409 — Break the pairs of server areas that still name each other

> **Type:** refactor
> **Scope:** `server/world`
> **Depends on:** none (prompt 410 runs beside it, in `desktop/`)
> **Declared paths:**
> - `server/`
> - `tests/server/`
> - `tests/architecture/Carbon.Architecture.Tests/AreaPairAllowlist.txt`
> - `tests/`, `tools/` and `desktop/`: only `using` lines and names that a move forces
> - `docs/`: only a moved path in a document that names it, and prompts 342 and 344 under `docs/execution/`
> - `docs/execution/409-server-features-without-a-knot.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-215 set three levels for `server/Carbon.Application`: shared types, features, composition. Prompt 408 emptied the pairs around `World.Players`. `AreaPairAllowlist.txt` holds what is left, and most areas are still in one cycle because of it.

## Findings

A scan by text, so check each against `AreaDependencyTests`, which reads the names as the compiler does.

- Verified: many pairs hang on one type that stands with a feature but serves several. `FlushTurns`, `SaveSoon` and `ChangedRows` (Persistence) are named by Bounties, Codex, Construction, Treasure, Farming and Rift. `CombatAnnouncer` (Combat) is named by Caverns, Needs and Progression. `AchievementDeed` (the area `World` itself) is named by Construction, PlayerTrade, Props and War.
- Verified: other pairs are one small lock or question on the wrong side: `CryptBossLock` and `SeaChestLock` named by `ChestAccess`, `OutpostBanners` by `StructureBlowService`, `StructureAccess` by `ChestAccess`, `TameClaim` by `NpcActorProfile`, `LandedMonsterHit` and `MonsterHitStatuses` by `SurvivedBlow`.
- Verified: `World.Persistence` names `FurnaceRebuild`, `ChestContents` and `TowerLedger` to load and flush them, and each of those areas names Persistence.
- Verified: `PlayerDeath` is named by `PlayerDamage` and `Starvation`, while Death names Combat and Needs.
- Suspected: the pairs of the area `World` come from `AuthoritativeWorld` and the few classes that hold it. They drive the composition, so they may belong with it.

## Tasks

1. Move the types that serve several features and name none into `World/Core`, or to the area whose subject they are.
2. Break the remaining pairs, one pair or one group with the same cause per commit, and shorten the list in the same commit. Move a misplaced piece first; put a narrow interface where its user stands only when no move is right. Where a feature must be loaded, saved or told of something by a general area, let the feature hand itself in through one contract that all such features share, not one interface each.
3. Correct the moved paths in prompts 342 and 344.

## Constraints

- Moves and dependencies only. No change of behaviour, tick order, order of loading or saving, locking, packets, saved data, messages or numbers.
- The plausible wrong result: a feature that hands itself in through a list runs in another order than before, or allocates an enumerator on the tick. Keep the order explicit in the composition and hold it with a test where none does.
- No forwarding type, no copy under the old name, no wrapper whose only use is to hide a name from the guard. An interface with one user and one implementer needs the reason that a move would be wrong.
- `World/Core` does not become a drawer: a type goes there only when several areas use it and it belongs to none (ADR-215 D1 and D2).
- No guard is loosened; `AreaDependencyTests.cs` is not edited here, except that an entry of its exception list may go or follow a moved file. ADR-111 and ADR-130 hold, with no new `Late` cycle.
- A pair that needs a change of behaviour stays in the list; the pull request names it and says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Every pair that is gone from the code is gone from `AreaPairAllowlist.txt`, no pair was added, and each pair that is left has its reason in the pull request.
- [ ] The pull request states the number of pairs and the size of the largest cycle of areas, before and after.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Recorded runs and fingerprints pass with no changed expectation.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The classes in `ConstructorSizeAllowlist.txt`, unless a move shortens one by itself.
- Faults you find on the way: list them in the pull request, do not repair them.
