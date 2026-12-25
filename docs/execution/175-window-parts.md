# 175 — One set of window parts: item cell, item card, rows, tabs, scroll bar, fields and dialog, first in the inventory

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 123, 131, 135, 138, 151 (merged); 139, 148, 158, 182 (approved, already in this branch); 137, 140, 146 and 173 land while you work
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Ui/Controls/**`
> - `desktop/Carbon.Desktop.Ui/Skin/HudPlate.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/NineSliceUiSkin.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/UiSurface.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/UiButton.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/UiWindowFrame.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/UiPalette.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/UiMetrics.cs`
> - `desktop/Carbon.Desktop.Ui/Skin/UiGlyphs.cs`
> - `desktop/Carbon.Desktop.Hud/ItemCells/**`
> - `desktop/Carbon.Desktop.Hud/Tooltips/**`
> - `desktop/Carbon.Desktop.Hud/Inventory/**`
> - `desktop/Carbon.Desktop.Hud/Crafting/EnhancementSlotOverlay.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialTextInput.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/HudWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/HudPlayerTab.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/HudWindowFrame.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/HudPointer.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/HudFocusTargets.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/PlayerWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/InventoryTab.cs`
> - `desktop/Carbon.Desktop.Hud/HudInput.cs`
> - `desktop/Carbon.Desktop.Hud/HudUiState.cs`
> - `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldModalInputRouter.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`
> - `desktop/Carbon.Desktop/Scenes/MenuScene.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/TextEntry.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/ChatInput.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/OpenWindowInput.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/WindowKeyboard.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/InventoryInputController.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/GearEffectsSheet.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/ArtShowcaseRunner.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/CaptureModalOpener.cs`

## Context

Every window of the client draws its item cells, rows, tabs, scroll bars, text fields and questions with code of its own. Read on commit 8519abc0: more than a dozen cell sizes, two rules for where the icon sits, eight sets of bag rectangles, at least eleven tab drawings, six looks for a chosen row, about ten kinds of scrolling, six copies of the held Backspace key and about 1,300 lines of confirm windows. Rarity, selection and reservation share one bar under the cell, so a chosen legendary item loses its colour. At 1600x900 a 2u line is 2 px in one bag cell and 3 px in the next, because `NineSliceUiSkin.SnapToPixels` rounds each edge for itself.

The item tooltip is a column of equal lines without a picture. In the capture `inventory_tooltip` it stands 185 px away from the hovered cell, gives the harvest tier twice and two damage numbers (18 and 68); in `tip_weapon` it compares with "Iron Sword" and leaves out its +4. `HotbarItemTooltip` and `CodexCompendiumPage` draw the same facts a second and a third time, and the forge, gems, repair, festival shop and all reward lists show no card at all.

Units: u is one unit of the 1280x720 canvas that all layout code uses. One u is 1 px at 1280x720 and 1.25 px at 1600x900, so 44u is 55 px there; px in this prompt always means 1600x900. Colours are #RRGGBB with alpha from 0 to 255 (a20).

What goes, in the push that replaces it: `UiSurface.DrawSlot` (43 calls in 23 files, each becomes `ItemCell` or `UiRow`), `ItemTooltipBuilder`, `ItemTooltipLine`, `TooltipRenderer`, `TooltipPlacement`, `HotbarItemTooltip`, `EnhancementSlotOverlay`, `ItemTierBackdrop`, `InventoryConfirmDialog` and `SocialTextInput`. The player level parameter of `ItemTooltipBuilder` and the text `enchanting.tooltip.inactive` go too: every caller passes `ushort.MaxValue`, and gear has no level gate (docs/progression.md). Skill cards use the new plate and placement; the signatures of `SkillTooltipBuilder` stay.

What must stay: a click picks a stack up, Shift+click or right click moves it, Ctrl+click splits, a number key binds, a drag outside drops, Alt+click marks a favourite; dropping a favourite, rare or forged item asks first; no card while a stack is carried; Tab skips a cell whose click moves a stack; Enter never drops, destroys or spends unless that button has the focus; what is drawn, clicked and focused is one rectangle; a card names sources but never a rate, and hides the value where a trader's price stands in the cell; ReduceMotion, both languages and typing Vietnamese work everywhere; players can rebind keys (prompt 126), so a part never writes a key by hand but takes it from `GameText.KeyName` or `GameText.CompactKeyName`.

Documents that change with the code: `docs/art/hud-ui.md` (rules 6, 10 and 11, the list of parts, and the line that names `HudInput.Focus.cs`, a file that does not exist: focus comes from `HudWindow.CollectFocus`), "Shared parts" and rule 9 in `docs/art/look.md` (the one coloured ring is the ember one around what is chosen), ADR-024 D11, and the sentence in ADR-052 D5 about items above the character's level.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Ui/Controls/**`: new
- `desktop/Carbon.Desktop.Ui/Skin/HudPlate.cs`: comes with prompt 138
- `desktop/Carbon.Desktop.Hud/ItemCells/**`: new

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

- Push twice: first, alone and marked [skip ci], all shared parts with their tests, the new item card, the window members below and every existing caller moved over to them; then the inventory, the creative catalogue and the hotbar. Only in the first push may files of the packages `goods-windows`, `making-windows` and `books-and-people-windows` be edited, and only to swap a call or to move code that a decision below names, so that those three can start from it at the same time.
- General parts live in `desktop/Carbon.Desktop.Ui/Controls`, item parts in `desktop/Carbon.Desktop.Hud/ItemCells` (not `Items`, which would hide `Carbon.Items`), one small class for each job. A part gets its rectangle from the window, draws inside the pass the window has open (one method for each pass, no Begin, End or scissor), answers clicks and keyboard focus from the same rectangle, keeps no static state and builds no string during a frame; a window only places parts, with measures that become constants of `UiMetrics`: 16u at the sides and the bottom, content from 46u, 8u between cards, 12u inside a card.
- Every line, bar and ring of `HudPlate`, `UiSurface`, `UiButton`, `UiWindowFrame` and the new parts goes through one new method, `NineSliceUiSkin.DrawEdge`: it rounds the outer edge to a screen pixel and makes the line max(1, floor(u x `PixelScale`)) whole pixels thick, so 1u, 2u and 3u are 1, 2 and 3 px in every cell. Signs are 7x7 pixel glyphs in `UiPixelGlyphs` (tick, minus, plus, arrows, cross, magnifier, coin, diamond) made of squares of max(1, round(1.33 x `PixelScale`)) px, 2 px here, and they replace every typed "[x]", "^", "v" and "->".
- `ItemCell` is the only way to draw an item in a box and has three sizes with 4u between cells: Small 36u (45 px) with a 28u icon, Medium 44u (55 px) with a 34u icon, Large 56u (70 px) with a 44u icon, drawn by `GearIcon` with the quality of the settings and its centre at 44 % of the height, as in the hotbar of prompt 139. `BagGrid` is the only bag: a caption line "Bag" with "5/36" at its right end, nine columns, three rows, a 10u gap with a hairline and the hotbar row last; a carried stack is one `DragGhost`, a 44u icon at alpha 230 with its amount under the pointer.
- A cell shows several facts at once, each in its own place: rarity is a 3u bar at the foot (none for common), chosen or carried is a 2u #D67A3E ring inside the edge, set aside (basket, offer, reserved) is a 3u #60BEFA bar on the left, hover is the four #FAD67A corner brackets of today (8u long, 2u thick). An amount from 2 up or a +N stands bottom right, 7u above the foot, in outlined 12u numeric text, the key from `GameText.CompactKeyName` top left (hotbar cells only) and the favourite star top right (inventory only), and wear is a 2u bar 5u above the foot, hidden at 100 % and coloured only by `DurabilityBarStyle`, in the hotbar too.
- A filled cell is #FFFFFF a20 without an outline, an empty one #FFFFFF a12 with a 1u outline of a32, an item that the window does not take has its icon at alpha 90, and a locked room is #06080E a150 with the padlock of `UiGlyphs.DrawLocked`. The coloured corner frames, the badge box and the glow behind better gear go, because +N, the rarity bar and the sheen already say it: delete `EnhancementSlotOverlay` and `ItemTierBackdrop` with all calls, also in `GearEffectsSheet` and `ArtShowcaseRunner`, and amend ADR-024 D11.
- `UiRow` is the one list row: #FFFFFF a10 at rest, a24 when hovered, a32 with a 3u ember bar on the left when chosen; `ItemRow` puts into it a Small cell, the name in 14u text in its rarity colour and a muted 12u second line, 44u high every 46u, and has a compact form with a 20u icon, 24u high every 26u. `MoneyText` draws every price as a pixel coin or diamond and a number like 28,099 in #FACC15 or #67E8F9; in a list a price the player cannot pay is only dimmed to #98A3B4 a160, and the red cross with #F05252 appears once, beside the button that is refused.
- `ScrollRange` (total, visible, first; +1 is down; it also brings a given row into view) and `UiRowList` (bounds, pitch, range) tell which rows are drawn, where, and which one is under a point, and `UiScrollBar` shows it only when something is hidden: 6u wide with a 14u hit area, track #FFFFFF a14, thumb #98A3B4 a120 (a200 when hovered or dragged) and at least 24u long; a click on the track moves one page and the wheel acts only over the list. `UiPager` (26u high: arrow, "2 / 7", arrow) and `UiGauge` (4u or 8u high, track #FFFFFF a24, at least 2 px filled when it is not empty) replace the private copies.
- `UiTabStrip` replaces every row of tabs: 28u high, 14u text in sentence case, #98A3B4 and #ECF0F5 for the active one, over a hairline, with a 3u ember line that slides to the new tab in 160 ms with `UiMotion.EaseOutCubic`; with Reduce Motion the line is there at once. `UiChip` (24u high; on is #FFFFFF a32 with a 2u ember foot) is for filters and modes, `UiCheckBox` (a 14u box with a pixel tick, the whole row takes the click) for yes or no.
- `TextFieldBuffer` (the rules of `SocialTextInput` plus an optional letter filter, which the waystone name needs) and `UiTextField` (28u high, #06080C a200, 2u ember foot when focused, caret at the measured width, optional magnifier and clear cross) replace every text field of the in-world windows but the masked passwords of prompt 137, which stay `MenuTextField`s, and `KeyRepeat` (first after 360 ms, then every 55 ms) replaces the six copies of the held Backspace key. `UiStepper` is minus, value, plus and an optional Max, 28u high or 20u inside a row: holding repeats with the same times, Shift steps by 10, wheel up is more, and the button at a limit is disabled.
- `UiConfirmDialog` replaces the private confirm windows, `InventoryConfirmDialog` first: 400u (500 px) wide, 18u title, room for one Medium cell that the caller draws, wrapped text, an optional stepper, then two 32u buttons, the action left and Cancel right; Tab reaches Cancel first, Enter without focus confirms only what neither destroys nor spends, Esc and a click outside cancel. The window behind it is dimmed with #04060C a120, and the dialog rises 8u in 160 ms with `UiMotion.EaseOutBack` and leaves in 110 ms with `UiMotion.EaseInCubic`; with Reduce Motion it only fades in the same times.
- `HudWindow` and `HudPlayerTab` get the members TextField, HandleWheel and HandleDrag (tabs also HandlePointer), `HudPointer` gets the mouse button and the social and chat sessions, `HudWindowFrame` the graphics quality and ReduceMotion; with them the window branches of `WorldModalInputRouter` and `TextEntry` move into the windows, and each window builds its own widget (except the map, which the minimap column shares), so that no later window change touches these two files or `HudOverlayRenderer`. While a control has the keyboard focus, `HudWindowFrame.Mouse` is the centre of `HudInput.FocusedRect`, so the hover look and the item card follow the keyboard; once the pointer has moved by 4u they belong to it again until the next Tab, and the focus stays where it is.
- The item card is 320u (400 px) wide on a solid plate, #0B0F18 a250 with the hairline and shadow of `HudPlate`, and has a 3u bar in the rarity colour on its left instead of a coloured outline; `ItemCardContent` collects the facts, `ItemCardLayout` measures, `ItemCardPainter` draws. Its head is a 48u (60 px) well filled with the rarity colour a36 that holds the 40u icon, right of it the name with +N in 18u text in the rarity colour on at most two lines, and under the name one 12u line in #98A3B4: rarity, kind, tier, and "worn" when it is.
- Under the head stand only groups that have content, each after a hairline and 8u: 20u stat rows with the label left, the value right in 14u numeric text and in a 56u column the difference with a pixel arrow (#60A880 better, #F05252 worse; a 12u line above them names the compared piece, "Iron Sword +4", or says "Same stats"), then enchantments, gems and set with their effects, granted effect, wear or freshness, value for one and for the stack, use and source in 12u, and last up to three `UiKeyCap`s (16u high, #FFFFFF a26, 12u text in #E0CA98, as wide as that text) with the actions that work on this cell. No row shows a zero and no number appears twice: the item hints in en.ini and vi.ini lose the category in front, the digits and the "|", and a number that only a hint had becomes a stat row read from the config.
- `CardPlacement` puts the card 8u beside the hovered cell or row with their tops level, on the side with more room, else on the other side, below or above; it stays 12u inside the screen, never covers the cell or a rectangle the window names (the partner's offer, the skill bar for the hotbar), takes no clicks, and long lines wrap. It appears after 80 ms (at once within 250 ms of another card) and fades in within 100 ms with `UiMotion.EaseOutCubic` (a hint is quicker than a window), the same with Reduce Motion because nothing moves; `TextTip` (12u text, at most 280u wide) uses the same placement and replaces the other small tips, also that of `TwoLineText`, which moves to `Controls`.
- The inventory is 568x516u (710x645 px) with Large cells, and its 176u stage stands on the columns of the bag: helmet, chest and legs in column 1, the figure in columns 2 and 3, boots and two rings in column 4, and in columns 5 to 9 a card with name, money, four stat rows and the buttons Potentials and Skills; Sort and Quick stack are 26u header buttons. The creative catalogue uses the same cells, field, tabs and scroll bar, the hotbar of prompt 139 takes its items, marks and card from the parts but keeps its own ground, ring and motion, and the inventory layout moves from `PlayerModalTabs` to `InventoryModalLayout`, already in the first push.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios, both languages at 1280x720 and English at 1600x900, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/window-parts/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- inventory_open, inventory_tooltip, tip_weapon, tip_armor, tip_accessory, inventory_split, inventory_destroy, inventory_tiers, tiers_hover, durability_bars, durability_tooltip, enchant_tooltip, sapling_item: English and Vietnamese at 1280x720, and inventory_tooltip and tip_weapon once more at 1600x900
- New scenarios: hotbar_hover (card above the skill bar), creative_catalog, card_longest (forged, enchanted set piece with gems in Vietnamese), card_keyboard (card opened by Tab), bag_marks (one cell with rarity, ring, blue bar, wear and +N at once)
- The sheet of `GearEffectsSheet` with the new cells, and inventory_open at 1920x1080 and 2560x1440, so that the thickness of lines can be compared
- The first push also teaches `CaptureModalOpener` to open every window by name through `CARBON_CAPTURE_MODAL` (new: vault, vault_log, wheel, codex_compendium, codex_bestiary, bounty, tower, waystone, gems, skill_master, creative, mods), with a sample state where the server sends none, so that the three later packages take their pictures before they start and only add lines to scenarios.txt

Tests:

- `DrawEdge` gives every cell of a `BagGrid` the same whole number of pixels for 1u, 2u and 3u at `PixelScale` 1, 1.25, 1.5 and 2 (read the sprite quads as `HudPlateTests` does).
- A cell that is legendary, chosen, set aside, hovered, worn and +10 at once draws every mark, none over another, in all three sizes; an amount and a +N stand in the same corner.
- Hotbar, cell and card give one wear colour for one share, taken from the synced low and critical shares, and no bar at 100 %.
- `ScrollRange`, `UiRowList` and `UiScrollBar`: both ends, +1 shows later rows, a drag keeps the point it grabbed, a point under the last drawn row hits nothing.
- Held Backspace deletes again after 360 ms in every text field of the windows, also in auction and mail, which have no repeat today.
- Every item of the catalog, in both languages, with +10, enchantments, gems and set where it can have them: the card stays on a 1280x720 screen, is at most 696u high, touches neither the hovered cell nor a named rectangle, cuts no text and shows no zero.
- The compared piece is named with its +N; an item is never compared with itself; a cell with keyboard focus shows its card; no card while a stack is carried.
- Tab line and dialog with Reduce Motion: no position changes, only alpha.
- Inventory, creative catalogue and hotbar with a hovered item allocate nothing in a steady frame (`WindowAllocationTests`).
- A guard in `DesktopArchitectureTests` refuses item icons in a cell, amounts, +N and wear bars drawn outside the parts; its list of files still to move holds only files of the three later packages, and each of them empties its part.
- Change on purpose: `NightGlassItemWindowTests.Tooltip_GoesOutsideTheWindow_WhenThereIsRoom`, `ItemTooltipGeometryTests`, `ItemTierBackdropTests`, `InventoryUiModelTests`, `HotbarSlotLayoutTests`, `HudModalLayoutCharacterizationTests`, and the `ItemEnhancementPolicy` rows of `ServerAuthorityTests` that move with their calls. Unchanged and green: `Tooltip_NeverCoversItsAnchorOrTheOtherOffer_AndStaysOnScreen`, `PlayerTradeTooltip_NeverCoversThePartnersOfferOrItsAnchor`, `WindowKeyboardContractTests`, `WorldSceneKeyboardFocusTests`, `VietnameseTypingTests`.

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

- New layouts for windows other than the inventory and the creative catalogue: they only get their calls swapped here.
- The controls of the menus outside a world (`MenuButton`, `MenuTextField`, `MenuToggle`, `MenuCheckbox`, `MenuPicker`) and the HUD frames of prompts 139 and 140, except the hotbar's items and card.
- Item art (prompt 145), new stats, prices, packets or anything on the server.
- Colours of the rarities and the skin of prompt 138.
