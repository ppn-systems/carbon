# 228 — A fight is fair to both sides

> **Type:** fix
> **Scope:** server
> **Depends on:** 164 part 2, 211, 215, 221
> **ADR:** none (ADR-091 already says that a kill without a player pays nothing)
> **Declared paths:**
> - `engine/Carbon.Combat/**`
> - `engine/Carbon.Creatures/Definitions/**`
> - `engine/Carbon.Creatures/Systems/BossLairSystem.cs`
> - `engine/Carbon.Creatures/Spawning/LandBossLairSource.cs`
> - `server/Carbon.Application/World/Actions/**`
> - `server/Carbon.Application/World/Combat/**`
> - `server/Carbon.Application/World/Construction/MonsterSiegeService.cs`
> - `server/Carbon.Application/World/StatusEffects/**`
> - `server/Carbon.Application/World/Treasure/TreasureService.cs`
> - `server/Carbon.Application/World/Caverns/CavernCryptCoordinator.cs`
> - `server/Carbon.Application/World/Shrines/ShrineService.cs`
> - `server/Carbon.Application/World/Bouts/**`, `server/Carbon.Application/World/Duels/**`
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` and its hosts (wiring only)
> - `server/Carbon.Infrastructure/Configuration/HostRuntimeOptions.cs`, `server/Carbon.Host/**` (the tick rate only)
> - `deploy/**`
> - `tests/engine/**`, `tests/server/Carbon.Host.Tests/**`
> - `docs/monsters.md`, `docs/travel-and-shrines.md`, `docs/base-defence.md`, `docs/server-operations.md`, `docs/server-settings.md` (whichever of them say something about it)

## Context

Read in master at 2cc58615 and confirmed by a second reader. 211, 215 and 164 part 2 have moved some of these lines since. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **A monster that a spike trap kills was never killed.** `MonsterSiegeService` despawns the entity and removes the actor. Nobody calls the path of a death: no loot, no power, no quest, bounty, codex or achievement, also when a player did all the other damage; the crypt does not hear that its warden died, so its chests stay empty (ADR-126 D2). `StatusPulseService` does the same when a deadly burn or poison has a caster who has left the world.
- **A treasure guard that dies this way loses the hunt.** The hunt counts a guard whose entity is gone without a word as taken away, sends the others off and says "the guards are gone".
- **A skill wakes nobody.** `Attack` returns into `UseSkill` before the line that stands a resting or sleeping player up. They fight on with 1.5 times the stamina and rest while they do it.
- **A swing pays for a monster it cannot reach.** The search for targets in the arc does not ask for a clear line; `ApplyMonsterHits` does later. With a monster behind a tree, the swing costs stamina, strikes neither the monster nor the tree. In a duel an opponent behind a wall does the same.
- **A shot stops at a body.** `ProjectileImpactService` takes the first player in the order of the registry whose body touches the path: a dead one swallows the shot, and the farther of two is hit before the nearer.
- **A shot forgets who fired it.** It carries damage and look, but asks for the kind of damage, the level and the effect by the shooter's id when it lands. When the shooter is dead by then, fire becomes a plain blow, the level becomes the victim's own, and the effect is gone.
- **A land boss rises in a house.** The place of a lair is checked once for structures, roof and campfire, and then kept for as long as somebody is near.
- **A blessing prayed for in a duel is lost.** The end of a duel puts back the effects from its start, so the blessing goes and the shrine stays used for the day.
- **An attack that names only `minHpFraction` is refused**, although a `maxHpFraction` of 0 means "no upper limit" everywhere else.
- **The tick rate can be set, but the monsters do not know it.** `CARBON_TICK_RATE` takes 1 to 65535. What players do is counted in seconds, what monsters do (wind-up, cooldown, giving up, respawn, push) in ticks of a 30 Hz world. At 20 Hz every monster is a third slower.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — One way to die.** Every death of a monster goes through one door, whatever killed it: a blow, a shot, a pulse, a trap. The door takes the monster and the player to credit, and tells loot, power, quests, bounties, codex, crypt and treasure hunt. Only what is taken away without dying (despawn, weather, the end of a hunt) goes past it.
2. **D2 — Who gets the kill.** The credit is the last player who hurt the monster and is still in this world. With nobody to credit the death still counts as a death (the crypt fills, the guard is beaten), but it drops nothing and pays nothing, as ADR-091 says for lightning. A trap alone is therefore no farm.
3. **D3 — Who fights is awake.** A skill that is really cast stands the player up, at the same place where it ends the protection.
4. **D4 — Only what can be hit counts.** Targets behind something solid are left out before the swing decides what it strikes and what it costs, for monsters and for opponents in a duel, through one shared question.
5. **D5 — A shot hits the first living body on its way,** the nearest on the path of this step.
6. **D6 — A shot knows everything it needs from the moment it is fired:** kind of damage, level, effect and the word for the death message.
7. **D7 — A lair is asked again before each rise.** When the place is no longer free, the next one of the cell is taken, or the boss waits.
8. **D8 — No praying in a duel.** A prayer is refused from the countdown on, with the notice that other refused actions give, and a running prayer ends without cost when a duel is accepted.
9. **D9 — `Validate` reads the limits as `CanUseAt` does.**
10. **D10 — The world runs at 30 ticks a second.** The rate becomes one named constant that the host, the content and the balance tool share; the operator's setting goes, with its variable, its line in `deploy/` and in the documents. When the variable is still set to something else, the start fails and says why. Constructors that take a rate for tests keep it.

## Tasks

1. Tests first, each red on the old code, one group for each decision. For D1 the same table of listeners for every cause of death.
2. The changes above, D1 and D2 in a class of their own (what a death is, who is credited), not as another method of the world.
3. The documents.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111): rules in the engine where they need no world, services with narrow constructor dependencies.
- Nothing allocates on the tick in steady state.
- No wire change, no schema change, no compatibility with old settings.
- The recorded runs of 211 and 215 keep their hash unless a decision here changes what they record; then the commit says which one and why.
- Beside this prompt may run 238 (claims, repair) and 165 (tick order): keep your edits in shared files small.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- `git grep -n "CARBON_TICK_RATE"` shows only the refusal and its test.
- The benchmark of the world tick stays within 3 % of master.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/engine/Carbon.Combat.Tests -c Release
dotnet test tests/engine/Carbon.Creatures.Tests -c Release
dotnet test tests/server/Carbon.Host.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- How strong traps, monsters or skills are.
- Claims on drops, repair, the recall scroll (prompt 238).
- What the client shows of a death (prompt 221).
