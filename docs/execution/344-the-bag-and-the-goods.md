# 344 — The bag and the goods

> **Type:** refactor, with one fault repaired (a request that comes while the world closes is never answered)
> **Scope:** server, engine
> **Depends on:** 328 part 3 (the mail in parts, one class for a commit whose answer is lost) and 343 pull request 3 (it edits `World/Persistence` first) for pull request 1; 327 pull request 1 (where thrown loot lies) for 2 and 3; 331 pull request 2 (how the economy is loaded, the income of a hunter), 336 part 1 (the tick rate of `EconomyService`) and 342 (its `KillLoot`, `WornPieceDrop` and `DeathGold` take what they need from `EconomyService`) for 3
> **ADR:** ADR-182 "Goods change hands in one way" (written here, Accepted by delegation of the owner); it builds on ADR-085 D5, ADR-086 D7 and ADR-110 D6, whose rules stay
> **Declared paths, pull request 1 (goods that leave the world and come back):**
> - `engine/Carbon.Economy/Handover/**` (new), `engine/Carbon.Economy/Vault/GuildVaultSite.cs`
> - `server/Carbon.Application/World/{Auction,Mail}/**`, `server/Carbon.Application/World/Storage/GuildVaultWorldService.cs` and new files beside it, `server/Carbon.Application/World/PreparedSteps.cs`
> - `server/Carbon.Application/World/Persistence/{HeldCharacterSettlement,HeldCharacterSettlement.Mail,HeldCommitQueue}.cs` and new files beside them
> - `server/Carbon.Abstractions/World/{IPreparedStepWorld,IPreparedTicket}.cs` and one new file beside them, `server/Carbon.Abstractions/{Auction/AuctionTicket,Mail/MailTicket,Social/GuildVaultTicket}.cs`, `server/Carbon.Abstractions/Carbon.Abstractions.csproj` (the reference to `Carbon.Economy`, D3)
> - `docs/adr/ADR-182-*.md`, `docs/adr/{ADR-085,ADR-086,ADR-110}-*.md` (one dated line each)
> - Caller edits only: `server/Carbon.Application/{Auction,Mail,Social/Vault}/**`, `server/Carbon.Application/World/{War/WarReadiness,Storage/ChestAccess,Players/PlayerRegistration}.cs`, `desktop/Carbon.Desktop.Hud/Storage/GuildVaultChest.cs`
>
> **Declared paths, pull request 2 (what a player does with the bag):**
> - `server/Carbon.Application/World/{Inventory,Enchanting,Sockets}/**`, `server/Carbon.Application/World/Commerce/PlayerWalletService.cs`, `server/Carbon.Application/World/Actions/HandSlot.cs`
> - `engine/Carbon.Items/Catalog/InventorySlotRules.cs`
> - Caller edits only: `server/Carbon.Application/World/Players/{PlayerRecovery,PlayerEntryService}.cs`, `server/Carbon.Application/World/Progression/CharacterProgressionService.cs`, `server/Carbon.Application/World/Loot/**` (one method, D9)
>
> **Declared paths, pull request 3 (loot, and who holds which table):**
> - `server/Carbon.Application/World/Commerce/EconomyService.cs` and new files beside it, `server/Carbon.Application/World/Hosting/WorldTables.cs`
> - Caller edits only: the files under `server/Carbon.Application/World/**` that read `WorldTables.Economy` or take a `GameEconomy`
>
> **All:** `server/Carbon.Application/World/Hosting/**` and `server/Carbon.Application/World/AuthoritativeWorld.cs` (where the parts are made, ticked and closed), `server/Carbon.Host/Composition/WorldPorts.cs`, `tests/server/Carbon.Host.Tests/**`, `tests/engine/{Carbon.Economy.Tests,Carbon.Items.Tests}/**`, `tests/desktop/Carbon.Desktop.Tests/Live/**`, `tests/architecture/Carbon.Architecture.Tests/**`, `docs/gameplay/economy.md`

## Context

**Three steps, one rule.** `AuctionWorldService` (312 lines, 10 constructor parameters), `MailWorldService` (313, 11) and `GuildVaultWorldService` (288, 13) each take goods out of the live bag, hold the character's saves, build the record that the commit writes, wait for a store, and then give or give back. Eight requests go this way: list, buy and collect; send and claim; deposit, withdraw and donate. Taken apart, each is only *what leaves* (stacks from named slots, gold with its reasons) and *what comes* (stacks to a slot or anywhere, gold with its reason). The commit went through: what comes is given. It did not: what left goes back. Yet the services say it each in its own words:

