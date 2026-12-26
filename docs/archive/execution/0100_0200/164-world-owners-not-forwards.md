# 164 — The world lends itself to nobody: every need has an owner

> **Type:** refactor
> **Scope:** `server`, `tests`
> **Depends on:** 159, 160, 161 (merged); 129, 153 and 157 are in the base of the branch and land as squashes; 137 lands later
> **ADR:** ADR-130 (new, first commit), amends ADR-111
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Host/Program.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/shared/TestWorld.cs`
> - `tests/architecture/Carbon.Architecture.Tests/WorldCompositionTests.cs`
> - `docs/adr/ADR-111*`
> - `docs/adr/ADR-13*`

## Context

`AuthoritativeWorld` has 4,781 lines, implements 46 narrow interfaces (19 of them with one consumer) and hands itself to its features about 160 times in a constructor of 484 lines. ADR-111 asked for features that take what they need; what came out is one object that answers for everybody, so that a feature still depends on the whole world, only under another name. Tests build a world through a second constructor with 21 parameters and about 25 silent defaults, which differ from what the server uses.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Every pull request named below is the work of one session on one branch. The first message of your session names your part; the other parts are out of scope for you, and so are their paths. The coordinator starts the next part when the one before is merged. Without a named part do the first one that is not on master yet.
- Start with the rule and the guard. A new ADR (next free number, 130 today) amends ADR-111 D2 and D3: a feature takes the class that owns what it needs; a narrow interface exists only when two consumers use it or when it closes a construction cycle; only WorldSessions, WorldTransfers, the connection port and WorldFastTravelRouter look a world up. WorldCompositionTests gets numbers that only shrink: interfaces on AuthoritativeWorld (46), `this` passed on in its constructor (about 160), files of WorldOutboundSink (24), ItemHandlers (7), EntityHandlers (3) and the smaller partial types under server/.
- Then a commit with tests only. The calls of the 21-parameter constructor (87 in 65 test files, 12 of them desktop tests) go to TestWorld. RecordingOutboundSink, which 80 files name, leaves AuthoritativeWorldMultiplayerTests for its own file. The last reads of private fields go to WorldProbe. After that the constructor is deleted, and so are the about 25 silent defaults `dependencies.X ?? ...`: what Program.cs always passes becomes `required`, and test defaults live in TestWorld.
- World/Hosting gets four small classes in place of closures over the world: WorldTables (item rules, economy, skills, races, prop harvest; the only place where a hot reload swaps them), WorldTickClock (implements IWorldClock), NetworkIds, and WorldTraits (fixed facts: kind, town, war, tower, rift, safe zone). They replace `() => _itemRules` (41), `() => _currentTick` (22), `() => _economy` (18) and `() => _skills` (3). A service reads a table when it uses it and never keeps a copy, as the closures did.
- A need with one owner: the consumer takes the owner. ISlotSender becomes PlayerUpdateReplicator, INearbyViewers AreaOfInterest, IPowerRewards and IPlayerGrowth (the same call twice) PowerAwardService, ISystemNotices WorldChatService, ICombatHits CombatService, IDuelStrikes, IBoutPulses and IBoutDefeats BoutService, ICasts FishingService, IWarFallen WarfieldService, IRiders MountService, ISurvivalStates and IMealInterrupts SurvivalService, IHeldItemWear and IToolWear EquipmentWearService, IEventBoss WorldBossService. The 19 interfaces with a single consumer are deleted; one with several consumers stays only where it closes a cycle, and then the owner implements it.
- A need with several owners becomes one small sealed class in the folder of the feature that asks: CharacterChanges, BagLocks, PlayerDeeds, PlayerFates, KillClaims, KillSharing, KillSpoils, MonsterBlowReactions (with the hit rule of IPlayerHitReactions), PlayerVehicles, WornGear, SpawnedMonsterRules, MonsterPulses, ReservedGround, ArenaFallen and BoutExits. Each takes exactly the services it calls.
- Construction cycles close through `Late<T>` in World/Hosting and nowhere else: it is set once and throws when read too early or set twice. The guard counts its uses (17 to 19 expected). Closures over fields that are still null go.
- The nested types leave the world: PlayerActionHost becomes PlayerActionContext, ServerAttackEffects becomes MonsterAttackEffects, ProjectileHits joins ProjectileImpactService. Rules that sit in the world go to their owner: SpawnOwnedRewardLocked to GroundLootService, CountBossKindLocked to MonsterRewardService, IsNearMailboxLocked to MailWorldService, IsPerishableFoodLocked to NeedsService.
- WorldReload applies a WorldCatalogSnapshot in the order of today: skills, economy, items, enchant hooks, needs, races with a recompute, progression, status effects, stamina, water, regrowth, harvest, codex. Water, races and harvest also become dependencies of a new world. The positional ApplyGameData overload stays as a forward until prompt 165, because WorldDirectory belongs to prompt 170.
- Nine services take the whole IWorldOutboundSink (enchanting, creative, sockets, wallet, prop harvest, player updates, building, inventory, forge) for a branch that never runs in the game: they send at once when `IWorldClock.IsDrainingCommands` is false, but `WorldCommandExecutor` runs every command while the tick drains the queue. Check that, then delete the branch in every place that asks `IsDrainingCommands` or `_isTickDraining`, with both of these, with `PostLockBuffer` and its tests when nothing else uses it, and with the sink of a service that then sends nothing itself. Tests that called a service outside the queue go through the queue. A service that still sends takes the narrow sink it calls.
- What stays: the lock, the tick order, the order in which systems, actors and network ids are created, and every member of AuthoritativeWorld that WorldDirectory calls. No new lock and no allocation per tick.
- Three pull requests in a row: (1) tests, ADR and guard, (2) owners, (3) reload, the branch that never runs and nested types. Each leaves the gate green.

## Tasks

1. Read the scripted run of prompt 159 and run it: its text is your pin, before and after every commit.
2. ADR-130 and the numbers of the guard.
3. Pull request 1: tests only (`TestWorld`, `RecordingOutboundSink` in a file of its own, `WorldProbe`, the old constructor and the defaults go).
4. Pull request 2, after the first is merged: tables, clock, ids and traits; then the needs with one owner; then the needs with several owners; then `Late<T>`; the numbers of the guard shrink with each commit.
5. Pull request 3: `WorldReload`, the branch that never runs with its sinks, nested types.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. The text of the scripted run is equal before and after every commit (prompt 159). WorldCompositionTests, WorldPortTests, ServerTickAllocationTests, ConfigHotReloadDomainsTests and SaveAtomicityTests hold.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: WorldDirectory*.cs, World/FastTravel/** and the new files of prompt 170 (WorldSessions, WorldTransfers, IWorldJourneys, RiftOfferService, TowerEntryService, ArenaReturn, GuildWarMoves). Also server/Carbon.Handlers/**, server/Carbon.Host/Networking/** and contracts/**. In tests/desktop only the construction of a world changes.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
