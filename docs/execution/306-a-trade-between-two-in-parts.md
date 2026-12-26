# 306 — A trade between two, in parts

> **Type:** refactor
> **Scope:** desktop, engine, server
> **Depends on:** 253, 257 (merged), 165 part 2, 283
> **ADR:** ADR-147 (a trade request is refused as Busy while a duel invitation waits), short, Accepted by delegation of the owner; it amends D5 of ADR-059. ADR-025, ADR-084 and ADR-111 keep their rules
> **Declared paths:**
> - `desktop/Carbon.Desktop/Gameplay/PlayerTrade/**`, `desktop/Carbon.Desktop/Gameplay/Trade/**`
> - `desktop/Carbon.Desktop/Gameplay/Targeting/**` (new)
> - `desktop/Carbon.Desktop.Abstractions/World/PlayerTrade/**`, `desktop/Carbon.Desktop.Abstractions/World/Trading/**`
> - `desktop/Carbon.Desktop.Networking/PlayerTrade/**`
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/**`, `desktop/Carbon.Desktop.Hud/Trade/**`
> - `engine/Carbon.Economy/Trading/**`
> - `server/Carbon.Application/World/PlayerTrade/**`
> - `tests/engine/Carbon.Economy.Tests/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-147-*.md` (new), `docs/adr/ADR-059-p2p-trade.md` (the pointer; an accepted decision is not rewritten), `ARCHITECTURE.md` (its line in the list), `docs/villages-and-traders.md` (the names of the desktop classes)
> - `docs/screenshots/306-a-trade-between-two/**`
> - caller edits only, other branches work there: `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Gameplay/Input/OpenWindowInput.cs`, `desktop/Carbon.Desktop.Hud/HudUiState.cs`, `desktop/Carbon.Desktop.Hud/Windows/{TradeWindow,PlayerTradeWindow}.cs`, `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeActions.cs`, `desktop/Carbon.Desktop.Hud/Trade/{TradeBagCard,TradeGoodsCard,TradeSaleCard}.cs`, `desktop/Carbon.Desktop.Networking/Commerce/TraderSession.cs`, `server/Carbon.Application/World/AuthoritativeWorld.cs`, `tools/screenshots/Carbon.ScreenshotTool/{SceneCheck,CommerceCaptureDriver}.cs`

## Context

Prompt 253 divided the server's side of a trade between two players: `TradeAgreement` in the engine holds the phases, `World/PlayerTrade` the rest. The client was not touched. Two baskets with similar names exist and serve different windows: `TradeBasket` is only the merchant's.

`PlayerTradeInteraction` (643 lines) is seven things:

- the mirror of the server's trade in the HUD, with "a window the HUD closed cancels the trade";
- what the hand does in the window (seven targets, left and right);
- **the offer itself**: put units in, take them out, add gold, never more than the stack or the purse;
- the offer sent and not yet pushed back, so that quick clicks add up (five fields and `CopyOffer`, `IsSentSettled`, `Offer`);
- the requests: whose invitation is settled, one's own as a card, the sounds, the text of an ending;
- **the frame of the targeted player**: whisper, friend, guild, party, duel, the list and its pruning. Only one of six icons has to do with trading;
- the capture automation. `DuelInteraction` has given its own away to `DuelCaptureAutomation` already.

An offer line has four forms: `PlayerTradeLine` in the engine (`Carbon.Items/Containers`), `PlayerTradeLineView` on the client with the same two fields, a tuple of three `ushort`, and the arrays of the packet. The tuple buffer is sized with a bare `9` in five places and `PlayerTradeLayout.OfferLines` is `3 * 3`, while `TradeAgreement.MaxLines` exists. The countdown bar divides by `3f`, though `TradeAgreement.ConfirmCountdownSeconds` exists. What may be offered is judged on the server by `PlayerTradeOfferCheck`, which needs a bag and a purse and no server type; the client keeps to the same rule in other words, and no test holds the two together.

`TradeBasket` (627 lines) is the sale and the purchase in one class: lines, sum, "waits for the answer", "prices changed", the question before a press, the clearing and the new prices each stand twice, with `sell ? … : …` in `Apply`. Beside them stand what counts as a raw material, and the texts of a refusal. `MaxBuyLines = 16` repeats `TraderCatalog.MaxSlots` and says so in its comment.

Faults seen while reading, each followed through the code:

- **A lock on an offer nobody saw.** `PlayerTradeSession.TrySend` takes session and revision from `Active` at the moment of sending. The network thread may have replaced it since the picture was drawn, so the click on Lock names the partner's new offer. ADR-059 D6 says the press carries the revision the window showed. Also, when the partner changes the offer, my lock falls and the button under the pointer turns from Unlock into Lock.
- **An invitation taken away by my own click.** Ann has asked me and her card waits. I press the trade icon in her frame: the server answers `Busy` and names Ann, and `OnStatus` drops her invitation because it drops by partner, also for a refusal (session 0). Card and chat buttons are gone while the server still waits for my answer.
- **A trade request spoils a duel invitation.** While a trade request waits, no duel can be offered (`DuelPairCheck`). The other way round `PlayerTradeRequestRule` asks nothing: the request goes through, and accepting the duel then ends it with `Busy`. Anyone standing near can do that to two others.
- **Captions out of line in the merchant's window.** `TradeModalLayout.GoodsCaption` starts 8 px under its card, `SaleCaption` 6, the bag beside and above them 12 (`UiMetrics.CardInset`), as in the chest. The buttons end 10 px above the goods card's edge and 4 px above the sale card's. The window between two players is in line.

An invitation answered on its card closes its chat line since 250; `AnsweredInvitationTests` holds it, so nothing is to be repaired there.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, what may be offered is a rule of the engine.** `PlayerTradeOfferCheck` moves to `engine/Carbon.Economy/Trading`, takes the slots of a bag, the gold of a purse, the offered gold and the lines, which both sides have (the client knows no `Wallet` and no `InventoryContainer`), and keeps the order of its refusals. Columns of unequal length stay the server's concern, and gold above the purse is still named before them. Beside it stands the draft of an offer: units of a bag slot in, units out, gold up or down, cleared. It reads the bag it is built on, so a line never names what that bag does not hold. The client changes offers only through the draft, and what a draft holds always passes the check against the same bag and purse.
- **D2, one form of a line.** `PlayerTradeLineView` and the tuple go; both sides use `PlayerTradeLine`. Only `PlayerTradeSession` knows the arrays of the packet. Whether the server pushed back what was sent is judged by slot, item id and units, as today: the pushed item lacks the instance id and freshness of the one in the bag. The bare `9` and `3f` go for the engine's constants.
- **D3, the client in parts**, each a class named after its subject: the draft on its way (what was sent and when that is settled); the hand in the trade window; the requests, one's own and the others', with their chat lines, cards and sounds; the frame of the targeted player, in `Gameplay/Targeting`, which knows nothing of trades but the one request it sends; the capture automation with its question whether the scene is shown. `PlayerTradeInteraction` keeps the mirror and the order of a frame. The scene asks the target frame after the cards, as today.
- **D4, a press names what was shown.** `IPlayerTradeSession` takes the view with every press and offer; `Active` is not asked when sending. The window hands over the trade it drew last, not one that came in since; one's own request on its card hands over the trade that card was made from. Lock takes no press for the time of `UiChangeGuard` after its meaning changed: the lock that fell, or another offer of the partner, compared by content. A change of my own offer starts no pause. Cancel and Confirm have no pause: the first must always work, the second has its countdown. Whether Confirm may be pressed is asked with `HudUiState.FrameTime`, as the drawing asks it, not with the PC clock.
- **D5, a refusal takes no invitation away.** A status without a session (0) ends nothing that waits; it is only said, as now.
- **D6, one question at a time.** A trade request to or from a player for whom a duel invitation waits is refused as `Busy`, as a duel is refused today while a trade request waits. It is asked where a trade that waits is asked, so the order of the other refusals stays; the table of the duels is built before the rule that reads it. The row of `DuelRefusalOrderTests` that asks for a trade in the middle of a duel invitation changes with it; name it in the pull request.
- **D7, the merchant's basket has two sides.** The sale and the cart are a class each: the sale knows bag slots, favourites and forged pieces, the cart knows stock and purse. What both do (lines with their sum, waiting for an answer, prices that moved, the pause after a question) stands once, by composition and not in a base class with switches. `TradeBasket` holds the two and the stock they were priced by, and does only what concerns both: follow a new stock, take an answer to its side, clear. No member of it passes on to a side; callers name the side. What a raw material is and the texts of a refusal are types of their own.
- **D8, captions in line.** The three captions of the merchant's window start `UiMetrics.CardInset` under their cards, and both rows of buttons end 10 px above theirs. The window grows from 520 to 532 px and the sale card from 208 to 220 px for it, and the window still fits 960 x 540; the 8 px the goods card has over lie between its last row and its status line. Rows, widths and texts stay.
- **D9, everything else stays**: packets, messages, sounds, texts, numbers, and every other picture to the pixel.

## Tasks

1. Before the split, on the old code, a recorded run over the client: asked by two, one of them answered on the card and one in the chat; one's own request, taken back; an open trade with left and right clicks on bag, offer and every gold chip, three clicks before the first answer, a refusal, an answer that never comes (3 s), both locks, the countdown, both confirms; Escape in the window; every icon of the target frame, the list, a target that leaves view. Written down frame by frame are the calls to the sessions, the HUD's state, notices, sounds and open chat offers. The same for the merchant: sale, cart, a new stock, each question, each answer. It passes before and after, but for D4 and D5, whose lines the pull request shows.
2. Pictures of today: `p2p_req`, `p2p_win`, `target_actions`, `trade_merchant`, `trade_small`, `trade_basket`, `trade_blacksmith`, `trade_sale_warn`, Vietnamese client.
3. Red tests for the faults: a status that arrives between the drawing and the click does not get locked; a click on what was Unlock a moment ago locks nothing, and one after the pause does; a change of my own offer does not hold the lock back; a refusal that names Ann leaves her invitation and its chat line; a third player's trade request leaves a duel invitation that can still be accepted, asked of either side; the captions of the three cards have one inset and both button rows one distance from the edge.
4. D1 with table tests in the engine: every refusal and their order; and many random hands over random bags, some changed in between, whose draft always passes the check. The server uses the check from there.
5. D2 with D4 and D5, D3 part by part, D6, D7, D8: each its own commit that deletes the old code and brings its tests.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it. At most seven constructor parameters for a new class.
- No wire, stored-form or text change; no new package, project or layer edge.
- No allocation in a frame in steady state, with the trade window open, with a card waiting and with a full basket; a test measures it. The server's tick stays free of allocations, as its test says.
- `WorldGameplayScene` and `AuthoritativeWorld` gain only the lines that build and call a part.
- Tests take their clock from `tests/shared`.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `Gameplay/PlayerTrade`, `Gameplay/Targeting` or `Abstractions/World/Trading` has more than 250 lines.
- [ ] `git grep -nE "PlayerTradeLineView|PlayerTradeOfferCheck|MaxBuyLines" -- '*.cs'` finds nothing, or only the check under its engine name.
- [ ] `git grep -nE "Whisper|TryGuild|DuelAction" desktop/Carbon.Desktop/Gameplay/PlayerTrade` finds nothing.
- [ ] The recorded run of task 1 did not change but for the lines named.
- [ ] Every test of task 3 failed before its fix and passes after it.
- [ ] The pictures of the trade between two and of the target frame are pixel equal; those of the merchant differ only by D8 and stand before and after in the pull request, or it says they could not be taken.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker; the row of D6 is the only one that changed its meaning, and only the sizes and places in `HudModalLayoutCharacterizationTests` follow D8.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New rules of trading, the merchant's side on the server, the auction, the duel beyond D6, how numbers are written (283), which window is open and the order of input (167, 301).
- The name of `PlayerTradeGlyph`, though duels and invitations use it too.
- Faults you find beside these: list them in the pull request, do not repair them.