- `PrepareAsync` with its "save first and ask again, twice at most" stands three times word for word but for the names of the kinds.
- "The bag is locked, or a save is owed", then "an exchange is saved first", stands three times.
- "Hold, build the record, keep room for the gold, tell the slots, tell the purse, mark" stands in six places, each with a slightly different order. `CompleteLocked` works out three times, from the kind, what goes back.
- "Does it all fit" copies the bag into a new `InventoryContainer` in three places. `RewardDelivery.CanTakeAll` answers the same for stacks without a named slot.
- The three tickets carry the same seven members (`CharacterId`, `Character`, `PriorWrites`, `SaveFirst`, `Moved`, `Origin`, and `Held` in two of them).

`HeldCharacterSettlement` (214 and 44 lines in two files, 14 parameters) is the shared part, and four things: what must be saved before a hold, the record as it will be, the room kept in a purse, and the delivery to a character who is here or gone, which the recall home uses without any hold. Its second file is the same for several stacks. `WarReadiness` asks `guildVault.IsBusy` and then `holds.IsHeld`: one question, asked twice. The vault service also reads the map to find its chest, and the client's `GuildVaultChest` reads it again.

**A request that nobody answers.** `HeldCommitQueue.CloseLocked` fails what waits and drains. A `PrepareAsync` that comes after it goes into a queue nobody drains any more, and `CompleteAsync` that saw `_closed` as false and enqueues after the last drain waits for ever. No goods are lost, for the database holds the truth, but the request never ends.

**A step that breaks in the middle.** An exception between taking the goods and the answer (`HoldAsync`, `BuildRecord`) ends as `StorageFailed` without a completion: the goods are gone from the live bag, and once the hold is taken that character is not saved any more. No way to it is known; nothing guards it either.

**The bag.** `InventoryCommandService` (312 lines, 18 parameters) is the hotbar, the craft, five slot commands, the look into the bag and the wish to pick something up. `InventoryService` (372, 10) is the craft again, the slot commands again, four works at a forge with the counters of their rolls, the drop, and the tier of a tool. Two of its parameters, `simulation` and `markInventoryDirty`, are stored and never read. One slot command is named three times on its way: `WorldCommandKind`, a `Try…` method, `InventorySlotCommandKind`.

`WorldCommandExecutor` already has a table from kind to `IWorldCommandHandler`. Behind it `InventoryRequests.Run` and `ForgeRequests.Run` choose a second time, with a chain of conditions. Enhance, enchant, socket and repair stand in four classes (12, 9, 9 and 8 parameters) with one frame around each: who asks and where, a copy of the bag, the work, nothing on a refusal, then stats, mark, slots, stats sent, purse. `EnchantingService` also mends worn gear once a minute, and `PlayerWalletService.TryGetWalletBalances` is called by tests alone. The tier of the held tool is found in `InventoryService.ResolveHarvestTier`, called at five places in `HandSlot`, `InventoryCommandService` and `PlayerEntryService`, and again in `CharacterProgressionService.RecomputeDerivedStats`.

**The economy.** `GameEconomy` holds about twenty tables, as it should: it is what one load gives and one reload swaps (ADR-014), and 331 repairs how it is made. But 41 files of `World` reach through `_tables.Economy?.` for one table, and seven signatures take or carry all of it: `TraderAtCounter` for prices, traders and the vendor, the share of a world boss for prices and the time loot lies. `WorldTables` already names four settings (`GroundLoot`, `AuctionTerms`, `MailTerms`, `Guild`). `EconomyService` (237 lines) is the loot of a kill, the reward of a won defence and the gold of the dead. Its map from eight archetypes to a loot table is a leftover: the judge of `monsters.json` demands a `lootTableId` of every monster.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Names may change where the code has a better word; duties may not.

**Pull request 1**

