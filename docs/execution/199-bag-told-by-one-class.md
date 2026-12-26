# 199 — What changed in a bag and a purse is told by one class, on the tick

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 165, 168, 171 (its last pull request), 191, 192, 193. It cannot run before 164, because it changes the constructors of services that 164 and 165 put together.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `engine/Carbon.Items/Catalog/ItemRules.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Items.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/WorldChangesWhileAwayLiveTests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/**`

## Context

When a bag or a purse changes, the player must be told. That code stands in 33 places of 27 server files (`SlotChanges.Add`), the wallet message is built in 21 files (`new OutboundWalletSync`), and the loop over `CollectModifiedSlots` stands 18 times in 14 files. Services that pay a reward each write their own 'does it fit, else what': tower, quest and farming refuse, the boss, bounties and fishing drop it on the ground, the rift sends a letter. In fourteen places the code also chooses between two ways to send: put it into the messages of the tick, or copy it out and send it at once after the lock (`if (_clock.IsDrainingCommands)`, `PostLockBuffer`). The second way never runs in the game. `WorldCommandExecutor` runs every command while the tick drains the queue, so the value is always true. Only tests that call a `Try...` method directly reach the other branch, so they prove a path that no player meets. An item that is new, with full durability, is built by hand in about 20 places. 'Is this connection a living player with a place in the world' is written about 20 times, and 'does the player stand beside the person' seven times.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Every pull request named below is the work of one session on one branch. The first message of your session names your part; the other parts are out of scope for you, and so are their paths. The coordinator starts the next part when the one before is merged. Without a named part do the first one that is not on master yet.
- Pull request 1 (the branch that never runs) moved into the third pull request of prompt 164. Check that it is done, else start with it. Four pull requests in a row: (1) the branch that never runs goes, (2) `BagReplicator`, (3) `RewardDelivery` and `ItemRules.FreshStack`, (4) `LivingPlayers` and `NpcReach.TryGetPerson`.
- Pull request 1 deletes the second way to send: `IWorldClock.IsDrainingCommands`, `_isTickDraining`, `PostLockBuffer` with `PostLockBufferTests`, the branches in the fourteen places (enchanting, creative twice, sockets, wallet, prop harvest, player updates, lucky wheel, building, inventory three times, forge, and one in the world itself), `AreaOfInterest.SnapshotTileViewers`, `SnapshotNearby` and `SnapshotEveryone`, `PlayerUpdateReplicator.SnapshotCooldowns`. The services lose the sink they no longer call. Where prompt 164 has done a part of this, only the rest is left.
- Tests run a command through the queue, as the tick does, with the helper `WorldActions` of prompt 168. `LuckyWheelService.TrySpinLuckyWheel` and the test that pins only the dead branch (`TryRepairItem_NonTickCall_DispatchesWalletSyncImmediatelyWithoutPendingSplitBrain`) go.
- `BagReplicator` in `World/Replication` takes only the buffer of the tick. `Stage(player, before)` compares the bag with the copy taken before and writes one message per changed slot. `StageSlot(player, slot)` and `StageWallet(player)` do what their names say. A guard in the architecture tests says that no other class makes an `OutboundSlotChange` or an `OutboundWalletSync`.
- The order of messages stays as each caller has it today: tower, boss and quest send slots and then the wallet, the bounty sends the wallet first. All items of one payment are given first and then told in one call.
- `RewardDelivery` in `World/Players` has `CanTakeAll`, `TryGiveAll`, `GiveWhatFits` and `TryPay`. It stands on the small type of prompt 191 that knows the wallet and its notice. What happens with the rest stays a rule of the feature: tower, quest and farming refuse, boss, bounty and fishing drop it, the rift sends a letter, the war horn is owed.
- `ItemRules.FreshStack(itemId, quantity)` in the engine makes a new stack with full durability and replaces about 20 copies.
- `LivingPlayers.TryGet(connectionId, out player, out position)` in `World/Players` finds a player who is known, alive and has a place. `NpcReach.TryGetPerson` and `NpcReach.IsBeside` use the table of distances of prompt 193. Every service keeps its own error and its order: the lucky wheel answers NotFound when the person has no body, the others Invalid.
- Leave these lookups alone, because their rule differs: `MailWorldService` (the dead may read mail), `TileReach.TryResolveAlivePlayer` (no place means out of reach), two places in `CreativeModeService`, the drop in `InventoryCommandService`, the drain in `BuildingService`, and the progression commands.
- Marking a character as changed stays with the caller, because it differs: farming and fishing mark it only when a slot changed, chests and furnaces always.
- Nothing is allocated on the tick. `InventoryDraft` is a ref struct and stays inside one method; the copy of the bag stays on the stack.

## Tasks

1. On the old code write one table per service that pays or takes something: full bag, one free place, locked bag, wallet at its cap; with the items, the gold, the order of the messages and the save mark. Save the text of the scripted run.
2. Pull request 1: change the tests to the queue, then delete the branch and everything that only it used.
3. Pull request 2: `BagReplicator` with its own tests, then all callers, then the guard.
4. Pull request 3: `ItemRules.FreshStack` and `RewardDelivery`, one feature per commit.
5. Pull request 4: `LivingPlayers` and `NpcReach.TryGetPerson`, with one table test per service for a player who is unknown, dead, without a place or too far away.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: the text of the scripted run of prompt 159, `TowerWorldTests` (Claim), `WorldBossWorldTests` (Reward), `BountyPayoutTests`, `BountyJourneyTests`, `RiftWorldTests` (Clear), `DefenceWorldTests` (OwedHorn), `LuckyWheelWorldTests`, `TraderWorldTests`, `PlayerTradeWorldTests`, `ChestServiceTests`, `FurnaceWorldTests`, `FarmingWorldTests`, `QuestRuleTests`, `KillRewardAllocationTests`, `SaveAtomicityTests`, `ServerTickAllocationTests`. Written first: the tables of task 1.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Rules about how much is paid, caps and daily limits (prompt 191), packets, `Carbon.Handlers`, stores.
- Beside this prompt may run: No other prompt that edits `server/Carbon.Application/World`. The prompts for the engine, social, persistence and the client may run: one-store-per-feature, guild-one-writer, grid-and-collision (pull request 1), account-doors, menu-flow-in-parts, structure-bakers, cavern-pocket-parts, 172, 175 to 178.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
