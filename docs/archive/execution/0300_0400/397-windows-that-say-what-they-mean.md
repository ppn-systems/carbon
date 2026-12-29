# 397 — Windows that say what they mean

> **Type:** `feat`
> **Scope:** windows that say what they mean
> **Depends on:** nothing
> **Declared paths:** `desktop/Carbon.Desktop.Hud/`, `desktop/Carbon.Desktop.Ui/`, `resources/localization/`, `tests/desktop/`, `tools/screenshots/`, `docs/art/`

## Context

The owner asks for a better UI and UX, and for more beautiful and more detailed pictures. What follows was seen at master f1ee48c04 in captures of the running game at 1280x720 (scenario name and pixel box in brackets), enlarged where it was small.

## Decisions

- **D0, the measure.** The rules of [look.md](../art/look.md), [hud-ui.md](../art/hud-ui.md) and [menu-ui.md](../art/menu-ui.md) hold: shared parts before new ones, one clear action, sharp text. The numbers are a start: build it, look at it in both languages, at 1280x720 and at a large window, and change it until it is clear and beautiful.
- What the player may do does not change, only what they see and how fast they understand it. No allocation a frame in the steady state. Mouse and keyboard reach everything that they reach today.

### D1, Gem tab shows a gem as chosen but says to choose one, and keeps the button off

- **Seen:** gems_tab.bmp. Ruby cell at (524,420,568,462) has the ember ring. Beside it 'Hồng ngọc, Trong túi: 4' (820,420,900,475) and 'Hồng ngọc I: +0,3% máu'. The socket (622,348,666,392) is picked. Yet the red line (560,572,728,587) reads 'Chọn một viên ngọc trong túi.' and 'Khảm 150' (772,564,972,596) is grey. In code, GemShelf rings the kind of the 'shown' gem, while GemTab.Plan passes only the clicked _gem to GemPlanner, so pick_gem fires until the player clicks.
- **Why:** The screen contradicts itself. The player sees a selected ruby and four in the bag, and cannot tell why the gem cannot be set.
- **Do:** In GemTab.Plan pass GemPlanner.Shown(context.Rules, context.Slots, _gem) to GemPlanner.Plan, so the gem that is shown is the gem that will be set. Draw the matching level cell (row 3) with Chosen = true as well, so kind and level both carry the ember ring. The button then turns ember whenever gold is enough and the bag holds that gem. The two-press guard stays.
- **Where:** `GemTab.cs`, `GemShelf.cs`, `GemPlanner.cs`

### D2, Prices the player cannot pay are only greyed, with no red cross (shop and crafting fee)

- **Seen:** trade_merchant.bmp, player has 0 gold. Rows (260,176,560,496) show a grey coin and grey '18', '49', '436' in the same grey as 'Còn 5'. In station_cook.bmp the fee '1' at (952,558,975,573) is a lone grey dot and digit. stats_panel.bmp does show the red cross. Rule 11 of hud-ui.md says never colour alone.
- **Why:** A grey price reads as sold out or decoration. In a shop the player cannot tell at a glance what they can afford, and the two windows speak differently from the character sheet.
- **Do:** Where affordable is false, draw UiGlyphs.DrawLacking (the same red cross as the sheet, 8 to 10 px) 4 px before the coin, and shift the coin and number right by 12 px. Keep the number grey (152,163,180). Do the same before the crafting fee, and check the auction rows, which use MoneyText too.
- **Where:** `TradeGoodsCard.cs`, `CraftFootView.cs`, `MoneyText.cs`

### D3, Cooking list shows four identical 'Món Hầm Thịnh Soạn' rows

- **Seen:** station_cook.bmp, rows at (300,343,582,394), (300,481,582,526), (300,527,582,572) and (300,573,582,618). Same bowl icon, same green name. Only the 'Thiếu ...' line differs. recipes.json has stew, berry_stew, mushroom_stew and shell_broth_stew, all with output stew.
- **Why:** The player cannot tell which recipe is which without clicking each one. It looks like a duplicated-entry bug. Once a recipe can be made, the second line says only 'Làm được N' and the rows become fully identical.
- **Do:** On every row whose output is shared with another listed recipe, draw its ingredient icons at the right end of the row: up to 4 icons of 16 px, 2 px apart, right edge 6 px inside the row, full colour if held and 40% alpha if missing. Cut the name before them. No new strings are needed.
- **Where:** `RecipeRows.cs`, `CraftList.cs`

### D4, 'Where to find it' is cut off in the recipe pane while the pane is almost empty