- **D1, a handover is one thing, and a rule of the engine.** `engine/Carbon.Economy/Handover` says what leaves and what comes, and from a bag and a purse: whether it can be (named slots still hold what was seen, enough gold, room in bag and purse), what is taken, what the bag and purse of the saved record are, and what is given for each of the two endings. It knows no auction, letter or guild. `StackTransfer` stays the only one that places a stack. The two reasons of a letter (postage, gold) and its counterparty stay in the ledger as today.
- **D2, one way through the world.** One class runs prepare, "save first" and completion for all three kinds of ticket and is the only `IPreparedStepWorld` of a world. A feature gives it its kind of command and its checks, which end in a refusal of its own or in a handover. The two never differ in how they hold, record, tell or give back. A completion looks at the handover and not at the kind of request. The order of each feature's refusals and of its messages stays.
- **D3, a ticket carries one held step**, not seven members of its own: whose it is, the record, the writes to wait for, and the handover. No step, nothing held. What the store or the log needs (the item listed, the vault slots that changed) is read from there or stays with the feature. For this `Carbon.Abstractions` references `Carbon.Economy`, as the server may (ADR-182 says it); nothing in the engine points back.
- **D4, the settlement in parts**: whether a character may be held now and what must be saved first; the room kept in a purse, also for the one who comes back; the delivery to somebody here or gone; the hold with its record. `HeldCharacterSettlement` goes, and its line in `s_splitTypes` too. The recall home takes the delivery alone.
- **D5, nothing is left half done.** Whatever throws after the first change gives the goods back and releases the hold before the exception goes on. A step that is asked for after the queue closed is refused; a completion that comes after the last drain ends at once, without touching the live character. Closing and entering cannot pass each other.
- **D6, the vault's chest is a place.** `GuildVaultSite` reads the map and says which tile it is, once; `ChestAccess`, the client's chest and the live tests ask there. `IsBusy` goes, for `CharacterSaveHolds` answers it for the war and the duel.

**Pull request 2**

- **D7, one class per work, and the table of the executor is the only one.** The kinds of `InventoryRequests` and `ForgeRequests` get handlers that name them and run them: the choice in the hotbar; move, split, sort and destroy as one; the drop; the craft; enhance; enchant; socket; repair. The two `…Requests` keep the submits. `InventorySlotCommand`, its kind and the `Try…` layer go, and so do both `…Service` classes of `Inventory`. The check that a slot still holds the item the client saw (ADR-020 D2) is one method of `InventorySlotRules`.
- **D8, what follows a work stands once**: stats, mark, changed slots, stats sent, purse, and the look where the item is held or worn. A work gives what it did and the gold it cost. A refused work tells and marks nothing. What is told more (the news of a great success, the gem that came out, deeds, experience) belongs to its work.
- **D9, smaller duties find a home.** Gear that mends itself is a class of its own. The tier of the held tool is found in `RecomputeDerivedStats` alone, if the recorded run agrees. The wish to pick up goes to the pickups in `World/Loot` (one method, a caller edit). `TryGetWalletBalances` goes; tests read a purse through their probe.
- **D10, rolls stay rolls.** Each work keeps its own counter and its draw from the secret entropy (ADR-026); `GameplayEntropyGuardTests` names the new classes instead of the old ones; it lists `EconomyService` too, for D12.

**Pull request 3**

- **D11, a table is asked for by its name.** `WorldTables` takes the loaded economy apart when it is made and when it is swapped, all at once, and hands out loot, traders, prices, fishing, treasure, tower, rift, world boss, seasons, festivals, the odds of the wheel and the settings by name. It no longer shows the economy. Whoever takes a `GameEconomy` in a signature takes the tables it reads. Beyond that, only what loads or reloads (`WorldCatalogSnapshot`, `WorldReload`, the dependencies and the first composition) names the type. A service still asks when it uses a table and keeps no copy. A world without an economy answers as today.
- **D12, `EconomyService` goes**: the loot of a kill with its bonus rolls and the worn piece, the reward of a defence, and the gold of the dead are a class each. Those that 342 made (`KillLoot`, `WornPieceDrop`, `DeathGold`) take their part in; no second class beside them. The map of eight archetypes goes; if some actor without a definition still pays by it, name that actor in the pull request and give it its table where it is made.

**All**

- **D13, nothing a player sees or a store holds changes**: packets, their order in a tick, answers, draws, ledger lines, rows. D5 alone answers where there was silence.

## Tasks

