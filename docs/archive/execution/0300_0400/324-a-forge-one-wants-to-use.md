# 324 — A forge one wants to use

> **Type:** feat
> **Scope:** desktop, resources/localization
> **Depends on:** 169 (all parts: input of the forge and the skill master), 316 (`HudOverlayRenderer` in parts), 297 (it divides the capture tool), 312 and 319 (all parts: they edit the language files, `hud-ui.md` and the sheet beside the skill windows; 319 also brings the sign of potential and the muted shortfall used here)
> **ADR:** none (docs/art/look.md, ADR-024, ADR-052, ADR-080, ADR-093 and ADR-111 keep their rules; docs/art/hud-ui.md gets the changes named in task 4)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Crafting/**`
> - `desktop/Carbon.Desktop.Hud/Character/{SkillMasterModalWidget,ClassSkillsModalWidget,ClassSkillsLayout,SkillTabs,SkillTooltipBuilder,SkillBarWidget,SkillSlotFace,SkillGlyphRenderer,TrainingQuestion,PlayerModalTabs,PlayerModalLayout}.cs`, new files under `desktop/Carbon.Desktop.Hud/Character/Skills/**`
> - `desktop/Carbon.Desktop.Hud/ItemCells/**` (one new shared part), `desktop/Carbon.Desktop.Hud/Common/SlotReactions.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/{SkillBarElement,PinnedTrackerElement}.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/Forge/StageCanvas.cs`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - Caller edits only: `desktop/Carbon.Desktop.Hud/Windows/{ForgeWindow,SkillMasterWindow,SkillsTab,CraftingTab}.cs`, `desktop/Carbon.Desktop.Hud/Elements/HudColumnFit.cs`, `desktop/Carbon.Desktop.Hud/Inventory/InventoryModalLayout.cs`, `tests/architecture/Carbon.Architecture.Tests/ServerAuthorityTests.cs` (file names in its list)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/**` (samples only)
> - `docs/art/hud-ui.md`, `docs/{enhancement,enchanting,gem-sockets,progression}.md`, `docs/screenshots/324-a-forge-one-wants-to-use/**`

## Context

The stage of the anvil is beautiful since `docs/screenshots/243-the-anvil-is-worth-watching/`. The windows around it are lists of words. Names in brackets are scenarios of `tools/screenshots/scenarios.txt`.

- **Forge (`forge_success`, `enchant_panel`, `gems_tab`).** The stage has 160 x 140 units in a window of 720 x 520. The item on it is about 56 wide; the list beside it is 300 wide and nearly empty. The chance is caption text, four equal columns, "30.0%" three times. On the other two tabs the item stands on bare glass at 52 and 56 units.
- **The result is given away.** The hammer strikes for at least 0.9 s before it shows the answer, and `ForgeEnhancementVfx` keeps the old level that long. The words beside it read the bag: when the answer is there, `+8 → +9` turns into `+9 → +10` before the last blow. A piece that breaks empties its slot, and the page says "no gear" while the hammer still swings.
- **Crafting (`craft_ten`, `craft_fee`).** What one makes is an icon of 56 in a corner. A recipe with ten ingredients one does not have is ten red lines, a red station and a red reason. Nothing happens when the thing is made.
- **Skills (`skills_modal`, `skill_master`, `skill_tooltip`).** Nine or six cards of 64 with an icon of 32, every requirement in red. What a skill does stands only in a hover card, which covers the other column. A skill of rank 5 looks like one of rank 1. A training of 30 minutes is a line of text without a gauge, and a rank gained looks like nothing.
- **The windows list places that are not there.** Both skill windows give Tab ten cards on each tab (there are nine and six), the skill window its nine bar slots on the passive tab, the master "finish" and "stop" when nothing is trained: the ring stands on empty glass.
- **The strip in the skill window says 1 to 9.** The keys are Ctrl+1 to Ctrl+9 unless the player changed them; the bar on the HUD says so, the strip has the digits in code.
- **Skill bar (`skills_cooldown`).** Too little mana, too little stamina and the short lock after a cast all dim the slot in the same way; only the lock has a sweep over it. The ring of a skill that is ready again takes no heed of Reduce Flashes.

The code under it:

- `SocketPanel` (430 lines) decides which of the four actions the button means, what it costs and why not, builds the words, draws, and takes the click. `EnhanceView` (396) works out odds, step and reason again in three passes, with up to 13 parameters. `ForgeAnvilModalWidget` (461) asks at eleven places which tab is shown. `ForgeOutcomeStyle` has colours of its own beside `UiPalette`.
- `CraftRecipePane` (423) holds quantity and plan, finds where a missing thing comes from (two walks over all recipes), and draws. `PinnedTrackerWidget` (379) reads the bag, decides what became craftable, announces it, and draws.
- The two skill windows write the requirement of the next rank, the seconds left and the card twice. `SkillTooltipBuilder` (344) also finds what the mouse is over in a window, and takes three parameters it throws away. `PlayerModalTabs.ComputeLayout` has no caller, and nobody reads `PlayerModalLayout.TitleScale`.
- `SkillBarWidget` (411) works out the state of a slot while drawing it, and which slots show in two methods.

The smallest window is 960 x 540; at UI scale 0.75 its canvas is 1280 x 720, and no canvas is smaller. Forge 720 x 520, crafting 720 x 560 and skills 760 x 500 fit there and keep their sizes.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules, `docs/art/hud-ui.md` those of a window; read both. The ones that decide here:

1. ONE FOCAL POINT PER PAGE: the thing being made or made better, large, in the light. Then the chance, then the price, then the button.
2. THE THING IN SQUARE CELLS of one whole size, the panel smooth. No picture is stretched by a broken number.
3. RED IS SAID ONCE: the reason beside the button that is off. A shortfall is a muted number with its cross.
4. A RESULT IS SEEN ON THE THING ITSELF first, then read. Success rises and is light, failure sinks and is quiet, a break leaves emptiness.
5. EMPTY SPACE IS CALM; an empty state is one line of what there is to do in the game, never which control to click.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, a thing on a stage is one shared part** (`ItemCells`): a well with a floor, a soft light in cells in the colour of its rarity, the thing at the size given, its level, aura and sheen as `GearIcon` draws them. When told that the thing came or changed it swells from 1.12 to 1 in 220 ms (`UiMotion.EaseOutBack`) and its light flares and falls in 500 ms. Crafting, enchanting and gems use it; the anvil keeps its smithy.
- **D2, the forge window.** Left a card of 208: `ItemCell`s of 44, 4 across and 8 rows, scrolled by whole rows, worn pieces first, the count under them. Their name and card come on hover and focus. Right a work card of 472 with 448 inside: the stage 240 x 210, the notes beside it 196 wide. `StageCanvas` takes its cell from the stage (width through 80, a whole number): 3 units here, 2 in the repair window, which keeps its look. Nothing in the painters changes.
- **D3, the enhance tab.** Beside the stage: name on two lines, where the piece is ("Đang mặc", "Ô 3", "Túi"), `+8 → +9` in the title scale, `127% → 131%`. Then the chance: **`30%`** in the title scale with "Thành công", and under it a line for each other outcome that can happen, word left, number right (`Không đổi 30%`, `Giảm 1 cấp 30%`, `Vỡ 10%`). No line for zero, a decimal only when it is not zero. The bar of four parts lies under the stage over the whole width without words; its parts glide to new odds (`UiSpring`) when a scroll or a piece is chosen. The sentence of the risk goes: the lines say it. Then the materials, the scrolls as chips, and the button with its price on it, as on the other tabs. At the highest level the notes say so and nothing stands under the stage.
- **D4, the work in hand.** From the press until the outcome has played, the window shows the piece it started with: stage, notes, odds, list cell and chosen place. One small class holds it and knows no drawing; `_lastItemId` goes. A piece chosen meanwhile is shown when the work is over; another tab or closing the window ends nothing, as today. Then:
  - success: the new number swells beside the item and in the notes, the caption stands in a dark band at the foot of the stage;
  - no change: the caption alone, muted;
  - one level down: the number sinks by 6 units into its new value, in the colour of a warning (`UiPalette.Ember`; the palette has none of that name);
  - broken: the notes fade to the name and "Đã vỡ", the anvil stays empty until another piece is chosen; none is chosen by itself.

  An answer that never comes lets go after the 6 s the timeline has today.
- **D5, enchant and gems on the same places.** Enchant: the item at 96 on the stage of D1, the rune circle grown with it, the five scrolls as cells of 36 in one row at the foot of the notes, up to four lines under the stage (34 high, 36 apart). Gems: the piece at 112 with its sockets of 44 on the foot of the stage, what they hold beside it; under the stage the 15 gems, 5 across, and beside them, 200 wide, what the chosen gem will do in this very piece. A gem that is set falls 12 units into its socket in 160 ms and the socket lights up. Combining shows as many cells as it takes, those missing as empty outlines, an arrow and the gem that comes out. "Số lỗ: n" goes: one sees them.
- **D6, crafting.** The head of the pane is 96 high: the stage of D1 with the result at 80; beside it the name in the title scale, what it is good for on two lines, and one line with station left and "Đang có: n" right. The ingredients follow, ten rows fit as today; what is enough is light, what lacks is muted with its cross and says where it comes from. The station is red only as the reason beside the button. When the number one has of the shown result rises, the result swells and the rise stands over the well as `+3` for half a second.
- **D7, the pinned recipes** keep the look they got in 281. The line of one that became ready is lit once, 300 ms, with its notice.
- **D8, a wall of skills**, the same in both skill windows, without tabs: a card of 400 with "Chủ động" over two rows and "Nội tại" over two rows, cells of 72, 5 across, 4 apart. A cell has the icon at three units a cell (48) and seven pips of 6 for the ranks, the reached ones in the skill's colour; one not learned is dim with its lock. The one in training has a gauge of 3 at its foot. A cell's tip is the name alone. The page opens on the skill in training, else on the first learned one, else on the first.
- **D9, the page of a skill**, 320 wide beside the wall: a well of 96 with the icon at 80, name on up to two lines, kind, seven larger pips. Then what it does as lines, word left and number right: strength, cost in mana and stamina, cooldown, side effect; a learned skill has `now → next` in each line that the next rank changes, in green. Then the summary, and what the next rank asks for: power and potential as `have/need`, the time or the number of scrolls. The hover card of the skill windows goes; that of the HUD's bar stays, with the same values from the same class.
- **D10, the foot of the page** is what the two windows differ in. The master: "Tu luyện" with the reason beside it ("Đang luyện Lốc Xoáy" too); for the skill in training a gauge over the whole width with the time left, "Hoàn tất" with its price in diamonds and "Dừng luyện", secondary, its question red. The line of balances becomes the diamonds alone; the button of the tome shop stays in the title bar, as the way back to the bag does in the skill window. The skill window: the strip of nine slots under wall and page, slots of 40, with the names of the keys as the HUD's bar writes them (`GameText.CompactKeyName`); a passive or unlearned skill cannot be put there and the slots say so by being dim.
- **D11, a rank gained** while a skill window is open: the new pip swells in 220 ms and a ring of cells opens around the icon in 500 ms; with the page on another skill only the pip in the wall does it.
- **D12, the skill bar.** The state of a slot is one value: ready, waiting, locked by a cast, lacking mana, lacking stamina, with its share. Lacking: the icon dim, no veil, and at the foot a bar of 3 units that fills with what one has of what it costs, blue for mana, green for stamina, so that one sees it coming; the cost is muted. A cooldown that ends: the icon is white for 90 ms, then the pop and the ring of today. The end of a mere lack or lock has no flash. Number, key and cost stay as 281 left them.
- **D13, settings.** Reduce Motion: nothing swells, falls, glides or sinks; values change at once and light fades. Reduce Flashes: white and flares at 35 %. Low: no light in cells, no ring.
- **D14, the parts.**
  - Forge: each tab is one class with one duty for each of: what it means now (the piece, what can be done, price, reason; a value, no drawing), where things stand, drawing. The gem tab's four actions are cases of such a value. The window asks once which tab is shown, not at eleven places; three real tabs may share an interface. Colours come from `UiPalette`.
  - Crafting: the order (recipe, quantity, fee, need), where a missing thing comes from, the picture of the pane. The tracker: what is pinned and ready, with its notice, apart from the card.
  - Skills: which skills there are and which is chosen; the facts of one at a rank (used by page and tip); what the next rank asks for and whether one has it; the training under way with its share and seconds. Each stands once, wall and page are drawn by one class each, and the two windows put them together.
  - Dead members named above go. The parameter lists of 10 to 13 become one record of the frame where `HudWindowFrame` does not already say it.
- **D15, keyboard.** Tab passes exactly what is drawn and can be pressed, in reading order; an unlearned skill can be chosen to be read. The wheel moves the list under the pointer by one row.
- **D16, words**, both languages: `Giảm -1` becomes "Giảm 1 cấp" / "One level down"; the two texts with `->` lose it (the arrow is `UiPixelGlyph.ArrowRight`); empty states: forge and enchanting "Chưa có trang bị nào để rèn.", gems "Chưa có đồ có lỗ hay ngọc.", no recipe "Không có công thức nào như vậy."; keys nobody reads any more go.
- **D17, three pull requests**, one branch each: the forge (D1 to D5), crafting and the tracker (D6, D7), the skills and their bar (D8 to D12). D13 to D16 go with each.

## Tasks

1. Before each part, on the old code: captures, and a recorded run through `WindowRecordStage` that pins what a click, a drag, the wheel, Enter and Tab do in the window: requests sent with their values, selection, open question. The answers stay the same through the split; only places move with the layout, and D4, D8 and D15 change what they name. Then the tests, red first where they name a fault:
   - The_answer_is_not_told_before_the_last_blow (success, one down, broken; notes, odds and list cell)
   - A_broken_piece_leaves_no_other_chosen
   - An_outcome_that_cannot_happen_has_no_line, and the numbers are those `EnhancementTable.GetOdds` gives, with and without a scroll
   - A_stage_draws_whole_cells (160 x 140 and 240 x 210), and the repair stage is unchanged
   - The_gem_tab_names_one_action (a table: empty socket, set socket, rough gem, enough and too few gems, highest gem; gold, forge out of reach)
   - Tab_stops_only_on_what_is_drawn (all windows of this prompt, each tab, with and without a training)
   - The_strip_names_the_keys_of_the_bar (default and changed keys)
   - A_slot_says_what_it_lacks (mana, stamina, both: the one further from enough), and A_lack_that_ends_has_no_flash
   - The_page_of_a_skill_and_its_tip_say_the_same (all 15, ranks 0, 1, 6, 7)
   - Every_word_fits (both languages: the longest item name, all skill names, ten ingredients, four enchant lines, two sockets)
   - Reduce_motion_moves_nothing and Reduce_flashes_dims_the_flash, for each motion above
   - Each window and the bar allocate nothing in a steady frame, during a charge and a training too
2. The split of a part first, with its record unchanged, then its look, each commit deleting what it replaces. Look at the captures at full size and go on until they are beautiful, not only correct.
3. Captures, before and after side by side, Vietnamese client, 1280x720, one of each window also in English and at 960x540: `forge_charge`, `forge_success`, `forge_nochange`, `forge_downgrade`, `forge_destroyed`, `enchant_panel`, `gems_tab`, `craft_fee`, `craft_blocked`, `craft_ten`, `column_pinned`, `skills_modal`, `skill_master`, `skills_cooldown`, `village_forge_in`; new: a forge without gear, gems to combine, a skill of rank 5 with its page, a training half done, a bar that lacks mana. Strips of six frames of a success, a break, a rank gained and a skill that is ready again. Scenarios with a fixed mouse (`enchant_hover`, `craft_hover`, `skill_tooltip`) get the new place. JPEG, at most 200 KB each.
4. Documents of the declared paths. In `hud-ui.md`: "Making windows" (the stage part, the page of a skill in place of rule 3 and of what rule 1 says about a skill, the muted shortfall for all of them in rule 2) and "Bottom of the screen" rules 5 and 6 (the lacking slot, the flash).

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what shows is apart from what draws; a rule stands once; more partial files are not a split. At most seven constructor parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no language key nobody reads.
- 0 bytes per frame in steady state, no new texture, no more draw calls than the base; at most +0.3 ms CPU p50 with a window open (`CARBON_FRAME_STATS=360`, before and after).
- No wire, stored-form, server, networking or engine change; no new package, project or project reference. The client shows odds, prices and reasons; the server decides.
- Every Vietnamese word carries all its marks; both files keep the same keys and placeholders. When a word does not fit, change the room or the sentence, not the word into letters.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, those that name a fault failed before, and each record's answers changed only where a decision says so.
- [ ] No type touched under `Crafting`, `Character/Skills` or the skill files of `Character` has more than 250 lines (`SkillIconPixels` is data and may stay).
- [ ] `git grep -nE "_lastItemId|s_slotNumbers|forge\.risk\.|^risk\.(break|drop|safe)|ComputeLayout\(" -- desktop resources` finds nothing.
- [ ] Reduce Motion, Reduce Flashes and Low do what D13 says, each with a test or a capture.
- [ ] The pull requests show the pictures of task 3, the frame figures of base and branch, types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker; the ones the decisions change are listed (places of stage and list, the cell of the stage, tabs and cards of the skill windows).

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Odds, prices, times, recipes and skills themselves; new skills, new icons, the drawings of items (310).
- The repair window, the furnace, the build palette; the list, filters and search of the recipes beyond the empty line.
- The painters of the anvil and their sounds; the notice of a forge result and the word over the hero, which come from the session as soon as the answer does.
- What is needed to press or refuse a skill; the hotbar and the meters. Faults you find: list them in the pull request, do not repair them.
