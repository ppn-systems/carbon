# 342 — A blow, a death, a reward

> **Type:** refactor
> **Scope:** server, engine (one small rule)
> **Depends on:** 327 part 1, 339 part 1. Part 2 also on part 1 of this prompt and on 330 part 2
> **ADR:** none (ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/{Combat,Death,StatusEffects,Parties,Bouts}/**`
> - `server/Carbon.Application/World/WorldEnvironmentState.cs`, `server/Carbon.Application/World/Players/PlayerState.cs` (one question each, D4 and D7), `server/Carbon.Abstractions/World/Snapshots/WorldEnvironmentSnapshot.cs` (one field, D4)
> - `engine/Carbon.Combat/**` (one new file, D8), `tests/engine/Carbon.Combat.Tests/**`
> - `tests/server/Carbon.Host.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**`, `docs/technical/architecture.md` (the class names it lists)
> - Caller edits only: `server/Carbon.Application/World/Hosting/**`, `server/Carbon.Application/World/{AuthoritativeWorld,WorldSessions}.cs`, `server/Carbon.Application/World/Hosting/Composition/PlayerCommandGates.cs`, `server/Carbon.Application/World/Rift/RiftBodies.cs`, `server/Carbon.Application/World/Duels/DuelHold.cs`, `server/Carbon.Application/World/Caverns/{CavernHazardStep,CavernHazardStrike}.cs`, `server/Carbon.Application/World/Weather/{WeatherService,NightState}.cs`, `server/Carbon.Application/World/Players/PlayerReport.cs`, `server/Carbon.Application/World/Siege/TrapBites.cs`, `server/Carbon.Application/World/Loot/WalletPickup.cs`, `server/Carbon.Application/World/Death/Starvation.cs`, `server/Carbon.Application/World/Admin/AdminSlayer.cs`, `server/Carbon.Application/World/Projectiles/**`, `server/Carbon.Application/Commands/ModScriptCommandExecutor.cs`, `tests/desktop/Carbon.Desktop.Tests/MountRideTests.cs`

Two pull requests: **part 1** is the end of a monster (D1 to D5), **part 2** a player who is hurt (D6 to D11). Task 1 belongs to part 1 and serves both.

## Context

What follows a blow stands in eight classes that each take half the world. Measured before the prompts this one depends on; count again when you start:

| Class | Parameters | What it does besides its name |
| :--- | ---: | :--- |
| `MonsterRewardService` | 26 | who may be paid at all, the pay of each hit, what falls (the table, bonus rolls, a worn piece, a map, a token), the pet's growth, the event for observers, the credit for contracts, codex and deeds |
| `PlayerDeathService` | 21 | respawn, its price and its payment, who else settles a fall, laying the body down, the gold, the message |
| `PlayerDamageService` | 16 | monster swings, monster shots, thorns, life steal, status effects of a hit |
| `StatusPulseService` | 13 | pulses on players, pulses on monsters, and the list of effects the owner is shown |
| `PartyRewards` | 11 | who stands near, the split of power, the split of gold, the bars of the party frame |
| `BoutService` | 11 | the strike, the pulse, the defeat, readying a duelist; it takes `CombatService` twice |
| `ProjectileImpactService` | 10 | three kinds of target, each with its own search on the path |
| `MonsterDeathService` | 9 | who hurt a monster, who is credited, four callbacks for special kills (guard, event boss, arena, warden of a crypt) |

The same rule stands more than once:

- **The body laid down**: `KillPlayerLocked` and `RiftBodies.LayDown`, nearly word for word.
- **The credit of a kill** (contract, codex, deed, quest deed, mark for saving): five lines for the killer, the same five for each other member of the party.
- **A hurt monster**: `MonsterDeathService` for a hit, `MonsterPulses` for a pulse. One difference is meant: a pulse on the event boss adds its damage but is no blow, and it tells the pet nothing.
- **"Is this a blood moon"**: twice in `MonsterRewardService`, in `NightState` and in `ModScriptCommandExecutor`.
- **"Nothing hurts this player"** (dead, god mode, creative, protected): `PlayerDamageService`, `CavernHazardStep`, `WeatherService`.
- **The attack profile of a monster** is looked up twice in `PlayerDamageService`. One difference is meant: a swing needs a phase that is not `None`, a shot does not.
- No double: the cadence of kills that the balance simulator holds twice. `SwingInterval` is one rule in the engine for both sides.

Random rolls are keyed by tick and ids (ADR-026), so most of them do not notice who calls them. What does depend on order: `PlayerState.CombatRollNonce`, the loot pity, the carries of thorns and of party rewards, the party's loot turn, and the network ids of drops. The recorded run (`WorldMessageStreamTests`) lets a lone fighter meet every kind of monster, die and stand up. It holds kills shared by a party of three who stand near, but none with a member who is far or dead, no blood moon, no thorns, no worn piece that falls, no guard or boss dying of a pulse after its caster left, no death while the record is held.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. The names are proposals, the duties are not.

### Part 1: the end of a monster

- **D1, one door for a hurt and a dead monster.** `MonsterDeath` takes a hit, a pulse and a death. `RecentHurters` (simulation, players) remembers who hurt it and says who is credited. `KillClaims` answers for guards, event boss, arena, crypt wardens and battle monsters, for the blow, the pulse and the kill; the callbacks in the constructor go. The second way in `MonsterPulses` goes, its meant difference stays.
- **D2, the pay of a hit and the pay of a kill are two classes.** `HitPay` decides whether a hit pays and gives its share. `KillPay` holds only the order of a kill, which is today's: loot of the table, bonus rolls, worn piece, map, season token, pet, rest of the pool, event for observers, credit.
- **D3, what a kill is made of**:
  - `KillPower` (progression, power, party): the share of the pool for a hit and for the rest, alone or split;
  - `KillLoot` (commerce, environment, creatures, worn piece, spoils): what falls. The worn piece with its own keyed roll is `WornPieceDrop`;
  - `KillCredit` (contracts, codex, deeds, changes): the five lines once, called for the killer first and then for each member in today's order. `KillAnnouncement`: the event for observers, built only when someone observes.
- **D4, a blood moon is asked of `WorldEnvironmentState`**, in one member. The two in the rewards and `NightState` ask it; `ModScriptCommandExecutor` holds only a `WorldEnvironmentSnapshot`, so that gets a field which the state fills with the same answer. No packet changes.
- **D5, a party in three parts**: `PartyNearby` (who is near and alive), `PartyGold` (the split of gold with its carry and turn) and `PartyVitals` (the bars of the frame, which are no reward). `PartyShare` stays the rule it is.

### Part 2: a player who is hurt

- **D6, a blow on a player has one order.** `PlayerDamage` holds it: may it hurt, resolve, avoided or not, what a landed blow calls off, death or health, the effects of a survived blow, the message. What a landed blow calls off or wears (the duel's countdown, armour, boat, ride, meal, line, sleep) is one class, in today's order. Who may be hurt at all (the tower spares, duels, D7) is another, so that `PlayerDamage` stays within seven parameters. Life steal, thorns and the status effects of a hit are a class each. `MonsterHitStatuses` takes the blow as one value instead of eighteen loose parameters. `MonsterStrikes` turns a swing or a shot of a monster into a blow; the profile is looked up in `MonsterBlowReader`, with its meant difference.
- **D7, "nothing hurts this player" is a question to `PlayerState`**, asked with the tick. The three places use it; places that ask for less (bouts, oxygen, the rift) stay as they are.
- **D8, the carry of thorns is a pure rule in `engine/Carbon.Combat`**: carry and share in, whole points and new carry out, with a table test.
- **D9, death is an order over parts.** `PlayerDeath` keeps the order of today:
  - who else settles the fall: war, then duel, then the arena (tower or rift). One class that says whether it was settled; `ArenaFallen` goes into it;
  - `FallenBody` lays the body down, for a death and for the rift. What only one of the two does stays with that one;
  - what a death ends: protection, meal, sleep, threat, effects. The meal ends through the stop of `PlayerMeals` with its reason (339 part 1 makes it), never through `EatActionSystem` here: a blow has already interrupted it, but poison, starvation and an operator have not. Sleep ends before the effects are cleared, because waking can grant one;
  - `DeathGold` (none while the record is held or owed) and `DeathNotice` (the killer's name and the price).
- **D10, standing up is not part of dying.** `Respawn` checks, takes the price and calls `PlayerRevival`. The price is one class, read by the message of a death and by the payment. The connection lookup and the lock stay at the entrance that has them.
- **D11, pulses, bouts and shots by target**:
  - pulses on players and pulses on monsters are two classes, called by the one reader of the pulse events; the owner's list is staged by a third that `PlayerReport` takes;
  - the strike on an opponent, the pulse on a fighter, the defeat and readying a duelist are four classes, and `CombatService` is taken once. If the defeat or the readying can now be built before the duels, `Late<BoutService>` ends and the number in ADR-130's guard goes down by one; it must not rise;
  - a shot asks one path rule for the nearest target and hands the hit to the class for a monster, an opponent or a player. `IProjectileHitHandler` stays, a test needs its double.

### Both

- **D12, nothing changes for a player or a store.** The messages and their order in a tick, every random draw, every reward, every packet, stored row and config file and the network ids of drops stay the same. A fault you find is listed in the pull request, not repaired.
- **D13, looked at and left**: `StatusEffectService` (one owner of the buffers), `EnchantStrikeHooks`, `SkillStatusService`, `StrikeTargets`, and `CombatService`, which needs a prompt of its own. Hazards and starvation go on telling the hit and the death in their own order.

## Tasks

1. On the old code, before anything moves: a scene in `tests/server/Carbon.Host.Tests/ScriptedRun/`, played by `WorldMessageStreamTests`. After each step it writes the messages, the bags, and for each player the roll nonce, loot pity, both carries and the party's loot turn. Its marks prove that each case really happened:
   - **monsters**: a party of three (all near; one far; one dead), a kill under a blood moon, each rank, a worn piece, a map and a token that fall, a treasure guard, the event boss by blow and by pulse, a monster of the tower and of a battle, a pulse whose caster left, a trap;
   - **players hurt**: thorns, life steal, a dodge, god mode, protection, and a blow during a meal, a cast line, sleep, a boat and a ride;
   - **players killed**: by a blow, a shot whose shooter is dead, poison, a cavern hazard, starvation and an operator; in a duel, a war, the tower and a rift; with the record held; then both ways of standing up, one with too few diamonds.
   - The run compares two commits: keep the transcript of the last commit on the old code with this scene (`CARBON_TRANSCRIPT_OUT`), and compare every later commit with it. If a case cannot be reached in the script, a world test of its own covers it; name it in the pull request.
2. Before the split: three runs of `TickTimingReport` and the allocation tests, kept for the comparison.
3. Part 1: D4, D1, D5, D3, D2. Each class is its own commit, which deletes the old code and moves the tests that name it.
4. Part 2: D7 and D8, then D6, D9, D10, D11, in the same way. In both parts also the class names in `docs/technical/architecture.md`, and the comparison of task 2.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, and finished prompts lie in `docs/archive/execution/`.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. At most seven constructor parameters, and no record that only bundles services to get under seven.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no callback where a class can be taken, no interface with one implementation unless a test needs it.
- No allocation on a blow, a kill, a death or a pulse that does not allocate today: values are passed as `in` structs, and nothing is captured. The tick is not slower.
- The world's lock is held where it is held today; methods that expect it keep the `Locked` suffix. No new lock, no step of `WorldTickOrder` moves.
- A difference from the kept transcript is a fault of the commit. The scene is not changed after the first commit that moves code, except for the names it calls.
- Other branches change the callers named above. Merge `master` before each part and keep those edits to the call itself.
- Neighbours: 343 pull request 1 splits the weather and the seasons, which `KillSpoils` and D7 meet; 344 pull request 3 splits `EconomyService` and starts from `KillLoot`, `WornPieceDrop` and `DeathGold` made here. Where one has landed, start from it; where not, change only your lines.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The transcripts of the old run and of task 1 are identical before and after each part.
- [ ] Part 1: `git grep -nwE "MonsterRewardService|MonsterDeathService|PartyRewards" -- "*.cs"` finds nothing.
- [ ] Part 2: `git grep -nwE "PlayerDeathService|PlayerDamageService|StatusPulseService|BoutService|ProjectileImpactService|ArenaFallen" -- "*.cs"` finds nothing.
- [ ] No class made or split here has more than seven constructor parameters or 250 lines.
- [ ] Each rule in the list of doubles in the context stands in one place; the pull request names it.
- [ ] `git grep -n "EatActionSystem" -- server/Carbon.Application/World/Death` finds nothing.
- [ ] `WorldLateCycles` is equal or lower and `WorldInterfaces` is still 0.
- [ ] `KillRewardAllocationTests`, `StatusHitAllocationTests`, `PartyAllocationTests`, `RespawnAllocationTests` and `ServerTickAllocationTests` pass with unchanged budgets; the tick time lies within the spread of the three runs of task 2.
- [ ] No existing assertion got weaker. The pull request shows types, lines and parameters before and after, and what was not run.

## Verification

```bash
CARBON_TRANSCRIPT_OUT=/tmp/run.txt dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~WorldMessageStreamTests"
CARBON_TICK_TIMING=1 dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~TickTimingReport"
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release   # part 2
tools/ci/verify.sh --merge-master
```

## Out of scope

- Who is struck, where loot lies, odds, amounts and times; the operator's acts and the needs of a body (339); how a shot is told to clients (330); the inside of war, arenas, duels and `EconomyService`.
- `CombatService`, and lightning that kills a monster without pay, which ADR-091 decides. Faults you find: list them in the pull request, do not repair them.
