# 386 — A server in its parts

> **Type:** `refactor`
> **Scope:** a server in its parts
> **Depends on:** nothing
> **Declared paths:** `engine/`, `server/`, `tests/`, `tools/balance-sim/`

## Context

The owner asks for clean code held to DDD, SOLID and one responsibility per class. The places below were read at master f1ee48c04; check each again, for the tree moves.

## Decisions

- **D0, behaviour stays.** No player sees a difference, no number, packet, save or key changes. The tests that hold the behaviour stay as they are and are green before and after; where none does, write one first.
- Rules live in `engine/`, a class has at most seven constructor parameters, a partial file is no split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.

### D1, 47 server/engine classes take more than 7 constructor parameters

- **Seen:** Script count over server/ and engine/ (records excluded): 47 classes over 7, 21 with 10 or more. Top ones: PendingCommandDrain 17 (server/Carbon.Application/World/Hosting/PendingCommandDrain.cs), WorldStoreHydration 14, SocialParts 14, OutpostFall 13 (World/Outposts/OutpostFall.cs), CavernPocketPlan 13. tests/architecture/Carbon.Architecture.Tests/EngineDesignTests.cs has no such test.
- **Why:** The owner's limit is at most 7. Without a ratchet, new classes keep going over while others are being fixed.
- **Do:** Add one architecture test that fails for a non-record class in server/ or engine/ with more than 7 constructor parameters, with an allowlist of today's names that may only shrink. Then split by the groups each class already holds. For example, OutpostFall (13) has Bring doing three things: ruin and save the place, pay the fighters, tell nearby players. Move the last two into OutpostFreedNews(players, simulation, deeds, notices, settings, tileSize). Scan source or reflection, whichever the other guards use. The count above is a script's; the test decides.

### D2, CharacterProgressionService does five jobs and keeps a dead skill-point path

- **Seen:** server/Carbon.Application/World/Progression/CharacterProgressionService.cs (335 non-empty lines, 8 ctor params). RecomputeDerivedStats :111-122, TryAllocateSkill :213 (always returns Forbidden), skill-training forwarders from :222, ResolveIncomingDamage :302, ResolveMonsterDamageKind :329. About 40 server classes take this type. The desktop sends only PointAllocationKind.Attribute (desktop/Carbon.Desktop.Hud/Windows/CharacterTab.cs).
- **Why:** Combat classes depend on a type that also does allocation and training, so every change to any of the five touches a hub. Skill allocation is a wire value that can only be refused.
- **Do:** Split into: DerivedStats (RecomputeDerivedStats, TakeIntoHand, Reconfigure, config holder); IncomingDamage (ResolveIncomingDamage, ResolveMonsterDamageKind, the caster set, entropy); AttributeAllocation (TryAllocateAttribute, TryResetAttributes, ClearAttributes, ApplyAllocationChange); TryEquipSkill moves beside SkillTrainingService, whose callers use it directly, so the six forwarders go. Delete the server path behind TryAllocateSkill; the wire value PointAllocationKind.Skill stays and is refused in one place, for a wire change is not part of this prompt. Tests: CharacterProgressionServiceTests, CharacterPointAllocationWorldTests, AuthoritativeWorldMultiplayerTests, GameplayCommandSenderTests:81, MonsterBlowKindAgreementTests. Update the names in GameplayEntropyGuardTests:54,69.

### D3, Which monsters a bounty rank may name is written twice, once in server/ and again in the balance tool

- **Seen:** server/Carbon.Application/Bounties/BountyBoardPolicy.cs (FromCatalogs) with MythrilLevel=35 at :21, plus BountyRankLevels.cs; tools/balance-sim/Carbon.BalanceSim/BountyRewardModel.cs repeats the level bands 6/12/6-20/12-30/18/24 and const Level = 35 ('mirrors BountyBoardPolicy'). The private ctor at :51 takes 12 parameters.
- **Why:** A game rule outside engine/, copied by hand and held together only by a mirror test. The policy class both stores the pools and derives them from the catalogs.
- **Do:** Add engine/Carbon.Creatures/Bounties/BountyPools: From(MonsterCatalog, SpawningConfig) returns one ImmutableArray<ushort> per BountyTier plus the cavern set, and it holds the rank bands, the Mythril level and the surface-lair test. BountyBoardPolicy becomes (BountyPools pools, ushort luckyTicketItemId), with the 11 array properties and 12-arg ctor gone. BountyRewardModel.Pool calls BountyPools and its Mythril method is deleted. No new project edge to Economy is needed (Creatures already sees the adventure contracts through Maps; confirm in the build). Tests: BountyRankTests, BountyPayoutTests, IncomeSourceTests. Update the class name in docs/gameplay/economy.md:86 and docs/balance/README.md:104.

### D4, PendingCommandDrain names 16 services one by one to shut them down

