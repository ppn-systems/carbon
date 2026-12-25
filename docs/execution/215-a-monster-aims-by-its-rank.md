# 215 — A monster aims as well as its rank, and an attack is carried out by its kind

> **Type:** fix
> **Scope:** `engine`, `server`
> **Depends on:** none
> **ADR:** none (follows ADR-048 and ADR-111)
> **Declared paths:**
> - `engine/Carbon.Combat/Attacks/**`
> - `engine/Carbon.Creatures/Systems/MonsterBrainSystem.cs` (the aim and the call that starts an attack)
> - `server/Carbon.Application/World/Combat/PlayerDamageService.cs` (`ReflectThorns`)
> - `server/Carbon.Application/World/Combat/CombatService.cs` (what `ReflectThorns` asks of it)
> - `tests/engine/Carbon.Combat.Tests/**`, `tests/engine/Carbon.Creatures.Tests/**`, `tests/server/Carbon.Host.Tests/**`
> - `tools/benchmarks/Carbon.Benchmarks/**`

## Context

Read on master 049fae15c, nothing was reproduced. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **Two rules for one aim.** `MonsterBrainSystem.ResolvePredictedAimPosition` leads a moving target by rank: a common monster uses 55 % of the right lead, a boss 98 %. From the first tick of the wind-up `AttackSystem.ExecutePhase` replaces that aim with its own, which knows no rank: for a shot through the whole wind-up, for a blow and a cone through its first 60 %. So a common archer leads as well as a boss, and the numbers of the brain count only for ground circles and leaps.
- **A blow its striker may not survive.** `AttackSystem.Update` walks the pool of attack states by index and writes the result back by index after the effects have run. That is safe only while nobody who attacks dies inside. The comment of `PlayerDamageService.ReflectThorns` promises it ("it stops at 1 HP"), but the limit is taken before `CombatService.ApplyMonsterHits` multiplies the damage by what the player's statuses give (`war_haste` 1.12 and more with its level, `focus` 1.04). A monster with few hit points left can die of its own blow. Then `DespawnEntity` takes its state out of the pool, the state of the last monster moves into its place, and the write puts the dead monster's attack over it: somebody else strikes with a blow that is not theirs.
- **One switch for everything.** `ExecutePhase` holds the four kinds of attack in the four phases, with their numbers in place (a creep of 50 units a second in the wind-up of a lunge, 60 %, 0.55 s, 0.25 s). `TryBeginAttack` takes eight arguments.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **One aim rule** in `Carbon.Combat/Attacks`: where the target will be when the blow arrives, from its movement, the time left, the way of the shot and how well the attacker aims. It is asked when the attack starts and on every tick on which the attack still follows. How well an attacker aims comes with the order to attack and is kept in the state of the attack; the ranks and their numbers stay in `Carbon.Creatures`. The brain no longer works out a point.
- The numbers that act today stay (the ones of `AttackSystem` for shots, blows and cones, the ones of the brain for circles and leaps), each multiplied by the rank's share. A boss aims as today, a common monster is easier to dodge. Give the numbers names.
- **An order** (`AttackOrder` or a better name) replaces the arguments of `TryBeginAttack`.
- **One class for each kind** (blow, shot, spell, leap) says how it moves the attacker, whether it still follows its target and whom it strikes. The timeline (which phase comes next, how long it is) is a rule of its own without a world. `AttackSystem` keeps the loop, readiness and cooldown, interruption and the events. No allocation and no virtual call per tick that the benchmark can see.
- **After the effects have run nothing is written by index.** The state goes back to the attacker if it still lives. `IAttackEffects` says that a hit may end either side.
- **A reflected blow leaves one hit point**, after every multiplier. That is a property of the hit that `CombatService` carries out, not a sum that its caller makes beforehand.
- Phases, ticks, events, areas, the limit of 16 struck targets (ADR-048) and the numbers of every profile stay.

## Tasks

1. Tests on the old code, red for the two faults: a common archer and a boss archer shoot at the same runner and lead by their ranks; a monster with few hit points hits a player with thorns and `war_haste`, and the attack of another monster in the pool goes on untouched. If one of them is not red, say why in the pull request.
2. The aim rule and the order.
3. The kinds and the timeline, one at a time, each with its tests.
4. The reflected blow.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A class takes in its constructor only what it calls; more partial files are not a split. No forwarding member, no `Obsolete`.
- Simulation code is deterministic: no clock, no random source, no order of a dictionary.
- `AttackSystemTests` and the tests of the creatures keep what they assert; a test may change its way in.
- Prompt 211 rebuilds `Carbon.AI`, `Creatures/Systems` and `DropAggro` at the same time. In `MonsterBrainSystem.cs`, `PlayerDamageService.cs` and `CombatService.cs` touch only the lines this change needs, and leave the change of mind of a struck monster alone.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The two faults have tests that were red first; the pull request shows their output.
- [ ] Every test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE 'Predict|leadSeconds|accuracy' -- engine/Carbon.Creatures` shows only the table of the ranks.
- [ ] `WorldTickBenchmarks` before and after: no more than 3 % slower, no allocation in the tick.
- [ ] The balance report (`tools/balance-sim`) is identical, or the pull request says what moved and why.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release --filter "FullyQualifiedName~Combat|FullyQualifiedName~Creatures"
dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~Combat|FullyQualifiedName~Monster|FullyQualifiedName~SmallBonus"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The state machine of the monsters (prompt 211), projectiles in flight, player skills.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
