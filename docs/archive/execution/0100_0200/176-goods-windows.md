# 176 — Merchant, chest, furnace, guild vault, player trade, auction, mail, festival shop and lucky wheel from the shared parts

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 175 (first push), 173
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Trade/**`
> - `desktop/Carbon.Desktop.Hud/Storage/**`
> - `desktop/Carbon.Desktop.Hud/Smelting/**`
> - `desktop/Carbon.Desktop.Hud/Auction/**`
> - `desktop/Carbon.Desktop.Hud/LuckyWheel/**`
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeGlyph.cs`
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeGlyphs.cs`
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeLayout.cs`
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeTarget.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailLabels.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailRow.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailTab.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailTarget.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailText.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailTooltip.cs`
> - `desktop/Carbon.Desktop.Hud/Mail/MailViewState.cs`
> - `desktop/Carbon.Desktop.Hud/Festivals/FestivalShopLabels.cs`
> - `desktop/Carbon.Desktop.Hud/Festivals/FestivalShopWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Festivals/FestivalWindowLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Common/StackCountLabel.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/TradeWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/PlayerTradeWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/ChestWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/GuildVaultWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/FurnaceWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/AuctionWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/MailWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/FestivalWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/LuckyWheelWindow.cs`
> - `desktop/Carbon.Desktop/Gameplay/Trade/**`
> - `desktop/Carbon.Desktop/Gameplay/Storage/**`
> - `desktop/Carbon.Desktop/Gameplay/Auction/**`
> - `desktop/Carbon.Desktop/Gameplay/Mail/**`
> - `desktop/Carbon.Desktop/Gameplay/PlayerTrade/**`
> - `desktop/Carbon.Desktop/Gameplay/Smelting/**`
> - `desktop/Carbon.Desktop.Abstractions/World/Trading/TradeBasket.cs`

## Context

The nine windows in which goods change hands each have a bag, a list and a look of their own. Seen in the captures and the code: the merchant is four boxes of equal weight with an empty footer, three empty outlined basket rows that look like input fields, a red price with a red cross on every row when the purse is empty, and a green stock bar in the colour of uncommon items. Auction rows are text without icons, and "List for sale" can be pressed with nothing chosen. The chest has no captions and puts the hotbar row on top; a locked room of the guild vault is only a little darker; the card of the lucky wheel follows the pointer and its rarity comes from two places. Auction, mail and vault write 49.985 gold where the other windows write 28,099.

The prompt `window-parts` has pushed the shared parts: `ItemCell` (Small 36u, Medium 44u, Large 56u), `BagGrid`, `DragGhost`, `UiRow`, `ItemRow`, `MoneyText`, `ScrollRange`, `UiRowList`, `UiScrollBar`, `UiPager`, `UiGauge`, `UiTabStrip`, `UiChip`, `UiCheckBox`, `UiTextField`, `UiStepper`, `UiConfirmDialog`, `UiKeyCap`, `TextTip`, `TwoLineText`, `UiPixelGlyphs` and the item card. Start from that push. If a part lacks something, add it in the part in one small commit and say so in the PR. Files of `window-parts` (`HudOverlayRenderer`, `HudUiState`, `WorldGameplayScene`, `OpenWindowInput`) and HUD parts of prompt 140 use types of these windows, for example `PlayerTradeGlyphs` in the trade invitation and `TradeInteraction` in the scene: the members they call keep their signatures. New tests go into files of their own, so that packages that run at the same time do not meet in one file.

Units: u is one unit of the 1280x720 canvas that all layout code uses. One u is 1 px at 1280x720 and 1.25 px at 1600x900, so 44u is 55 px there; px in this prompt always means 1600x900. Colours are #RRGGBB with alpha from 0 to 255 (a20).

What must stay: the basket rules of `TradeBasket` (at most 36 sale and 16 purchase lines, a line whose price changed says so, forged and favourite items ask before they are sold, Shift+click on goods adds five); traders that do not buy and traders that take diamonds; the remainder shown when a part of a stack is offered or reserved; locked offers; every room of the vault visible, also a locked one; Tab skips cells whose click moves a stack and stops at trade cells; buying in the auction asks first; a letter from the game has no Reply button; pages of the auction (20) and mail (8) come from the server.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

NAME: "Warm lantern, night glass". A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. It extends `docs/art/hud-ui.md` (night glass) and keeps ADR-051 (pixel grid) and ADR-068 (night darkness).

1. TWO LAYERS, NEVER MIXED. World = square art pixels on one grid (one art pixel = GeometryBatch.MinLineThickness, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. Smooth = panels, text, light map, fog, vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. LIGHT COMES FROM THE UPPER LEFT. Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet #121628, never pure black.
3. SHADE BY HUE. Light bands turn to warm yellow, dark bands to blue-violet. Every material has at most 3 values plus outline.
4. OUTLINE. Figures, items and props have a one-pixel near-black outline (#0F172A or #141824). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. PALETTE. UI: glass #0B0F18, hairline white alpha 30, ember #D67A3E (the action or the active thing), text #ECF0F5, muted #98A3B4, brass #E0CA98, good #60A880, warning #BE9C62, bad #BC4C52. World: saturated focus (fire #FF9A3C, waystone #6FC8FF) on calm ground. Rarity: #5CB868, #4C92E6, #B068E2, #EEA034.
6. SILHOUETTE FIRST. Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. MOTION HAS WEIGHT. Anticipate, strike, settle. UI enters in 160-220 ms (ease-out-back, s = 1.4) and leaves in 110-150 ms (ease-in). Positions snap to whole pixels. ReduceMotion stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. ReduceFlashes scales white flashes to 35 % and turns pulses into a steady state.
9. SHAPE OF THE UI. One plate, one text scale set (UiMetrics), 8 px grid, right edges at vw-16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline. No ornament.
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. WorldSceneRenderer.cs belongs to prompt 146; others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

- Build these windows only from the shared parts and delete what they replace: the bag rectangles, count and name labels, tabs, rows, pagers and drag ghosts of each window, and `StackCountLabel`. All use the measures of `UiMetrics` (16u at the sides and the bottom, content from 46u, 8u between cards, 12u inside a card), and the five windows that draw their scrim inside their own projection (trade, player trade, chest, vault, furnace) draw it once in the backdrop projection.
- The bag looks the same everywhere: one card with its caption line and `BagGrid`, 452x242u (565x303 px) with Medium cells in merchant, chest, furnace and player trade, 380x210u (475x263 px) with Small cells in vault, auction and mail. An item that the window does not take has its icon at alpha 90.
- The merchant is 816x520u (1020x650 px): a 324u card with the goods on the left, 452u with the player's side on the right. The goods are `ItemRow`s, eight without scrolling: the name above, below it the price and "10 left", and a row that is hovered, focused or in the basket shows minus, amount, plus (64u) at its lower right; a row in the basket carries the blue #60BEFA bar, so the separate basket list for purchases goes.
- The merchant's right side has the bag card, in which each cell he buys shows his price top left in 12u numeric text, and under it a 208u sale card with the chosen stacks as compact rows, each with a stepper and its sum, five visible and the rest behind a scroll bar. "All materials" is a chip in the caption line of the sale card, and an empty sale is one muted line instead of three empty boxes.
- Each side of the merchant ends in one line: Total with `MoneyText`, Clear (secondary, 64u) and Buy or Sell (ember, 96u); only there missing gold, a changed price or another refusal is told, in 12u text. The purse stands in the header as "You have", the time until new goods in the caption line of the goods card, Repair and Enhance are 26u header buttons where the trader offers them, and the green stock bar goes.
- The chest is 484u (605 px) wide and 500u high for 27 rooms, 644u for 54, with Medium cells in both: the chest card with its name and "2/27" in the caption line above the bag card. Take all and Store same items are 26u header buttons, and the hotbar row is the last one, as everywhere.
- The furnace is 484x480u (605x600 px): one card with ore above fuel on the left and the result on the right, three Large cells with a caption each, between them a pixel flame and an 8u `UiGauge` with the seconds left, and the bag card below. One line under the gauge says in words why nothing burns; the longest is 281u in 14u text.
- The guild vault is 412x674u (515x843 px): a 90u level card with gauge and three donate buttons, a card with the tabs Rooms and Log above 54 Small cells in six rows, and the Small bag card. The first click on a donate button turns the row of three into "Confirm 10,000" and Cancel; a locked room shows the padlock and tells its level in a `TextTip`, and the log scrolls and gives a cut line in full in a `TextTip`.
- The player trade is 484x608u (605x760 px): two offer cards of 222x220u side by side, each with nine Medium cells and its gold, then the bag card, the gold steps as 26u buttons, and Lock, Confirm (with its countdown) and Cancel 32u high, of which only the possible next step is ember. The state of each side is a word with a pixel tick in the caption line of its card instead of a coloured outline (amend ADR-059 D10), and the item card never covers the partner's offer.
- The auction is 660x688u (825x860 px): tabs, one 28u line with search field, category, tier and sort, then the 20 entries of a page as compact rows every 26u, then the `UiPager`; the purse stands in the header. A row holds the icon, the name in its rarity colour (214u), amount, seller, time left, the price right aligned and Buy (64u); the item card gives the name in full.
- "My listings" in the auction shows ten rows every 34u with icon, time and price, and below them the Small bag card beside a 240u sale card: the picked item as a cell, the price field, fee, tax and "You receive". "List for sale" is disabled with its reason beside it until an item and a price are set, Cancel is secondary and turns red only while it asks "Confirm?", and claims are two columns of compact rows.
- The mail window is 660x500u (825x625 px): on the left the eight letters of a page as 44u rows, 250u wide, on the right the letter with its attachments as Medium cells that have the item card. Write uses `UiTextField`s with held Backspace and the Small bag card, and Claim is the only ember button while something can be claimed.
- The festival shop lists its goods as `ItemRow`s with the item card. The lucky wheel shows its main prize in a Large cell and the list of prizes in Medium cells, its card hangs beside the hovered prize and no longer follows the pointer, and rarity comes from `ItemRarityColors` alone.
- All money goes through `MoneyText`: delete `AuctionText.Gold`, `MailText.Gold` and the number formatting of `GuildVaultText`, so that 49985 reads 49,985 in every window. A name with its level comes only from the text `inventory.enhanced_name`; `trade_basket.enhanced_name` goes.
- A steady frame allocates nothing, also with an item hovered and a full basket: the strings that `TradeModalWidget`, `FurnaceModalWidget` and `LuckyWheelModalWidget` build or cut in each frame go through `CachedLabel` with static lambdas. `WindowAllocationTests` covers every window of this package.
- When prompt 202 (part 1) is on master, the windows call its slot rules (`StackTransfer`, `ChestSlotRules`, `FurnaceSlotRules`) instead of rules of their own; when it is not, leave the client's copies where they are and list them in the pull request.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios, both languages at 1280x720 and English at 1600x900, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/goods-windows/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- trade_merchant, trade_desert, trade_blacksmith, trade_basket, trade_stock_tip, trade_sale_warn, chest_window, furnace_window, p2p_win, mail_inbox, mail_write, mail_claim, auction_mine, auction_prices, season_shop: English and Vietnamese at 1280x720, and trade_basket, chest_window and auction_mine once more at 1600x900
- New scenarios (windows opened with the values that `window-parts` adds to `CaptureModalOpener`): chest_double, guild_vault (with locked rooms), vault_log, vault_donate (the question in place of the three buttons), auction_search (a full page), lucky_wheel (with a hovered prize)

Tests:

- Each window fits a 1280x720 screen in both languages: trader names up to 324u at 18u, "Kho bang hội — cấp 12", refusals up to 330u at 14u; a cut text has a `TextTip` or the item card.
- For every cell, row and button of these windows the drawn, the clicked and the focused rectangle are the same, and `WindowKeyboardContractTests` holds; the test that counts Tabs to Buy in the auction gets its new count and keeps the question before buying.
- Merchant: 16 goods and 36 sale lines scroll, the stepper stops at stock and bag, a changed price is told in the footer, forged and favourite items still ask (`TradeBasketTests`).
- Chest: 27 and 54 rooms keep Medium cells; Take all and Store same items work as before (`ChestWindowTests`).
- Vault: a double click on a donate button donates nothing; a locked room takes no item and tells its level.
- Auction: "List for sale" is disabled without an item or a price, Cancel still needs its second press (`AuctionConfirmTests`).
- Money: 49985 reads 49,985 in auction, mail and vault as in the other windows.
- The list of files still to move in the `DesktopArchitectureTests` guard has no file of this package left.
- Change on purpose: `HudModalLayoutCharacterizationTests`, `ChestWindowTests`, `GuildVaultNightGlassTests`, `LuckyWheelNightGlassTests`, `PriceLineFitTests`, `NightGlassItemWindowTests.TradeWindow_DrawsStringsWithAWidthAndPaletteColoursOnly`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a part knows how it looks and where it is hit, a window knows what it shows, and no part knows a game rule or the session. Compose parts; do not add a base class with switches. Split a large type into types with names of their own, not into more partial files.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- No allocation per frame, no new package, no new project, no picture painted by hand, no wire or server change.
- The keyboard and the mouse can do everything they could before; the focus ring is visible on every part.
- Reduced motion and reduced flashes are respected. The Low preset costs no more than before.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows how many lines of private copies went and which private copies stay, with the reason.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Prices, fees, taxes, limits, page sizes and packets; buying back from a merchant.
- The trade invitation, the mail icon and other HUD parts (prompt 140).
- The spin of the lucky wheel itself and its odds.
- Changes to the shared parts beyond small additions that a window here needs.