- **Seen:** server/Carbon.Application/World/Hosting/PendingCommandDrain.cs ctor parameters; FailAll calls FailPendingCommands, FailPending, FailPendingRequests, FailPendingTowerPayments and CloseLocked on each, in two locked and two unlocked phases.
- **Why:** Every new feature with a queue must edit this class, and forgetting it leaves a caller waiting at shutdown.
- **Do:** One interface with 14 or more real implementers: IClosesWithWorld { void FailPending(); void CloseLocked(); } (empty body where a phase does not apply). The drain takes (Lock gate, IClosesWithWorld[] parts) and runs all FailPending outside the lock, then all CloseLocked inside it. The array order in composition must keep prize, then duels, then linger. Check the earlier locked block for handovers before merging the phases. Tests: ShutdownSaveTests, ClosedQueueWorldTests, HandoverClosingTests.

### D5, Test-only and tool-only classes ship inside engine/

- **Seen:** Reference scan: engine/Carbon.Economy/Simulation/EconomySimulator.cs (241 lines, plus EconomyHourReport) is used only by EconomyBalanceSimulatorTests (GameplayEntropyGuardTests:44 names it). engine/Carbon.Economy/Currency/CurrencyLedgerBuffer.cs and engine/Carbon.Items/Containers/FixedStackSizeProvider.cs are used only by tests. No use in server, desktop or tools.
- **Why:** A balance simulation and two test doubles are compiled into server and client, and read as game code.
- **Do:** Move EconomySimulator and EconomyHourReport to tools/balance-sim, and its test to tests/tools/Carbon.BalanceSim.Tests. Move CurrencyLedgerBuffer and FixedStackSizeProvider to tests/shared. Keep ICurrencyLedger (Wallet and BandLedger use it). Update the guard entry. EconomySimulatorTests elsewhere that use the buffer (WalletTests, GoodsHandoverTests, MailTests) only change a using.

### D6, CachedRememberTokenStore mixes the store decorator with a per-account token index

- **Seen:** server/Carbon.Infrastructure/Persistence/Caching/CachedRememberTokenStore.cs (311 non-empty lines): IRememberTokenStore methods, then bucket tracking :151, eviction callback, and account trimming :271. The loop that drops a bucket's hashes and retires it is written at :212-240 and again at :300-325.
- **Why:** Security-sensitive caching with three locks and an epoch is hard to review when the store calls and the index live together.
- **Do:** Extract RememberTokenIndex (the two dictionaries, the order queue, AccountTokens, Track, Forget(hash), ForgetAccount, Trim), with one private Retire(accountId, bucket) used by both places. The store keeps the inner calls, the epoch check and the gate. Tests: PersistenceCacheTests.

### D7, WorldStoreHydration loads five unrelated things with 14 parameters

- **Seen:** server/Carbon.Application/World/Persistence/WorldStoreHydration.cs trader sales, farm plots, chunk deltas, raid recovery, furnaces, chests and doorways, all in one InitializeAsync.
- **Why:** Each new persisted feature widens this constructor and method.
- **Do:** Keep it as the order of steps. Move the chunk-delta loop (deserialize, skip other generators, apply, plus furnaces, chests and doorways rebuilt from it) into ChunkDeltaImport(worldId, chunkWorld, clock, furnaceRebuild, chestContents, doorways, logger). WorldStoreHydration then takes the store, gate, traderSales, fields, the import, population and raidRecovery: 7 or fewer once worldId moves into the parts. Read the whole method first. Tests: the host restart and persistence tests (KeptClockTests and the InitializeFromStoreAsync users).

### D8, The least damage a monster does to a building is declared twice

- **Seen:** server/Carbon.Application/World/Defence/RaidSiege.cs and server/Carbon.Application/World/Construction/SiegeBreaking.cs both declare LeastDamage = 10f and apply MathF.Max(LeastDamage, attackDamage). The engine already has SiegeRules (engine/Carbon.Maps/Building/Defence/SiegeRules.cs).
- **Why:** Tuning siege damage in one place leaves the other behind.
- **Do:** Add SiegeRules.StructureDamage(float attackDamage) => MathF.Max(10f, attackDamage), call it from both, and delete both constants. Tests: RaidRulesTests and the raid world tests.

The first item is the guard and at most three of the longest lists, those the other items touch; the rest stays on the list, which may only shrink.

## Definition of done

- [ ] Each part is its own commit, and the build is green after each.
- [ ] No new allocation on the tick, the packet path or the frame; the allocation tests and budgets hold.
- [ ] Dead code is proven dead (references, reflection, generators, tests, tools, resources) before it goes.
- [ ] The guards of `tests/Carbon.Architecture.Tests.slnx` are green and no allowlist grows.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

The village chest tables, one shared function for the tile of a position (each a prompt of its own), new rules, new numbers. Faults you find: list them in the pull request, do not repair them.
