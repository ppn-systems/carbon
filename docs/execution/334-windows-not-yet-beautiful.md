# 334 — Five windows not yet beautiful

> **Type:** feat
> **Scope:** desktop, resources/localization
> **Depends on:** 169 (all parts: window input), 206 (all parts: files and words of the bounty board), 297 and 316 (capture tool, HUD in parts), 317 and 327 (language files, `QuestGoalGlyph`), 319 (all parts: `CreatureFigure`, language files, `hud-ui.md`), 324 (all parts: the shared stage under `ItemCells`, language files, `hud-ui.md`)
> **ADR:** none (docs/art/look.md, ADR-024, ADR-107, ADR-111, ADR-121 and ADR-147 keep their rules; docs/art/hud-ui.md gets the changes named in task 7)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Quests/**` (not `QuestTrackerWidget.cs`)
> - `desktop/Carbon.Desktop.Hud/Bounties/**` (not `BountyTrackerWidget.cs`), `desktop/Carbon.Desktop.Hud/{Mail,Auction}/**`, `desktop/Carbon.Desktop.Hud/Pets/**` (not `PetFrameWidget.cs`)
> - `desktop/Carbon.Desktop.Hud/Windows/{QuestWindow,BountyBoardWindow,MailWindow,AuctionWindow,PetsWindow}.cs`
> - `desktop/Carbon.Desktop.Hud/ItemCells/**` (one new shared part, D1)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - Caller edits only: `desktop/Carbon.Desktop.Hud/{Rift/RiftModalWidget,Tower/TowerModalWidget,LuckyWheel/LuckyWheelDisc,LuckyWheel/LuckyWheelPrize,Codex/CreatureFigure}.cs`, `desktop/Carbon.Desktop/Gameplay/Automation/MailAutomation.cs`, `tests/architecture/Carbon.Architecture.Tests/NumberWritingTests.cs` (file names in its list)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/**` (samples only)
> - `docs/art/hud-ui.md`, `docs/gameplay/quests.md`, `docs/social/mail.md`, `docs/social/auction-house.md`, `docs/gameplay/pets.md`, `docs/screenshots/334-windows-not-yet-beautiful/**`

## Context

Bag, trader, map, codex, sheet, forge and skills each got a prompt about their looks. The wheel, the chest, the furnace and the tower are good enough. These five are opened every day and are still lists of words. Names in brackets are scenarios of `tools/screenshots/scenarios.txt`; look at their pictures first.

- **Quest book (`quest_book`, `quest_elder`).** A letter of about 440 x 418 units with at most 173 letters of text; some 150 units under them are empty, and the largest picture is a reward of 44. Nothing shows what the quest wants, though 55 quests ask for items, monsters, buildings and villagers the game can draw. On a hand-in `QuestLog.Sync` drops the choice when `Completed` changes: the next letter stands there at once, and the finished one is never seen finished.
- **Bounty board (`bounty_board`, `bounty_village`, `bounty_done`).** Eight cards of 412 x 104. A contract not taken is sealed (the server sends target 0 and count 0), so eight cards say the same sentence, and with one taken seven show a dead button "TỐI ĐA 1". The taken one looks like the rest and shows no creature. Gold, diamonds and ticket stand side by side as if all were paid; `BountyService` rolls **one** of them. The words are capitals and abbreviations ("NHẬN NV", "HỦY NV"), two rules say which button to click, and the window says "Bảng nhiệm vụ" where the building is "Bảng Truy Nã". `CollectFocus` gives Tab all eight buttons, dead ones too.
- **Mailbox (`mail_inbox`, `mail_write`, `mail_claim`).** Unread is told by the colour of a name alone. The pane says "Chọn một lá thư" each time one opens the window, also over eight letters. The pager says "1/1". A message of up to 200 letters is typed in a field of one line and repeated below. Without a recipient Send looks ready and says no reason. Tab walks 36 bag places, the empty ones too, and arrows that are off. Opening a letter or taking what is in it looks like nothing.
- **Auction house (`auction_search`, `auction_mine`, `auction_prices`).** Twenty listings are rows of 24 units with icons of 20. Category and tier are chips that only step forward: eight clicks to go one back. Every row has its own button. What one bought is a row that vanishes and a toast. "Hàng của tôi" says nothing when it is empty. There are no bids: a listing has one price.
- **Pets (`pet_window`).** `PetWindowWidget` (338 lines, `Render` with 12 parameters) chooses, asks, words, draws and wraps text. Up to six rows, most of them "Chỗ trống"; the pet, which is what one comes to see, has 80 units on bare glass over three equal buttons. "Cho ăn" is ready with an empty hand; the server refuses. A pet knocked out for three minutes does not say for how long. The pet that is out is called "Đang chọn", which reads as "selected".

Success reaches the client without a name: `MailReply` and `AuctionReply` carry no id, a handed-in contract is a slot that is `Available` again, a quest is `QuestView.Completed` rising, a pet has `PetView.Serial` and `Result`.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules, `docs/art/hud-ui.md` those of a window; read both. The ones that decide here:

1. One thing per page is met first: a picture of 96 units or more on a stage. The list beside it is quiet.
2. One page has one Primary button, beside the thing it acts on. What cannot be pressed now says why, or is not drawn.
3. The world lies in square cells, the panel is smooth. No new texture: what is needed is there as art or is drawn in cells.
4. A meaning never hangs on colour alone.
5. A result is seen on the thing first and read second. An empty page says what there is to do in the game, never which control to click.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

### Shared

- **D1. One stage, one moment.** All five use the stage of 324 under `ItemCells` and, for creatures, `CreatureFigure` of 319. Add one small value beside them for a moment: given its start, its length, the time and the settings it answers scale, light and opacity, and draws nothing. Reduce Motion leaves only the fade, Reduce Flashes 35 % of the light, Low no light. A moment never delays a request or an answer and starts only on what the server said.
- **D2. Choice and click have one source of places.** Each window's layout is a pure value; drawing, hit test, focus and hover read the same rectangles. Tab passes what is drawn and can be pressed, in reading order: no empty bag place, no arrow that is off, no dead button. A pager shows only with more than one page.
- **D3. Everything fits a canvas of 1280 x 720**, the smallest there is (960 x 540 at UI scale 0.75), in both languages.

### Quest book

- **D4. The letter shows what it wants.** A stage of 140 units across the head of the letter, then title, words, goal with its gauge, and rewards of 56 with the button in the same row; following, skipping and why the button is off share one quiet line of 20 under it. The panel stays 720 x 480. An item, a creature, a building or a villager is drawn as itself; a goal without a target (a tower floor, a rift tier, sleep, a fish) shows a fixed thing of the game that stands for it: a bed, a rod, the anvil, the keeper of the tower. One pure mapping from goal kind and target to picture owns this. The speaker keeps the portrait of 64 beside the words, unless the speaker is the goal: then the stage alone.
- **D5. A finished letter is seen finished.** When `Completed` rises by a hand-in, the letter stays for 1.2 s: "Đã hoàn thành" as a stamp in cells over the stage, the rewards swelling one after the other. Then the next letter comes. A click, a key or choosing a row ends it early. A quest skipped, and a book opened later, show no moment.

### Bounty board

- **D6. A wall and one contract.** The panel becomes 864 x 540. Left a wall of eight posters, 4 x 2 of 116 x 208: the sign of the rank at 56, drawn in cells and different in shape for each rank, its name, and what may be paid. Right a pane of 336 for the chosen contract: a stage of 160, name of the creature, count with gauge, reward, one button. Opening the board chooses the contract taken, else the last chosen, else the first. Not taken: the stage holds the sealed poster with the sign at 96, and the line says that the creature is known once one takes it. While one is taken the other posters are dimmed, and their pane says that one contract at a time is allowed, without a button.
- **D7. The reward is one of three.** "Một trong ba" over gold **or** diamonds **or** ticket, with icons of 20 and the word between them (every rank can pay all three). No chances in numbers.
- **D8. Handing in is a seal.** When the slot this window asked to hand in is `Available` again and the answer refused nothing (`BountyRefusal.None`), the creature stays 1.2 s with a wax seal pressed on it (1.3 to 1 in 220 ms) before the sealed poster returns. What was paid is said by the notice, as today. An abandoned contract and a new day show no seal.
- **D9. Words.** The window is called what the building is called. No capitals for whole sentences, no "NV", no rule that names a button. That giving up still costs a turn stays said, beside the button that asks. `BountyTierStyle.Fill` and `Rim`, which nobody reads, go.

### Mailbox

- **D10. An inbox one can read at a glance.** The window becomes 760 x 520, the list 264 wide. A row of 44 has an envelope of 28, sealed or open, a small parcel when something is in it, the sender and the days left; an unread one also has the bar at its left edge. With no letter chosen the pane shows an envelope of 96 on the stage and one line: how many are unread, or that no letter has come. Opening the window chooses nothing, because choosing reads the letter.
- **D11. A letter is a page.** Sender in the title scale, message, then the parcel on a shelf at the foot: attachments of 56, gold beside them, one button: take, or delete once it is empty. Reply stays, small, beside the sender, and only for a letter with a sender. The first time a letter is opened its seal breaks and the flap rises in 300 ms before the page stands there. When the letter that was claimed comes back without contents, its cells rise 12 units and fade in 240 ms and "Đã nhận" takes their place.
- **D12. Writing shows what one writes.** The bag stands left, the letter right with a field of several lines for the message (264 x 140, wrapped, caret at the end); the repeated text goes. Without a recipient Send is off and its line says so. Limits, fee, asking before sending and `LetterDraft` stay.

### Auction house

- **D13. Goods left, one thing right.** The window becomes 960 x 640. The search page shows all twenty listings of a page in two columns of 308, ten rows of 44 with cells of 36: name and amount above, seller and time below, price at the right edge. A pane of 296 holds what is chosen: a stage of 112, name in its rarity colour, seller, time, price for one and for all, the gold one has, and the only button. Buying asks and then buys, as today, in the pane; choosing another listing takes the question back. Too little gold: the button is off and the shortfall stands above it.
- **D14. A filter goes both ways.** Category, tier and order open a list below their chip, with the present one marked; arrows, Enter and Escape work on it. The first press of Escape closes the list, the next the window. The wheel turns pages while no list is open.
- **D15. The other two pages in the same form.** "Hàng của tôi": ten listings in the two columns, the bag below, and the pane holds the sale (item, amount, price, fee) or the listing to take back. Claims: rows of 44 in two columns that scroll. Each of the three pages has an empty line.
- **D16. What one bought is seen.** After `Ok` to a purchase the item stays on the stage, swells and says "Đã mua" with where it went, until something else is chosen; name, amount and price are those the question was asked with. The same for a sale that was posted ("Đã đăng"). A refusal shows no moment.

### Pets

- **D17. The pet is the window.** 640 x 460. Left six cells of 88 in two columns: the pet, its level and a sign for out, hungry or knocked out; a free place is an outline without words, and the cells together have one line saying how many are free. Right a stage of 412 x 168 with the pet at 128, moving, larger from the levels the game says; name in the title scale, trait, three gauges, one Primary button (call or send away). "Đang chọn" becomes "Đang đi cùng".
- **D18. Feeding and letting go.** "Cho ăn" shows the item in the hand in a cell of 36 and is off with a reason when the hand is empty. Whether the pet is hungry and whether the item is food stays the server's answer. "Thả đi" is quiet and becomes red only while it asks. A pet knocked out shows the time left as a clock.
- **D19. A pet answers.** On a new `Serial`: fed, it hops 6 units and its gauge glides; a level gained, the number swells and a ring of cells opens in 500 ms. `PetWindowWidget` is replaced by classes of one duty: what is chosen and asked, what is said, the cells, the stage. Its own word wrap goes for the shared one.

## Tasks

Three pull requests: quest book and bounty board (tasks 1 to 3), mailbox and auction house (1, 4, 5), pets and documents (1, 6, 7).

1. First record today's behaviour of the windows of the pull request with `WindowRecordStage`: every click, a drag, the wheel, Enter, Escape and Tab through each page, and which request each sends. Then write the tests that name a fault; they fail before the change: `HandIn_KeepsTheFinishedLetterUntilTheMomentIsOver`, `EveryQuest_HasAPicture` (all 55), `TabOnTheBoard_StopsOnlyOnWhatCanBePressed` (the same for mail and auction), `ASealedContract_SaysTheRewardIsOneOfThree`, `AnUnreadLetter_IsToldByMoreThanColour`, `Send_WithoutARecipient_IsOffAndSaysWhy`, `AFilter_GoesBackWithOneChoice`, `ABoughtItem_StaysOnTheStage`, `Feed_WithAnEmptyHand_IsOff`. Test D1 as a pure function with each setting.
2. D1 to D5. Keep `EveryLetter_FitsBesideThePortrait` true with the new room for words.
3. D6 to D9.
4. D10 to D12.
5. D13 to D16.
6. D17 to D19: divide the widget first with the record unchanged, then change the look.
7. Pictures into `docs/screenshots/334-windows-not-yet-beautiful/`, JPEG of at most 200 KB: each page before and after in Vietnamese at 1280 x 720; after also in English and at 960 x 540; an empty inbox, an empty "Hàng của tôi" and a stable with one pet; a strip of frames of each moment, one of them with Reduce Motion. Look at them, repair what is weak, and say what was changed after looking. Write the new forms into `hud-ui.md` and what a player sees into the four gameplay documents.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): what shows is apart from what draws; a rule stands once; more partial files are not a split. At most seven constructor parameters.
- Prompt 349 (#777, ADR-188) is on `master`: figures, portraits, items and icons of a window are drawn in art pixels through `InterfaceArt` only, a sharp shape over a figure is drawn inside the same scope, and `PixelInterfaceTests` holds it. The stage and the moments of this work follow it. The skill windows of #783 (a wall of icons and a page) are the nearest example of the form wanted here.
- `QuestWindow` takes a gap of 0.25 s between frames for a reopening; use what tells that a tab was activated, as `SkillsTab` does since #783.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no language key nobody reads.
- The requests sent, their order and the questions asked before them stay, except where a decision takes away a click that did nothing or lets one choose a thing before acting on it.
- 0 bytes per frame in steady state, no new texture; at most +0.3 ms CPU p50 with a window open (`CARBON_FRAME_STATS=360`, before and after).
- No wire, stored-form, server, networking or engine change; no new package, project or project reference. The board shows no chances, and the client gets no list of what a pet eats.
- Every Vietnamese word carries all its marks; both files keep the same keys and placeholders. When a word does not fit, change the room or the sentence, not the word into letters.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, those that name a fault failed before, and each record changed only where a decision says so.
- [ ] No type touched under the five folders has more than 250 lines, and `PetWindowWidget` is gone.
- [ ] `git grep -nE "bounty\.locked|mail\.choose|DrawWrapped" -- desktop resources` finds nothing, and no value under `bounty.*` in `vi.ini` contains "NV".
- [ ] The window tests cover all five at 1280 x 720 in both languages: inside the screen, text inside its room, 0 bytes allocated with a pointer on a row and during a moment.
- [ ] Reduce Motion, Reduce Flashes and Low do what D1 says, each with a test or a capture.
- [ ] The pull requests show the pictures of task 7 that belong to them, the frame figures of base and branch, types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker; the ones the decisions change are listed.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Quests, contracts, prices, fees, chances and pets themselves; bids; new art for monsters, items or villagers.
- The waystone, wheel, chest, furnace, tower, rift and festival windows; the guild vault and everything under `Storage`; friends, party and guild pages; names over heads.
- The lines and cards on the HUD outside a window (quest, bounty, pet), and the notices and toasts.
- An id in the answers of mail and auction. Faults you find: list them in the pull request, do not repair them.
