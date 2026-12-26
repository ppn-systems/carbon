# 246 — How a monster fights, in parts

> **Type:** refactor
> **Scope:** engine
> **Depends on:** 211, 215
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Creatures/**`
> - `engine/Carbon.AI/Steering/**`
> - `tests/engine/Carbon.Creatures.Tests/**`
> - `tests/engine/Carbon.AI.Tests/**`

## Context

Read on master 7f660bb6; nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

Prompt 211 split how a monster decides what it wants, and prompt 215 how an attack runs. Between the two stands `MonsterBrainSystem` (502 lines), whose `Update` is about two hundred lines long and does everything a fighting monster does in one tick:

- It decides whether the monster may act at all: stunned, dead, busy with an attack, without a target.
- It works out speed and damage from ground, status effects and a boss's rage.
- It keeps a shooter at its distance: retreat, the band it holds, circling, with a probe that is made at most once and carried through three `ref` parameters.
- It spreads a pack around the target: who is crowded, which place is free, how to walk there.
- It picks the attack with the best score among those that are ready and in reach.
- It gives the order and chooses the walking direction from two flags the picking left behind.

Values by rank (accuracy, agility) are two switches in this file. `TryFindTerrainOpenDirection` repeats what `AiSteering.TryFindOpenDirection` does and adds the ground.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **One type per job** (ADR-111): the state of one fighter for this tick (a `readonly ref struct` or a small struct passed by `in`: positions, distance, speed, damage, side); keeping distance; spreading around a target; picking an attack, whose answer says "this one", "closer" or "farther" in one value instead of two flags; and the system, which asks them in order.
2. **The probe for a retreat is made at most once** and lives in the type that keeps distance, not in three `ref` parameters.
3. **What a rank is worth** stands in one table beside `MonsterRank` or where the other rank values already are.
4. **One search for an open direction.** The ground is asked in one place in `Carbon.AI/Steering`. If the two searches differ on purpose, keep the difference as a named parameter and say in the pull request where it shows.
5. **Behaviour stays:** the same monster makes the same choice in the same tick. The order in which monsters act, the queries it makes and the arithmetic of the scores do not change.

## Tasks

1. A recorded run on the old code first: packs of melee, ranged and caster monsters of three ranks and one boss against two moving targets on ground with walls and water, at least 1,800 ticks with a fixed seed; every position, velocity and attack order goes into one hash. Add small tests for what the run does not reach: a shooter with its back to the wall, a crowd with no free place, an attack that is ready but too close.
2. The parts, one commit each; the hash never changes.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Nothing allocates on the tick. No virtual call or interface is added per monster and tick without a measurement that shows it costs nothing.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `Update` of the system has at most 60 lines, no type touched more than 250, no method more than eight parameters.
- [ ] The hash of the recorded run is the one of the old code.
- [ ] No existing assertion got weaker; the pull request lists each changed test with its reason.
- [ ] The pull request shows types and lines before and after, the time of the recorded run before and after (five runs each), and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- How a fight plays, new behaviour, balance, `WorldSimulation`, the states of `Carbon.AI`. Faults you find: list them.