- **Seen:** station_cook.bmp (616,278,972,301): 'Thịt Sống  Tìm ở: Sói Băng, Lợn Rừng Lưng Gai,.. × 0/1'. Below it, (606,305,982,550) is blank, about 245 px.
- **Why:** The one piece of information that unblocks the player is truncated, with no visible way to read the rest. The head and ingredient row are crowded over a large void.
- **Do:** For a short ingredient with a source line, make the row taller: name and count on line 1, the source on line 2 in CaptionScale, muted, wrapped to at most 2 lines across the full row width (from x+32 to right-6). Row height goes from about 24 to about 52 px while space allows. With many ingredients, fall back to the current compact row and put the full line in a TextTip on hover.
- **Where:** `CraftIngredientsView.cs`, `MaterialRow.cs`, `CraftingModalLayout.cs`

### D5, Player-trade gold buttons do not say they are gold, and one uses the English separator

- **Seen:** p2p_win.bmp (414,580,866,604): '+1  +10  +100  +1,000  Xóa', with no coin. The offer totals '250' with a coin are about 280 px above, past the whole bag. The same Vietnamese UI writes '3.700' and '28.099' elsewhere. PlayerTradeActions.cs hardcodes s_chips = +1, +10, +100, +1,000.
- **Why:** Below the bag grid, '+1 / +10' reads as an item quantity stepper. '+1,000' reads as one point zero to a Vietnamese player.
- **Do:** Draw the coin sign (UiPixelGlyph.Coin in UiPalette.GoldText) centred with each number on the four chips, 4 px left of the text. Build the number with GameText.Numbers.Quantity, once per language version, so vi shows +1.000. 'Xóa' stays without a coin.
- **Where:** `PlayerTradeActions.cs`, `PlayerTradeLayout.cs`

### D6, Achievement list is a wall of same-looking text rows

- **Seen:** achievements_tab.bmp (566,159,1072,615): nine identical rows. An earned one differs only by a 10 px tick, a warm name and a green 2 px line. The 'Đăng thiên' gauge (594,452,926,458) stops short of the other earned gauges because of the title button. The left categories (198,159,534,443) show only '0/7' text. No medal or reward picture anywhere.
- **Why:** Achievements are a reward screen, and nothing on it feels earned. Progress and title rewards are hard to scan.
- **Do:** Put the existing 24 px AchievementMedal at the left of each row: full colour when earned, 30% alpha when not. Widen TickWidth from 28 to 40 and drop the separate tick. Draw every gauge to the same width, the titled one (ListBounds - 40 - 130 - 16), 4 px thick. Give each category button a 3 px ember gauge along its bottom for earned/total.
- **Where:** `CodexAchievementsPage.cs`, `CodexAchievementsLayout.cs`, `AchievementMedal.cs`

### D7, Waystone destinations have no sign: home, town, cave and stone look alike

- **Seen:** waystone_window.bmp (376,172,904,488): eight text-only rows. 'Giường nhà', 'Vân Thành', 'Deep Shaft (Hang động)' and ordinary stones can be told apart only by reading. The world map, by contrast, has a distinct sign for each (worldmap_legend.bmp (210,198,500,352)).
- **Why:** Fast travel is a quick choice. The player has to read every row, and the window looks unfinished next to the map.
- **Do:** Add a 20x20 px sign column at x+8 of each row and start the two text lines at x+36: bed for HomeBed, village houses for Skyhaven, waystone obelisk for Waystone, cave arch for a stone in a cave world. Use the same shapes and colours as the map legend. Draw them in the geometry pass.
- **Where:** `WaystoneModalWidget.cs`, `WaystoneWindowLayout.cs`, `WorldMapMarkPainter.cs`, `LandmarkGlyphs.cs`

### D8, Skill bar slots in the skills window are almost invisible

- **Seen:** skills_modal.bmp (604,545,996,585), enlarged: the nine slots labelled C+1..C+9 are squares barely darker than the card. Their edges cannot be seen, and the labels seem to float. SkillStripView draws them with UiRow.Draw, a fill of alpha 10.
- **Why:** This is where the player assigns skills. Nine empty drop targets should look like slots; now the strip reads as a row of small text.
- **Do:** Draw each slot as an empty cell like the hotbar and bag: fill (255,255,255,14) plus a 1 px edge (255,255,255,40). On hover while a skill can be assigned, edge UiPalette.Ember at 2 px. When a learned skill is chosen on the wall, give empty slots the ember edge at 50% alpha to show where it can go.
- **Where:** `SkillStripView.cs`

## Definition of done

- [ ] Captures before and after of every point, both languages, 1280x720 and 1920x1080, in the pull request: no text is cut or overlaps.
- [ ] A test for each point that a picture cannot hold (what is chosen is what is done, focus, enabled buttons), red without the change.
- [ ] New words in both languages; no word says a thing the catalogue calls otherwise.
- [ ] hud-ui.md or menu-ui.md says what is new as a rule, in a sentence each, where there is one.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Prices, recipes, odds and rules; menus outside the game (395). Faults you find: list them in the pull request, do not repair them.
