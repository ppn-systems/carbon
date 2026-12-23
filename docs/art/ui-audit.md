# UI and HUD audit

What a player meets today in the in-game HUD and windows, ranked by effect, with two directions for a shared window style and a plan to build the chosen one. This document proposes; it changes no code. Captures were made at `29398db`, before the rejection notices of #329; line numbers are from `master` at `0b15530c`.

## Pick a direction

Left to right in both images: the present window, direction A, direction B. The labels are in Vietnamese.

![Inventory: present, A, B](ui-audit/compare-inventory.png)

![Trade window: present, A, B](ui-audit/compare-trade.png)

| | A, "Đồng & Sắt" (bronze and iron) | B, "Kính đêm" (night glass) |
| :--- | :--- | :--- |
| Frame | Bronze edge, filled brown title band, centred title | Flat dark panel, ember line on top, large left title |
| Cells and cards | Every cell and card outlined | No card outlines; rarity and selection are a bar under the cell |
| Primary button | Brass fill | Ember fill |
| Close | Square brass button | Bare cross |
| Strength | Reads as fantasy; cells are easy to aim at | More room, less noise; text stands out |
| Weakness seen in the capture | Heavy; the centred title crowds the restock timer in the trade window | Empty slots are faint and hard to count |

Both use only the flat fills and nine-slice already in the UI atlas: no new texture, font or dependency. The inventory has no close button today; both prototypes draw one, but it is not clickable.

The author's lean, for what it is worth: B, with a faint outline restored on empty slots.

The prototype is [ui-audit/prototype.patch](ui-audit/prototype.patch). It holds both directions and is not for merging. `git apply docs/art/ui-audit/prototype.patch`, then start the client with `CARBON_UI_PROTO=a` or `b`.

### Frame statistics

`CARBON_FRAME_STATS`, Vietnamese, 1280x720, software renderer (llvmpipe under xvfb), second world window of 120 frames, two runs each, given as run 1 / run 2.

| Window | | Present | A | B |
| :--- | :--- | :--- | :--- | :--- |
| Inventory | draw calls | 17 / 17 | 17 / 17 | 17 / 17 |
| | allocated bytes per frame | 558 / 547 | 533 / 534 | 546 / 563 |
| | CPU ms per frame, average | 11.25 / 12.45 | 9.23 / 10.95 | 10.34 / 9.34 |
| Trade | draw calls | 9 / 9 | 9 / 9 | 9 / 9 |
| | allocated bytes per frame | 781 / 796 | 778 / 827 | 815 / 800 |
| | CPU ms per frame, average | 8.91 / 11.74 | 11.09 / 10.20 | 9.27 / 10.28 |

Draw calls are identical. Allocation and CPU differences are the size of the difference between two runs of the same build. The present client already allocates about 550 to 830 bytes per frame with these windows open in the screenshot tool; the source was not investigated.

## Problems, ranked by effect on the player

### 1. Esc does not close the furnace, and the menu cannot be opened while it is up

Window: furnace.

![Furnace still open after the close-all call that Esc makes](ui-audit/p01-furnace-esc.png)

- Cause: `CloseAllModals` in `desktop/Carbon.Desktop.Hud/HudUiState.cs` (line 504) closes trader, chest, player trade and repair but never sets `Furnace = null`. `RouteEscape` in `desktop/Carbon.Desktop/Gameplay/Input/GameplayHotkeyRouter.cs` stops at the `HasActiveModal` branch, so Esc does nothing visible and never reaches the menu. No Esc handling exists in `FurnaceInteraction`.
- How it was checked: by reading the code, and by calling `CloseAllModals` from a temporary capture hook. No real key press was made.
- Fix: clear the furnace in `CloseAllModals`; add a test that every `HudModalKind` is closed by it.

### 2. Vietnamese text runs under buttons or is cut off

Windows: bounty board, skill master, trade, social, the HUD clock.

![Bounty text under the button, skill master footer, cut trade name, cut guild tab, cut clock](ui-audit/p02-vi-overflow.png)

- The bounty description is drawn with no width (`desktop/Carbon.Desktop.Hud/Bounties/BountyBoardModalWidget.cs:222`) and runs under the accept button. In English the count text also overlaps it.
- The skill master footer touches its box (`desktop/Carbon.Desktop.Hud/Character/SkillMasterModalWidget.cs:416`).
- Cut with "..": trade item names (fixed width 144, `desktop/Carbon.Desktop.Hud/Trade/TradeModalWidget.cs:525-534`), the guild sub-tab, the guild empty-state hint, compendium ingredient names (`desktop/Carbon.Desktop.Hud/Codex/CodexCompendiumPage.cs:272`), and the day phase of the clock, which is always on screen (`desktop/Carbon.Desktop.Hud/Clock/DayNightClockWidget.cs:150-158`).
- Fix: every label gets a width from its layout; size columns for the Vietnamese string, wrap descriptions to two lines, and show the full name in a tooltip where a cut is unavoidable.

### 3. Text that is too small or too faint to read

Windows: HUD oxygen bar, skill master, world map legend, settings mods page.

