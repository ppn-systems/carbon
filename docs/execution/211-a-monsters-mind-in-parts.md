# 211 — A monster's mind in parts, and every change of mind in one place

> **Type:** refactor
> **Scope:** engine, server
> **Depends on:** 181
> **ADR:** none (follows ADR-111 and ADR-112)
> **Declared paths:**
> - `engine/Carbon.AI/**`
> - `engine/Carbon.Creatures/CreatureSystems.cs`
> - `engine/Carbon.Creatures/Systems/**`
> - `server/Carbon.Application/World/Combat/CombatService.cs`
> - `server/Carbon.Application/World/Combat/PlayerDamageService.cs`
> - `server/Carbon.Application/World/Monsters/MonsterSpawnService.cs`
> - `server/Carbon.Application/World/Pets/PetService.cs`
> - `server/Carbon.Application/World/WorldBoss/WorldBossService.cs`
> - `server/Carbon.Application/World/Defence/BaseDefenceService.cs`
> - `tests/engine/Carbon.AI.Tests/**`
> - `tests/engine/Carbon.Creatures.Tests/**`
> - `tests/server/Carbon.Host.Tests/**`

## Context

`AiStateMachine` steps all five states of a monster in one class. `StepEntity` takes 22 arguments, most of them only to fill `AiStepContext`. The speed of the ground is computed in four places with the same expression, the block "arrived at home" stands twice (walked home, and moved home when stuck), and the system stops a held actor with a copy of `SetEntityVelocity`. `AiNavigationSteerer` has four jobs: what an actor sees, following a path within the tick's budget, the direction of a chase (ring, flank, crowd), the next patrol point, and the jump over a cliff. `CreatureSystems.Register` fills four settable callbacks of `AiBehaviorSystem` with closures, one of them forty lines long.

A change of mind is written as `brain with { State = …, TargetEntity = …, RepathCooldownTicks = 0, … }` in 17 places: nine in the state machine, one each in `AiPack`, `MonsterSpawnService.JoinFight`, `PlayerDamageService.DropAggro`, `WorldBossService` and `BaseDefenceService`, and three in `CombatService` (two for the struck monster, one for its neighbours). They differ in which counters they reset, and two of the differences are faults (read in the code, not reproduced):

- `DropAggro` sends every monster whose victim went down and that has no other target into `ReturnHome`. A monster of a base defence (`Marches`) then "walks home", and home is the guard post: it heals an eighth of its health a second on the way, and when a fence holds it for 120 ticks it is moved straight onto the post with full health. `BeginReturnHome` knows this case and lets a marcher march on.
- `DropAggro` keeps `StuckTicks` of the chase. A monster that had been stuck for 120 to 159 ticks is moved home with full health on its first step. The comment in `BeginReturnHome` describes this very fault; only that method avoids it.

The rules by which a monster answers a blow stand in the server: how much threat a hit gives, that a monster on its way home turns round only within 85 % of its leash, and that a monster without a pack wakes all others within 160 units (`AlertNearbyMonsters`, nearly the loop of `AiPack.CallForHelp`).

The plan was made by reading master at `75a2d963`; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `AiBrainComponent` names its changes of mind: one method for each of chase someone, stand and strike, flee, go home (a marcher marches on), be at home, march to a post, and be told who the target is now. Each resets what belongs to it, the same way for every caller. After this change nobody outside `Carbon.AI` writes the state of a brain; `MonsterFactory` and `SettlementNpcSpawner` only make a new one.
- `Carbon.AI/Threat` holds the rules by which a monster gets and loses an enemy: being struck, calling for help (with a pack, and without one within 160 units), joining the fight of the one who called it, and forgetting someone who went down or left. The server says who struck whom and how hard; it no longer reads `State`, `LeashRadius` or `HomePosition` to decide what the monster thinks of it. `PetService.EndDistractionLocked` and the leash of `WorldBossService` use the same operations.
- Monsters without a pack answer a call by the rule of a pack: one that flees or walks home, and one that is dead, is left alone. This is the only other change of behaviour besides the two faults.
- One class per state, each with one public step over `AiStepContext` and the brain. `AiBehaviorSystem` builds the context, so no method takes more than the context, the brain and what a guard forbids to put into it (`AttachmentReuseGuardTests` refuses a field that names a reusable attachment; do not change the guard, fetch the store where it is used). What the states ask again and again (the speed of the ground here, stop, walk) stands once.
- `AiNavigationSteerer` becomes one class per job named above.
- What the body lets the mind do (held, winding up, how fast, what happens when it starts to flee) is one interface in `Carbon.AI` that the system takes in its constructor. `Carbon.Creatures` implements it in a class of its own; tests without creatures use one that is never held. The four settable callbacks go. `IsNight`, `NightAggroBonusMultiplier`, `WatchRadius`, the watchers and `GetDetectionScale` stay as they are: the world sets them, and prompt 164 is at work there.
- How often an actor thinks (ADR-112) is a rule of its own, not a private method of the system.

## Tasks

1. First on the old code, green: a recorded run in `Carbon.AI.Tests`, in the manner of `MonsterSpawnerGoldenTests`. Several thousand ticks of a world with walls, a sealed room, water, single cliffs, packs and loners, marchers, water creatures, runaways, a taunt, a held and a slowed actor, night, far-away actors that think less often, prey that walks, dies and comes back. It hashes position, velocity and brain of every actor each tick, and it asserts that every state and every change between states happened, so the pin covers what you move.
2. The two faults as failing tests: a marcher whose victim goes down marches on and does not heal; a monster stuck in a chase whose victim goes down walks home.
3. The brain's changes of mind and the rules of threat, then the callers in the server.
4. The states, the steering, the body, the thinking rate, one commit each.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback kept for an older version.
- The recorded run keeps its hash through task 4. In task 3 it may change once, for the rule of loners and for nothing else; say which actors it changed.
- The tick allocates nothing in steady state (`AiModuleTests`, `RespawnAllocationTests`, `MonsterThinkingRateWorldTests`), and results do not depend on the platform (`DeterministicMath`).
- Run `WorldTickBenchmarks` before and after on the same machine, five times each in turns; write both medians into the pull request. More than 3 % slower is not acceptable.
- In the server edit only the lines that change a brain or a threat table. Constructors and interfaces there belong to prompt 164, which runs beside this one.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Keep out: `MonsterBrainSystem` and `AttackSystem` except where they call something you moved, the spawner, `AuthoritativeWorld`.
- Beside this prompt may run: every other prompt of this list.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recorded run was green on the old code, and its hash after task 4 is the one after task 3.
- [ ] Both faults have a test that was red on the old code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE "State = .*AiState\." -- engine server` shows only `engine/Carbon.AI`.
- [ ] The pull request shows a table of the types before and after with their lines, the two medians of the benchmark, and what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Monster|FullyQualifiedName~Combat|FullyQualifiedName~Defence|FullyQualifiedName~Pet|FullyQualifiedName~PlayerDeath|FullyQualifiedName~WorldBoss|FullyQualifiedName~Rift"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New behaviour of monsters. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