1. Pull request 1, first on the old code. `CARBON_TRANSCRIPT_OUT` writes the transcript of `WorldMessageStreamTests`; its `MarketScene` plays all eight requests, but hardly one that is refused and none whose commit fails. Add a scene of refusals and failures: each request × full bag, purse too full or too small, slot changed, away from the place, a trade or duel running, the store fails, its answer is lost, the player leaves before the commit ends (committed and not), comes back while it is held, the world closes before and after the commit. After each step stand the packets, the bag, the purse, the ground, the ledger and the rows. Keep the transcript.
2. Beside it a sum that no step may change: units of each item and gold in bags, purses, on the ground, in listings, claims, letters and vault, plus fees, tax, postage and donations. It is asked after every step of task 1, once more after a restart from the database alone, and for 500 handovers drawn from a fixed seed. `GuildVaultTests`, `AuctionTests`, `MailTests`, `AuctionBusyBagTests` and `SaveAtomicityTests` hold single cases already; do not write them again.
3. Red on the old code: the two requests of a closing world, and a harvest save that throws after a stack was taken.
4. D1 with table tests in the engine (each side empty, one stack, many, gold × fits, does not fit × both endings), then D2 to D4 with one feature per commit (mail, auction, vault), each deleting the old code, then D5 and D6. ADR-182 with the first.
5. Pull request 2, first on the old code: what the transcript lacks of the bag. Each kind of command as success, as each refusal, by a dead player, in an arena and in a trade; a craft paid partly from chests, one that stops half way for want of room, a crafted tool that lands in the held slot; an item that breaks in the hand at the forge. Then D8, then D7 work by work, then D9 and D10.
6. Pull request 3, first on the old code: 1,000 kills of a fixed key with and without party, level gap and bonus rolls, 100 defence rewards and 100 deaths, written down as stacks, piles, claims and places. Then D11, then D12.
7. `TickTimingReport` and the allocation tests before and after, on one machine in one session.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, and finished prompts lie in `docs/archive/execution/`.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- At most seven constructor parameters, and no bag of dependencies to get below it. No new `Late<T>`; the counts of ADR-130 only shrink.
- The world's lock is held where it is held today; a method that expects it ends in `Locked` or says so. No store is called under it.
- The record that a commit writes never holds less than the truth: a stack that comes in is in the record first and in the live bag after the commit; a stack that leaves is out of both.
- Older saves of the character, harvests and exchanges included, are finished before the commit, in today's order.
- No allocation on the tick in steady state; a request of the bag allocates no more than today.
- Neighbours: 335 gives the mailbox, the vault and the forge its common rule of reach, and 336 part 2 changes `World/Persistence` and the tickets' neighbours. 343 pull request 3 changes how a save soon is asked for and who takes a turn (`FlushTurns`); it leaves the settlement and the three steps to this prompt. Where one has landed, start from it; where not, change only your lines.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Each pull request answers for its own decisions.

- [ ] No type that was split, and none it was split into, has more than 250 lines or more than seven constructor parameters.
- [ ] The recorded runs did not change, and the pull request names the commit they were recorded on. For 1 the only allowed difference is the answer of D5.
- [ ] 1: the sum of task 2 holds after every step, after the restart and for all 500 handovers; the three tests of task 3 are green.
- [ ] 1: `git grep -nwE "HeldCharacterSettlement|AuctionWorldService|MailWorldService|GuildVaultWorldService" -- '*.cs'` finds nothing, and "save first" is waited for in one place.
- [ ] 2: `git grep -nwE "InventoryCommandService|InventoryService|ForgeEnhancementService|InventorySlotCommandKind|PlayerWalletService" -- '*.cs'` finds nothing, and `InventoryRequests` and `ForgeRequests` have no `Run`.
- [ ] 3: `git grep -nE "ables\.Economy" -- server/Carbon.Application` finds nothing, and `git grep -lw GameEconomy -- server/Carbon.Application` finds only the files D11 names.
- [ ] No time of task 7 is worse by more than the spread of the old runs, and bytes are equal or lower.
- [ ] The pull request shows types and lines before and after, and what was not run. No existing assertion got weaker.

## Verification

```bash
CARBON_TRANSCRIPT_OUT=/tmp/after.txt dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~WorldMessageStreamTests"
CARBON_TICK_TIMING=1 dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~TickTimingReport"
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/stale_doc_refs.py --instructions
tools/ci/verify.sh --merge-master
```

## Out of scope

- The trade between two players, traders, chests, the wheel and the other givers of rewards beyond a caller edit; `AuctionService`, the mail and the vault on the far side of the step beyond what D3 asks; other prices, odds, limits or places; `GameEconomy` and how it is loaded (331); giving every test world an economy so that a world without one can go. Faults you find: list them in the pull request, do not repair them.