![White oxygen label on light cyan, and small red and grey skill lines](ui-audit/p03-small-text.png)

- `UiMetrics.CaptionScale` (0.75) is documented as the smallest readable size, but skill master uses 0.70 and 0.74 (`desktop/Carbon.Desktop.Hud/Character/SkillMasterModalWidget.cs:335-384`), the map legend 0.70 (`desktop/Carbon.Desktop.Hud/Minimap/WorldMap/WorldMapModalWidget.cs:501`) and the mods page 0.72 (`desktop/Carbon.Desktop.Hud/Settings/SettingsModsPage.cs:630`).
- The oxygen label is white on a light cyan fill (86, 200, 238) in `desktop/Carbon.Desktop.Hud/Water/OxygenBarWidget.cs`, at the moment the player most needs the number.
- Fix: no text below the caption scale; a darker fill or a dark backing behind the oxygen label.

### 4. The build palette is drawn over the chat panel

Window: build palette.

![Chat tabs and input on top of the palette's brush row](ui-audit/p04-palette-over-chat.png)

- Cause: `IsBuildPaletteVisible` in `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs:375` hides the hotbar and skill bar but not the chat.
- Fix: hide or lift the chat while the palette is open, as is done for the bars.

### 5. Buy looks ready when the player cannot afford the basket

Window: trade.

![Green Mua button beside "not enough gold"](ui-audit/p05-buy-looks-enabled.png)

- Cause: `canCommit` for the buy card ignores gold (`desktop/Carbon.Desktop.Hud/Trade/TradeModalWidget.cs:344`). Elsewhere a disabled button differs only slightly from an enabled one.
- Information order: the gold balance sits at the bottom-left corner of the window, away from the total and the button it decides.
- Fix: one disabled style that is clearly flat and grey; disable Buy when the total exceeds the balance; show balance beside total.

### 6. Tooltips cover the things they explain

Windows: inventory, hotbar, player trade.

![Tooltip over inventory rows, and over the partner's offer](ui-audit/p06-tooltip-covers.png)

- Cause: `desktop/Carbon.Desktop.Hud/Tooltips/TooltipRenderer.cs:58-59` places the box up and right of the mouse and knows nothing about the hovered cell or the window. In the second crop it covers the partner's offer, which the player is checking.
- Fix: anchor to the hovered rectangle, prefer the side outside the window, never cover the anchor or the other party's offer.

### 7. Destroying an item is green, removing a friend is red

Windows: inventory drop dialog, social confirm dialog.

![Green "Vứt" beside red "Hủy kết bạn"](ui-audit/p07-danger-colour.png)

- Cause: `desktop/Carbon.Desktop.Hud/Inventory/InventoryConfirmDialog.cs:92-97` draws every confirm with `ConfirmFill`; `desktop/Carbon.Desktop.Hud/Social/SocialConfirmDialog.cs:71-73` switches to the danger colours.
- Fix: one button set with a `danger` state, used by both dialogs.

### 8. Keyboard behaviour differs between windows

Found by reading `desktop/Carbon.Desktop/Gameplay/Input/GameplayHotkeyRouter.cs`; no image.

- With another window open, E, C, O and J switch to their window; M does nothing (the map opens only when no window is open).
- No focus navigation in in-world windows: Tab locks a target, and only chat and social use it to move (`desktop/Carbon.Desktop/Scenes/WorldModalInputRouter.cs:96`). Trade, crafting, forge and the skill windows need the mouse.
- Esc fails on the furnace (problem 1).
- Fix: one written contract (Esc closes the top layer, a window's key toggles it, another window's key switches, Enter confirms a dialog) applied in the router.

### 9. Some states are told by colour alone

Windows: trade, skill windows, inventory.

![Red prices, and a red cost line](ui-audit/p08-colour-only.png)

- Unaffordable price is red instead of gold (`desktop/Carbon.Desktop.Hud/Trade/TradeModalWidget.cs:541`); unmet skill requirements (`desktop/Carbon.Desktop.Hud/Character/SkillMasterModalWidget.cs:364`); an item above the player's level and item rarity are slot border colours (`desktop/Carbon.Desktop.Hud/Inventory/InventoryModalWidget.cs:175`).
- The repair fee already adds "(bạn có 0)", which is the pattern to copy.
- Fix: a lock or cross glyph, or the shortfall in text, beside the colour.

### 10. Buttons in in-world windows have no pressed state

Found by searching the code; a still image cannot show it.

- `IsPressed` exists only in `desktop/Carbon.Desktop.Ui/Menu/Widgets/MenuButton.cs:52-94`, for the menus. Hover feedback in windows also varies: the social close button turns red, others call `UiGlyphs.DrawClose` with a fixed colour.
- Fix: the shared button draws normal, hover, pressed, disabled, primary and danger.

### 11. Every window has its own chrome

Windows: all.

![Eight title bars with different frames, fonts and close buttons](ui-audit/p10-title-bars.png)

- Close button: none (inventory), filled red (trade, forge, codex), outline (social, map), small white (skill master), a literal letter "X" (`desktop/Carbon.Desktop.Hud/LuckyWheel/LuckyWheelModalWidget.cs:839`). Codex draws its own cross (`desktop/Carbon.Desktop.Hud/Codex/CodexModalWidget.cs:250`).
- Titles: left text, boxed tab (furnace), serif capitals (social).
- Background dimming: 120 in trade, 138 in most, 146 in the wheel, 160 in settings.
- Lucky wheel, bounties and social build their own colours beside `UiPalette`.
- Motion: windows share one open and close transition (`desktop/Carbon.Desktop.Hud/ModalTransition.cs`). Motion inside windows was not audited.
- Fix: the shared window frame below.

### 12. HUD and windows carry sentences of instruction

Windows: level-up banner, lucky wheel, skill master, trade basket.

![Four instruction sentences](ui-audit/p11-explanatory-text.png)

- "A darker seal awakens · Press E to inspect" (`desktop/Carbon.Desktop.Hud/Banners/LevelUpBannerWidget.cs:59`), the wheel's hover hint, the skill master footer and "Nhấp vào hàng để thêm vào đây".
- Fix: remove them, or replace with a key glyph or an empty-slot outline.

### 13. Settings and pause look like another game

Windows: pause, settings pages.

![Frameless pause menu beside the framed codex](ui-audit/p12-settings-vs-window.png)

- Cause: these pages follow [menu-ui.md](menu-ui.md), which binds menus; no document binds in-world windows or the HUD.
- Fix: decide whether the pause menu stays frameless, and write the in-world rules in a new HUD style guide with the first implementation PR.

## Windows captured

Contact sheets, 1280x720: Vietnamese [1](ui-audit/windows-vi-1.jpg), [2](ui-audit/windows-vi-2.jpg); English [1](ui-audit/windows-en-1.jpg), [2](ui-audit/windows-en-2.jpg). At 1920x1080: [Vietnamese](ui-audit/windows-1920-vi.jpg), [English](ui-audit/windows-1920-en.jpg). The 1920x1080 client is the 1280x720 canvas scaled by 1.5, so layout problems are the same at both sizes.

| Group | Captured, in both languages |
| :--- | :--- |
| HUD | day, night, village, chat idle and active, nearby monsters, water dive, level-up banner, durability break, reconnecting and signed-out banners, onboarding bag, death screen, build palette |
| Items and trade | inventory, split, tooltip, drop dialog, general trader, blacksmith, trade basket, player trade request and window, chest, furnace, repair by smith and station |
| Craft and upgrade | crafting, forge upgrade and success, enchant panel, hover and tooltip |
| Character and world | stats and hover, character, skills, skill master, codex and compendium, world map and atlas, bounty board, lucky wheel, social (friends, invites, blocked, guild, no guild), a confirm dialog |
| Menus and settings | start, join, single player, server, profile, options, language, pause, settings (options, controls, audio, mods) |

Chest, bounty board, lucky wheel, skill master, codex tabs, social tabs, settings pages and the popups have no screenshot scenario. They were captured through temporary hooks, not committed, fed with sample state.

Not captured, so not audited: status-effect strip, tooltip and details; boss health bar; monster target card; boot splash; world loading; the menu mods scene; creative catalog; respec popup; local-cheats confirm; bounty tracker; world-event and mod-sync banners; guild browser detail for a member.

The `menu_register` and `menu_login_errors` scenarios in `tools/screenshots` produce no image (those screens were removed by ADR-075), and `char_creator` and `char_roster` show only the world.

## Proposed implementation

No ADR is needed: no new dependency, layer edge, data store or protocol change. The shared parts live in `desktop/Carbon.Desktop.Ui/Skin`, not in `graphics/`, which stays game-agnostic.

Shared components:

- **Window frame**: background, header, title, one close rectangle used for both drawing and hit-testing, one scrim value.
- **Button**: normal, hover, pressed, disabled, primary, danger.
- **Slot and card**: empty, hover, selected, rarity, locked (with a glyph).
- **Text**: the three `UiMetrics` scales only, always with a width.
- **Tooltip placement**: anchored to a rectangle.

Order and estimated size. Sizes are estimates from the number of widgets, not measurements.

| PR | Content | Problems | Estimated size |
| :--- | :--- | :--- | :--- |
| 1 | Furnace Esc fix and test | 1 | under 50 lines |
| 2 | Frame, button and close; move inventory and trade; add the HUD style guide | 5, 7, 10, 11 | 600 to 900 lines |
| 3 | Crafting, forge and enchant, repair, furnace, chest, player trade; tooltip placement | 6, 9, 11 | 600 to 900 lines |
| 4 | Character, skills, skill master, codex, bounty, wheel, social, map | 2, 3, 9, 11, 12 | 800 to 1200 lines |
| 5 | Pause and settings, dialogs, death screen, clock, oxygen bar, build palette | 2, 3, 4, 13 | 300 to 500 lines |
| 6 | Keyboard contract and focus | 8 | 300 to 600 lines |

PR 1 does not wait for the choice of direction. PR 2 should land before new windows are built, so that they start on the shared frame.
