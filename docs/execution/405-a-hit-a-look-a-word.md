# 405 — Take the combat service apart: who is hit, what is seen, who is told

> **Type:** refactor
> **Scope:** `server/world/combat`, `engine/combat`
> **Depends on:** none; 406 runs in parallel and also removes lines of `ConstructorSizeAllowlist.txt`
> **Declared paths:**
> - `engine/Carbon.Combat/`
> - `server/Carbon.Application/World/`
> - `tests/server/Carbon.Host.Tests/`
> - `tests/engine/Carbon.Combat.Tests/`
> - `tests/engine/Carbon.Creatures.Tests/MonsterFightTests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/ConstructorSizeAllowlist.txt`
> - `tests/architecture/Carbon.Architecture.Tests/GameplayEntropyGuardTests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/DamageMitigationTests.cs`
> - `docs/execution/405-a-hit-a-look-a-word.md`
> - `docs/archive/execution/0400_0500/`

## Context

About thirty classes of the server take `CombatService`, most of them for one of its three jobs. It has nine constructor parameters and stands on the list of oversized classes.

## Findings

- Verified: `CombatService` applies hits (`ApplyMonsterHits`, two overloads), answers what can be seen and where an aim lands (`CanReach`, `HasLineOfSight`, `ComputeDashLanding`, `ComputeGroundCastPoint`) and tells players around (`QueueCombatHit`, `QueueSkillCast`).
- Verified: `HasLineOfSight` only forwards to `LineOfSight.IsClear`, and `RollCriticalHit` only to the engine's roll.
- Verified: two guards name the class: `GameplayEntropyGuardTests` and `DamageMitigationTests`.
- Suspected: `monsterLayer` is always `WorldLayers.Monster` and can go. Check the composition and the tests.

## Tasks

1. Give each of the three jobs a class, and every caller only the one it needs. Delete `CombatService`.
2. Move the geometry of a dash landing and of a point on the ground to an engine rule, if it needs nothing of the server.
3. Remove the forwarders: their callers ask the owner.
4. Take the class off `ConstructorSizeAllowlist.txt`, and let the two guards name the class that now holds what they guard.

## Constraints

- No player sees a difference: no number, packet, save, key or message changes. Where no test holds the behaviour you move, write one first and see it pass on the old code.
- At most seven constructor parameters, no partial file as a split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.
- The order of random rolls, of hits and of what is sent stays (ADR-026); the recorded runs hold it.
- A guard that passes because it no longer finds its class is the plausible wrong result: see it fail once on a broken copy.
- The hit path allocates nothing.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No class named `CombatService` is left in `server/` or `tests/`.
- [ ] None of the new classes stands on `ConstructorSizeAllowlist.txt`, and the list lost at least one line.
- [ ] `CombatServiceTests` lives on, split by the new classes, with no changed expectation.
- [ ] Both guards fail when the guarded rule is broken in the new class.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Damage numbers, `BoutStrike`'s rules, `WorldAdminNavigationService`.
- The other names on the list.
- Faults you find on the way: list them in the pull request, do not repair them.
