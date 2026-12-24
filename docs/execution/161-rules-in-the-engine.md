# 161 — A rule is written once, in the engine, and both sides ask it

> **Type:** refactor
> **Scope:** `engine`, `server`, `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Items/Containers/InventoryDraft.cs`
> - `engine/Carbon.Items/Containers/InventoryContainer.cs`
> - `engine/Carbon.Items/Enhancement/**`
> - `engine/Carbon.Items/LuckyWheel/**`
> - `engine/Carbon.Economy/Enhancement/ForgeEnhancer.cs`
> - `engine/Carbon.Economy/Trading/PlayerTradeExchange*.cs`
> - `engine/Carbon.Progression/Achievements/**`
> - `server/Carbon.Application/World/LuckyWheel/**`
> - `server/Carbon.Application/World/PlayerTrade/**`
> - `server/Carbon.Application/Achievements/**`
> - `desktop/Carbon.Desktop.Hud/Crafting/ForgeAnvilModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnchantingPanel.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/SocketPanel.cs`
> - `desktop/Carbon.Desktop.Hud/LuckyWheel/**`
> - `desktop/Carbon.Desktop.Networking/Crafting/AnvilSession.cs`
> - `tests/engine/Carbon.Items.Tests/LuckyWheelSpinCheckTests.cs`
> - `tests/engine/Carbon.Items.Tests/EnhancementStockTests.cs`
> - `tests/engine/Carbon.Economy.Tests/PlayerTradeExchangeTests.cs`
> - `tests/engine/Carbon.Economy.Tests/ForgeEnhancerTests.cs`
> - `tests/engine/Carbon.Progression.Tests/AchievementProgressTests.cs`
> - `tests/server/Carbon.Host.Tests/PlayerTrade*.cs`
> - `tests/server/Carbon.Host.Tests/Achievement*.cs`
> - `tests/server/Carbon.Host.Tests/LuckyWheel*.cs`
> - `tests/desktop/Carbon.Desktop.Tests/LuckyWheel*.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ForgeScrollAndLineTests.cs`

## Context

Three rules are written twice, once in the server and once in a window, and the copies disagree: how many tickets and free slots a spin of the wheel needs, what an anvil step needs when the protection scroll is also a material, and how an item is counted in a bag (four private counts). The swap of a player trade, the most dangerous rule of the economy, sits in a 999-line service between messages and cool-downs and can only be tested through a whole world with a hook made for the test. The progress of achievements is spread over three partial files that also load, save and send.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- One commit per rule. Before the old code goes, a table test compares the old answer with the new one, and the pull request lists the cases in which window and server disagreed.
- Lucky wheel: LuckyWheelTable.CheckSpin(bag slots, ticket cost, spins, creative) answers LuckyWheelSpinCheck (Ok, MissingTickets, BagFull). It takes the tickets out of an InventoryDraft and then counts free slots, as LuckyWheelService does today (lines 271 to 300). InventoryDraft gets a Begin from a span and FreeSlots. The wallet limits stay in the service.
- LuckyWheelModalWidget asks the same method and loses CountTickets, CountFreeBagSlots, WillFreeTicketSlot and CountSlotsFreedByRemoving. The number of tickets it shows is InventoryDraft.Count.
- Forge: ItemEnhancementPolicy.CheckStock(slots, step, protectionItemId) answers EnhancementStock (Ok, MissingMaterial, MissingProtection), with the rule of ForgeEnhancer: a protection scroll that is also a material is needed on top. ForgeEnhancer, AnvilSession and ForgeAnvilModalWidget ask it; the last two do not know that case today. AnvilSession keeps the order of its messages: material, gold, scroll. TryGetWearOnly moves from the widget into the policy.
- InventoryContainer.CountItem(ReadOnlySpan<ItemSlot>, uint) is the only count: CountItemInSpan (forge), CountInBag (sockets) and CountItem (enchanting) go. Each caller keeps the range of slots it counts today.
- Player trade: PlayerTradeExchange (engine/Carbon.Economy/Trading) swaps the offers of two sides (bag, wallet, owner id, offered lines, gold) and answers Done, OfferChanged, GoldLimit or NoSpace. The rule part of ExecuteSwap and its seven private methods (PlayerTradeService, lines 459 to 650) move there: items first, gold last, all or nothing, the same currency reasons and counterparties. The service keeps requests, the check of the pair, cool-downs, messages, the audit log and the scratch arrays.
- The hook BeforeGoldTransferForTest goes. An engine test calls the gold transfer with a wallet that cannot pay and proves that everything goes back.
- Achievements: AchievementProgress (engine/Carbon.Progression/Achievements) holds the counters, what is earned, the held title and the rules add, reach, earn and merge at load. AchievementRecordText (server/Carbon.Application/Achievements) reads and writes the stored text. AchievementLedger becomes one file again and keeps the lock, who is online, loading, saving and messages. There is no separate storage class: it would be a second writer of the same entries.
- Packets, stored text, wording and pixels stay the same. No new project, package or layer edge, and nothing is allocated when nothing is earned.
- Prompt 138 is approved and changes one call in `LuckyWheelModalWidget` (the shadow of the dialog). It lands before yours; keep its line when you merge master.

## Tasks

1. For each rule: the table test against the old code of both sides first, with the list of cases in which they disagree; then the engine type; then both callers; then the old copies go.
2. The trade: engine tests for done, offer changed, gold limit, no space and the money that comes back, before the service gives the rule away.
3. The achievements: progress, stored text, ledger.
4. Read the diff once more for a second place that still states one of these rules.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. LuckyWheelWorldTests, LuckyWheelHudTests, LuckyWheelNightGlassTests, ForgeEnhancerTests, ForgeEnhancementWorldTests, ForgeChoiceTests, ForgeScrollAndLineTests, PlayerTradeWorldTests, PlayerTradeSessionTests, AchievementLedgerTests, AchievementWorldTests, ServerAuthorityTests. Write first the four engine test classes named in the paths.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: ForgeWindow (145), PlayerInventoryLayout and CraftingModalWidget (123), BuildPaletteWidget, ItemTooltipBuilder, HudOverlayRenderer and HudUiState, LuckyWheelTableTests (121), chest loot rollers (135), EnchantmentCatalog (157), ProgressionConfig (prompt 160), WorldMessageStreamTests (prompt 159).
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
