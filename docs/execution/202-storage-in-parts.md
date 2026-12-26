# 202 — Chests and furnaces: slot rules in the engine, one owner per state

> **Type:** refactor
> **Scope:** engine, server, desktop
> **Depends on:** Pull request 1: 157, 192, 193. It touches no wiring and lands before the second pull request of 164 starts, or after 168. Pull request 2: 166 and 176. Pull requests 3 and 4: bag-told-by-one-class, and through it 165, 168 and 171.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `engine/Carbon.Items/**`
> - `engine/Carbon.Economy/Vault/**`
> - `engine/Carbon.Maps/**`
> - `server/Carbon.Application/World/Storage/**`
> - `server/Carbon.Application/World/Smelting/**`
> - `server/Carbon.Application/World/Farming/FarmPlotBook.cs`
> - `server/Carbon.Application/World/Persistence/HeldCharacterSettlement.cs`
> - `server/Carbon.Application/World/Rift/**`
> - `server/Carbon.Application/Social/GuildVaultCommands.cs`
> - `server/Carbon.Application/World/WorldComposition.cs`
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Hud/Storage/**`
> - `desktop/Carbon.Desktop/Gameplay/**`
> - `desktop/Carbon.Desktop.Rendering/Feedback/CombatFeedbackTracker.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Farming/FarmPlotStore.cs`
> - `tests/**`

## Context

How much of a stack fits into a slot is one rule, and it is written about ten times: in `PlayerInventoryLayout`, `InventoryDraft`, `InventoryContainer` (twice), `GuildVaultRules.Place` and `PutInBag`, `ChestService.PutIntoSlot`, `PutAuto` and `TakeInto`, `FurnaceService.PutFrom` and `TakeInto`. The client asks 'does one more fit' in four more copies: `LootRoom.Fits`, `ChestBulkTransfer.HasRoom`, `InventorySession.FindOpenOrMergeSlot`, `FurnaceInteraction.TakeRefusal`. When a copy differs, the window offers a move that the server refuses. `server/Carbon.Application/World/Storage/ChestService.cs` (1,010 lines) finds the two halves of a chest, checks who may open it, knows who has it open, keeps its content, fills village chests, runs the quick stack and answers the requests. `World/Smelting/FurnaceService.cs` (665 lines) does the same for a furnace and also keeps the list of furnaces that burn. No single class owns the writing of a `ChestState`. Packing a tile into one number is written about ten times (`SiteCache.Key`, `Chunk2D.PackKey`, `NearbyChests.Pack`, `ChestService`, `FurnaceService`, `FarmPlotBook.Key`, `FarmPlotStore.Key`, `ChestSession.Pack`, `FurnaceSession.Pack`, `CombatFeedbackTracker.PackTileKey`).

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Every pull request named below is the work of one session on one branch. The first message of your session names your part; the other parts are out of scope for you, and so are their paths. The coordinator starts the next part when the one before is merged. Without a named part do the first one that is not on master yet.
- Four pull requests in a row: (1) the slot rules in the engine and their callers on the server, (2) their callers in the client, (3) chests, (4) furnaces.
- Tables come first, written with the old code. For every copy named in the context the same cases: empty slot, same item, other item, full stack, item that does not stack, unknown item, quantity zero and too large. A copy that answers differently and is not covered by a decision below stays as it is, and the pull request names it.
- `StackTransfer` in `engine/Carbon.Items/Containers` says how much of a stack a slot takes, and moves it. `PutInBag` of `GuildVaultRules` moves there; auction, mail, rift rewards, `HeldCharacterSettlement` and the guild vault call it.
- `ChestSlotRules` in `engine/Carbon.Items/Storage` treats both halves of a chest as one row of slots and turns a `StoredItemSlot` into an `ItemSlot` and back. `FurnaceSlotRules` in `engine/Carbon.Items/Smelting` works on a `FurnaceState` by reference and answers with `FurnaceSlotCheck` (Ok, NotSmeltable, NotFuel, OutputOnly, OtherItem, Full, BagFull).
- Differences that stay. A chest moves one unit of an item that does not stack, the guild vault moves the whole quantity. A chest answers Conflict when the named bag slot holds something else, `PutInBag` then looks for another slot. An unknown item stacks up to 99.
- `TileKey` in `engine/Carbon.Maps` packs and unpacks a tile and replaces the ten copies. The packed number stays the same, because commands carry it.
- The client calls the same rules and keeps only the text for each answer: `LootRoom.Fits`, `ChestBulkTransfer.HasRoom`, `InventorySession.FindOpenOrMergeSlot`, `FurnaceInteraction.TakeRefusal` and `PutRefusal`.
- Chests in `World/Storage`. `ChestHalvesReader` finds the two halves. `ChestAccess` says who may open. `ChestWindows` knows who has a chest open. `ChestContents` is the only class that writes a `ChestState`. `VillageChestStock` fills the chests of villages. `ChestService` runs the requests. Calls go one way: `ChestService`, `NearbyChests`, `ChestContents`, `ChestWindows`, `ChestAccess`, `ChestHalvesReader`; a class calls only those after it in this list.
- Furnaces in `World/Smelting`. `BurningFurnaces` is the only class that writes a `FurnaceState` and keeps the list of furnaces that burn. `FurnaceWindows` knows who has one open. `FurnaceService` runs the requests. The two window classes get no common base, because they may change apart.
- Order that stays. Every 30 ticks, chests that are gone are swept before the viewers. Bag slots are sent before the chest. Each viewer gets one copy of the chest. A furnace move writes the store, the burning flag, the light, the bag slots, the save mark, the viewer and the status, in this order. The furnace tick walks the list backwards and swaps with the last.
- Optional constructor arguments and `IChestAccess` go. The rules that prompt 192 adds for viewers who lose their right stand in `ChestWindows` and `FurnaceWindows`. Nothing is allocated on the tick.

## Tasks

1. Write the tables of the second decision on the old code, for server and client copies in one test class per rule.
2. Pull request 1: `StackTransfer`, `ChestSlotRules`, `FurnaceSlotRules`, `TileKey` and the callers on the server and in the engine.
3. Pull request 2: the callers in the client.
4. Pull request 3: the six classes for chests. Write first a test for the order of messages with two viewers, one of them out of reach.
5. Pull request 4: the three classes for furnaces. Write first a test for the order of the seven steps of a furnace move.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `ChestServiceTests`, `NearbyStorageTests`, `CryptChestRefillTests`, `VillageChestLootTests`, `ChestPairingTests`, `ChestBulkTransferTests`, `ChestWindowTests`, `GuildVaultTests`, `GuildVaultRulesTests`, `GuildVaultClientTests`, `InventoryOrganisationTests`, `FurnaceWorldTests`, `FurnaceSmelterTests`, `FurnaceRefusalTests`, `ServerTickAllocationTests`, and the text of the scripted run. Written first: the tables of task 1 and the two tests of order.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: The stored form of a chest and a furnace, packets, loot weights of village chests, `BuildingService`, `StructureAccess`.
- Beside this prompt may run: Pull request 1 beside progression-rules-one-home or weights-and-enchant-parts, one-store-per-feature, structure-bakers, menu-flow-in-parts, cavern-pocket-parts. Pull requests 3 and 4 beside actions-in-parts, bounty-and-boss-in-parts and arenas-in-parts.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
