# HUD and window style: night glass ("Kính đêm")

The rules for in-world windows and dialogs. Menus follow [menu-ui.md](menu-ui.md). The choice and the problems it answers are in [ui-audit.md](../archive/2026-12-ui-audit.md). Every in-world window and dialog follows them, and so do the clock, the oxygen bar, the death screen, the build palette, and the pause menu with the settings opened from it inside a world.

The contest of a catch ([fishing](../world/fishing.md#what-one-sees)) is not a window but an instrument in the world, as the ring of the minimap is: it has a frame, fittings and a reel, so rules 1 and 12 do not bind it, and its hint is a word and a key cap.

The shared parts are in `app/Carbon.App.Ui/Skin` and `app/Carbon.App.Ui/Controls`. Use them instead of drawing chrome in a window.

## Rules

1. **Frame** (`UiWindowFrame`): a flat dark panel that casts a soft shadow, with a hairline edge, a thin ember line in two tones on top, a header band (`UiWindowFrame.HeaderHeight`) and a large left title. No icon, stud or ornament. Confirm dialogs have the same shadow and line. The world behind is dimmed with `UiPalette.Scrim`. The Low preset leaves the shadow out. A window never scales: it rises into place as it opens (`ModalTransition`); with Reduce Motion it only fades.
2. **Close**: a bare cross at the top right, with a highlight on hover and press. Draw it and hit-test it from `UiWindowFrame.CloseRect`.
3. **Buttons** (`UiButton`): a flat fill, drawn over the rectangle that is clicked, lit by a line on top (`UiButton.LightHeight`) and standing on a lip (`UiButton.LipHeight`). Primary (ember) is the action the window is for, danger (red) destroys or removes, secondary is everything else; an exit which always stands on a page is secondary, and the question that follows it is what turns red. Every button has normal, hover, pressed and disabled. A pressed button loses its lip, and its face and label move down (`UiButton.PressShift`, `UiButton.DrawLabel`).
4. **Disabled** is flat grey with dim text, the same for every kind. Disable a button whose action would be refused, and show the reason beside it.
5. **Cards** (`UiSurface.DrawCard`): a faint fill with a lit top edge, no outline.
6. **Cells and rows.** `ItemCell` is the only way to draw an item in a box, in the sizes `ItemCell.Small`, `ItemCell.Medium` and `ItemCell.Large`, and every mark has its own place: rarity bar at the foot, set-aside bar on the left, wear bar above the foot, ember ring when chosen, brackets outside on hover, amount or +N bottom right, star top right. `ItemRow` shows an item as a line, `UiRow` any other list row (faint at rest, ember bar on the left when chosen), `BagGrid` the player's bag.
7. **Text**: the text scales in `UiMetrics` only, always with a width. Check Vietnamese and 1280x720.
8. **Colour**: only `UiPalette`. No per-window copies of a palette colour.
9. **Cost**: flat fills from the skin atlas, so a window adds no texture and no draw call.
10. **Cards and tips.** `ItemCardPopup` and `TextTip` place with `CardPlacement`: beside the hovered cell or row (`CardPlacement.Gap`), tops level, on the side with more room, else the other side, below or above; inside the screen by `CardPlacement.Margin`, never over the cell or a rectangle the window names (the partner's offer, the skill bar). A card appears after `CardFade.Delay` (at once within `CardFade.Warm` of another), fades in within `CardFade.Fade` and takes no clicks. A card shows no zero.
11. **Lacking**: an unaffordable price, a missing material or an unmet requirement carries a red cross (`UiGlyphs.DrawLacking`) or the shortfall in words, never the colour alone. Before a price the cross stands left of the coin (`MoneyText.DrawCross`).
12. **No instructions**: a window carries no sentence telling the player what to click. Use a key glyph (`UiKeyCap`), an empty-slot outline or the control itself.

**Shared parts** (`app/Carbon.App.Ui/Controls`, `app/Carbon.App.Hud/ItemCells`): `ItemCell`, `ItemRow`, `BagGrid`, `ItemCardPopup`, `DragGhost`, `UiRow`, `UiRowList`, `UiScrollBar`, `UiPager`, `UiTabStrip`, `UiStepper`, `UiCheckBox`, `UiChip`, `UiKeyCap`, `UiGauge`, `UiTextField`, `UiConfirmDialog`, `MoneyText`, `TextTip`, `TwoLineText`. A window draws them in its own passes from rectangles it gives; they keep no static state and build no string each frame.

`DesktopArchitectureTests` keeps the HUD from drawing an item box outside the item parts. Most windows draw their own tabs, chips, list rows and prices; a window that is changed takes the parts.

## Books and people

How the windows of quests, knowledge and people use those parts. Every list is rows (`UiRow`: an ember bar for the chosen one) and scrolls with `ScrollRange` and `UiScrollBar`; the wheel towards the player shows later rows.

1. **One ember button** at most: turn in or accept, a bounty that can be taken or handed in, a climb of the tower, summoning a resting pet.
2. **Ask first** before what cannot be taken back: releasing a pet, abandoning a bounty, skipping a quest, leaving or disbanding a guild, removing a friend, deleting a map pin. A double click does not confirm.
3. **Rewards are cells** with the item card, then money and experience, as in the quest book, the tower and the rift.
4. **Quest book**: the finished quests and the current one by chapter on the left, the letter of the chosen one on the right. Later quests are not listed. A letter names who speaks, with their portrait and name beside the words, and the level it is meant for, marked and saying the hero's own when they are below it. Words longer than their space scroll: by the wheel, a drag of the bar, a press on them, or Tab to them and Enter. The letter opens with a stage across it that shows what the quest asks for, large, in a soft light: the item, the monster, the person or the building; a goal that names no thing shows a fixed one (a bed, a rod, an anvil). Under it, the speaker's portrait beside the words (unless the speaker is on the stage), the goal with its gauge, the rewards as large cells with the one button on the same line, and one quiet line that holds following, why the button is off and skipping.
   - **Scenes and questions** take the place of the letter in the same card. A scene has the speaker on the stage, the page number, **Next** (Enter, also without focus) and a button that passes over the rest (`GameAction.Drop`). A question has the speaker, what is asked and the two options, each with what it leads to; picking one brings the button that sends it and one that takes it back, and Enter alone picks nothing. Moving, a hit or closing the window ends either without sending anything.
   - **Bounty board**: a wall of posters (`BountyBoardLayout.MaxSlots`, in `BountyBoardLayout.Columns` columns) and the pane of the chosen one. A poster has the sign of its rank (a different shape for each, not only a colour), the rank's name and what may be paid; while a contract is taken the others are dimmed. The pane has a stage (a sealed sheet with the sign until the contract is taken, then the creature), the count with its gauge, the reward written as one of three (gold or diamonds or a ticket, never chances) and at most one button. Where nothing can be done there is a line that says why, not a dead button. Tab stops on the posters, the button if there is one and the cross.
   - **One moment** (`StageMoment`): what the server has just accepted is seen for `HandInMoment.Seconds` before the window moves on: the finished quest letter with "Completed" stamped in cells and its rewards swelling one after another, the handed-in creature with a wax seal pressed on it. It starts on the server's answer, never on the press; any press or Enter ends it and does nothing else. Reduce Motion leaves only the fade. A mark on the stage is drawn on the art grid, over the figure.
5. **Settings**: rows (`SettingsModalLayout.OptionRowHeight`) with a check box or the value at the right end; the controls page has a key cap in each row. A volume slider follows the pointer while the button is held, over a world as in the menu, and is written once, when the drag ends.
6. **World map**: the legend is closed at first and the side panel shows only when it has something to say. The land is drawn in square cells with small signs. The unexplored is bare paper with a little grain held to the world; the paint ends in a long wave with an ink line, never a straight edge, and keeps ground under a marked or named place. A ledge is lit on its lip and shaded at its foot. Places are told apart by their silhouettes. A wheel or button step eases and keeps the tile under the cursor, Center and the pin list glide to what is near, and the sheet unfolds when the map opens. What one looks for off the plot (the hero, the party, the guided pin or death mark, the quest goal) has an arrow on the rim. Marks and names follow one rank order (hero, guided or chosen pin, quest and ping, boss, party, place, other pins, townsfolk, monsters), here and on the minimap; a name is left out rather than laid on another name or on a mark that stands still, and lies on top of a figure that walks. Places are named village first, then shrine, then cave. Reduce Motion, Reduce Flashes and Low quality hold the map still.

## Keyboard

One contract for every in-world window (an `InGameWindow`), held by `WindowKeyboardContractTests`: a new window without it fails there.

1. **Esc** closes the top layer: chat line, the chat's name menu, a field or question inside a window, the status effect details, a part open inside a window, the window, the build tool, the locked target, the targeted player, then it opens the pause menu.
2. **A window's key** toggles it. **Another window's key** switches to it, the map and the pause menu included.
3. **Tab** and **Shift+Tab** walk the controls of the top window and the death screen; the focused one has an ember ring. Tab locks a target only when no window is open. A click or a scroll drops the focus.
4. **Enter** presses the focused control with one whole click at its centre, through the same handler as the mouse. The focus drops when the window, page or dialog changes, or another control takes its place. Tab skips an item slot whose single click picks up or moves the stack (inventory, chest, furnace, guild vault); trade cells only stage, so they take focus. Without focus it confirms a dialog, except one that destroys or spends (dropping an item, removing a friend or guild member, leaving or disbanding a guild, spending points): that one needs the button focused. On the death screen it takes the free respawn, once the screen listens (HUD frames rule 7).
5. **A text field** keeps its keys: Tab, Enter and the drop key do nothing else while you type.

A window adds its controls in its `CollectFocus`, from the same rectangles it draws and hit-tests. While a control has the focus, windows take the pointer to be at its centre, so hover looks and item cards follow the keyboard until the pointer moves. An audio slider is a Tab stop too: Left and Right move the focused one by one step and Enter does nothing on it. The Mods page of the pause menu is a picker of two lists and moves its own focus, as the menu lists do ([menu-ui.md](menu-ui.md), rule 6).

### The chat line

The line has a caret (`ChatDraft`); it has no selection and no clipboard. Other text fields have no caret to move: they take Backspace only.

1. **Left** and **Right** move by one letter, its marks included; **Ctrl** with them moves by words between spaces. **Home** and **End** go to the ends.
2. Typing, **Backspace** and **Delete** work at the caret. A held key repeats as Backspace does. The length limit counts the whole line.
3. A line put into the field leaves the caret at its end: history, opening with `/`, a refused line.
4. **Tab** completes what fits the line up to the caret: it replaces the whole word the caret is in, keeps the rest, adds no second space and puts the caret after the word and its space. A completion that would not fit changes nothing.
5. The caret is one art pixel wide, as tall as the letters, in the box's ember. It blinks, and stands lit while keys are pressed; with Reduce Motion it does not blink. A line longer than the box shows the part that holds the caret.

## Key bindings

Every key is one table, `KeyBindings`: the input controller polls it, the Controls page edits it, and hints, keycaps and slot corners name keys from it.

1. `settings.ini` keeps only the changed bindings, one `keys.<action>` line each. An action has one key, a key with Ctrl, or one of the five mouse buttons.
2. **Fixed keys**: Esc, Enter, Delete, Backspace, F3 and the zoom keys cannot be bound, and the arrows always move too. Tab can be bound to the target lock only, since it also walks a window's controls. Full screen works while typing, so it takes only a function key, a Ctrl binding or a side mouse button.
3. **Defaults**: `GameAction.MoveUp` W, `GameAction.MoveLeft` A, `GameAction.MoveDown` S, `GameAction.MoveRight` D, `GameAction.Sprint` Shift, `GameAction.Jump` Space, `GameAction.Attack` left mouse button, `GameAction.LockTarget` Tab, `GameAction.Interact` F, `GameAction.Harvest` G, `GameAction.Door` V, `GameAction.Drop` X, `GameAction.Rest` T, `GameAction.Chat` `/`, `GameAction.Ping` Alt, `GameAction.Inventory` E, `GameAction.Craft` C, `GameAction.Forge` U, `GameAction.Repair` N, `GameAction.Build` B, `GameAction.Rotate` R, `GameAction.Demolish` Z, `GameAction.Social` O, `GameAction.Map` M, `GameAction.Codex` J, `GameAction.Quests` L, `GameAction.Pets` K, `GameAction.HideHud` F1, `GameAction.Screenshot` F12, `GameAction.Fullscreen` F11 (Alt+Enter also works and is fixed). The nine skill slots are Ctrl+1 to Ctrl+9, and plain 1 to 9 pick the hotbar slot. Shift changes no binding, so sprinting and picking a slot work together. A Ctrl binding never stops the walk: the four movement keys keep working with Ctrl held.
4. **Controls page**: click a row and press a key; Esc keeps the old one, Delete clears it. A key already in use swaps places, and both rows are marked. "Reset to defaults" restores all.
5. **Locale text** never spells a key. It writes `{key_<id>}`, such as `{key_interact}`, and `LocaleFileStructureTests` refuses a fixed key in brackets.

### Whose a mouse press is

For each button the first of these has it, decided once a frame in `PressOwners`, when the button goes down, and kept until it is let go:

1. An open window or menu under the pointer. A press beside an open window goes to that window too (it may close, or drop what is carried), never to the world.
2. A plate drawn over the world under the pointer, on the left, right and middle buttons. Each plate answers for the rectangles it draws; one with nothing to press (player frame, trackers of quests, bounties and recipes, clock) takes nothing.
3. The action bound to the button, other than Attack on the left one.
4. The button's own meaning in the world.

Exceptions:

- Over a window the middle button keeps its action, unless the window uses the button itself (the world map).
- A ping bound to a mouse button still pings on the minimap and the world map.
- The two side buttons are never the pointer's, and keys do not depend on it.
- With no action on the right button, a right press puts an armed build tool away anywhere but on the hotbar.
- A left press beside the open effect details or the chat's name menu closes them.
- A window that opens closes the chat's name menu, whichever way it opens.
- While the flight to or from town covers the world, nothing reaches the world or the HUD; only `GameAction.HideHud`, a screenshot and the debug overlay still answer, and a held direction moves the hero again as the clouds start to sweep. With the HUD hidden there is no flight, and hiding it ends one.

## HUD frames

The frames that stand over the world follow [look.md](look.md) rule 9 (`HudPlate`), not the window rules above.

1. **Right column**: the column is `RightColumnLayout.ColumnWidth` wide, `RightColumnLayout.EdgeMargin` from the right edge, with `RightColumnLayout.Gap` between cards. From the top: round minimap with a bezel, clock (a second line at night), status strip, treasure, world boss, quest, pinned recipe, bounty. A card's meaning is its 3 px left bar, the war card's in the colour of the side that leads. A card is only as tall as what it says, and what is under it moves up. The column ends `RightColumnLayout.Gap` above the hotbar (`RightColumnFit`): a pinned recipe that does not fit shrinks to its title line, and when that does not fit either the last card that shows says "+N more". A pinned recipe is one row of at most `PinnedCards.MaxCells` cells, each an ingredient's icon over what the player has and needs of it, green once met; the name shows on hover. With more ingredients than cells the last cell is "+N" and its tip lists the rest, and a count longer than `PinnedIngredient.OneLine` is stacked, what the player has over "/need". A quest or bounty title takes two lines before it is cut, and the word for handing in stands on the goal line. The status plate is as wide as its icons, right aligned, and its tip opens left of it.
2. **Left column** (`LeftColumn`): the player frame, the targeted player, the party and the pet, `LeftColumn.Gap` apart. Party rows stand `PartyLayout.RowGap` apart, the realm line `PartyFrameWidget.RealmGap` under the mana bar. A member who is down or offline says so on their own name line and their bars are faint. Near the chat box (`LeftColumn.ChatClearance`) the party rows shrink from `PartyLayout.FullRow` to `PartyLayout.CompactRow` (name and health).
3. **Player frame**: a bust of the hero's own look in a frame of the realm's colour, name, realm, power as `SM 12.345.678` (whole while the name keeps its first `PlayerFrameWidget.NameLetters` letters, else `SM 12,3M`) and a notched gauge of the way to the next realm's power, whose tip says how much is missing. A hit washes the portrait red for `PlayerFrameWidget.HurtSeconds`.
4. **Boss bar and target card**: the boss bar drops in while its health fills, and flashes then eases to the new colour on a phase change. The target card fades over `TargetPlateFade.Seconds`, and its health bar ends above its buttons.
5. **Toasts**: one width for the stack, a tone bar and glyph. New ones slide in, a repeat pulses once, the others close a gap. A toast is read whole: a long one takes a second line, broken at a space with no word left alone, and `NoticeLengthTests` measures every notice in both languages with its longest arguments against those two lines. A text that does not fit is shortened. A notice grows old with the HUD hidden too, so one that ran out meanwhile never shows.
6. **Moments** ([look.md](look.md#moments)): the realm breakthrough banner starts `LevelUpBannerWidget.DelaySeconds` after the moment at the hero's feet. The achievement banner is a plate with its medal and a brass bar; it enters in `AchievementBannerMotion.InSeconds` and leaves in `AchievementBannerMotion.OutSeconds`.
7. **Death**: first comes the fall (`DeathMotion.FallSeconds`), with no window: a veil darkens everything but an ellipse around the body (`DeathVeil.ClearTilesWide` by `DeathVeil.ClearTilesHigh`). The window then rises from below (`DeathMotion.RiseSeconds`), its foot above the hotbar (`DeathWindowLayout.FootAboveHotbar`), with a red bar: cause, dropped gold with its clock, two buttons. It takes a click from its first frame and Enter only once it stands. A wait in a rift shows in the same window, unless another window is open: that one stays on top. The clearing follows the camera's zoom. `ReduceMotion` leaves the fade.
8. **Top stack** (`TopCardStack`): a card starts as high as the cards above it allow. Nothing but the persistent cards ends lower than `TopCardStack.LowestShare` of the screen height: a banner that would waits, at most `TopBannerQueue.MaxWaitSeconds`, then takes the place of the banner that has shown longest.
9. **Rift run card**: one line (`RiftRunCardLayout.Width` by `RiftRunCardLayout.LineHeight`) with the room, the monsters left and the clock, a second line while a member is down or away. The two rules and the leave button show while the cursor rests on it or while it asks whether to leave.

No text is cut in silence: the chat input stops at the message's limit and counts the last letters that fit (`ChatInputLimit.WarnWithin`), and a name beside a state or a count is shortened with dots before it reaches it.

`ReduceMotion` leaves fades only, `ReduceFlashes` weakens the phase flash and the hurt wash, and the Low preset draws no motes and no portrait motion.

**Edges of the screen.** Low health is the one warning no other edge hides: it beats between `LowHealthBeat.RestAlpha` and `LowHealthBeat.PeakAlpha` every `LowHealthBeat.PeriodSeconds`, with the health bar, and under poison, frost or blindness the outer bands (`DamageVignetteWidget.WarningBands`) stay red. Reduce Motion or Reduce Flashes holds it at `LowHealthBeat.SteadyAlpha`.

**Item cards** compare with another piece in the same slot only. Without one there is no column of differences.

## Invitations and the duel banner

The two things another player can put on the screen, on `HudPlate`:

1. **Invitation card** (`InvitationStack`): trade, duel and party share one card (`RightColumnLayout.ColumnWidth` by `InvitationLayout.Height`), above the minimap, which moves down for it. At most `InvitationStack.Capacity`, in the order they came. It holds the glyph of what is asked, who asks, a two-word line, a bar of the time left and round accept and decline buttons. One's own request has only the take-back button. A name that does not fit ends in dots and is whole on hover. The stack alone knows the places: drawing and clicking both ask it.
2. **Duel banner** (`DuelBannerLayout.Width` by `DuelBannerLayout.Height`) at the top centre, in the stack of the top cards. The own side is left. The two health bars fill from the outer ends, so a loss opens at the middle, between the fighters, with the pale remainder of the vitals following it. The clock stands between them, the flag that gives up at the own end. Countdown numbers and the start word strike in large type under it. The ending is one word and the other's name on a plate under the banner, gold motes for a victory only; the way back to the ring stands on its own plate, bone text with the number in ember. An achievement earned in a duel waits until the banner has gone.

## Making windows

Crafting, the forge with its enchant and gem tabs, repair, the character sheet, the two skill windows and the build palette are put together from the shared parts. What they add to the rules above:

1. **One thing once**: a price, a requirement or a value is written in one place. A skill's facts and requirement stand on its page alone.
2. **Why not**: a disabled action says why next to it, and that is the one place in red. A shortfall on the forge, crafting or the character sheet (a material, a price the Potential cannot pay) is a muted number beside what the player has, with the cross of rule 11; repair still writes it in the danger colour.
3. **Skills** (both windows) are a wall and a page. The wall holds every skill as an icon over its rank pips, active above
   passive; an unlearned one is dim under a lock and can still be chosen, and hovering shows the name alone. The page
   holds the chosen one: its facts with what the next rank changes in green, its summary, and what that rank asks for,
   what one has before what it takes. The Skill Master's page ends in the button with the reason it is off, or in the
   training's gauge; the character's window has the nine slots of the bar under both, under the bar's key names; over an icon a key's name stands on a small dark ground. A rank
   gained swells its pip and rings the icon. An empty slot of those nine has a ground and an edge, faded ember while the chosen skill may go there, and the one under the pointer is ringed in ember.
4. **Spending** asks with `UiConfirmDialog`: Tab reaches Cancel first, and Enter spends only while the action button has the focus.
5. **Build palette**: cards are `BuildPaletteLayout.CardHeight` high and nothing is written over the picture. The corner number is the hammer tier still needed, a gold dot means materials are short. Categories with more pieces than `BuildPaletteLayout.CardsPerPage` have a pager, and the wheel turns the same pages.

**The forge** has one thing to look at: the piece, large on a stage in a light of its rarity's colour (the anvil keeps its smithy). Then come the chance, the price and the button. What one owns is a grid of square cells, four across.

- A thing that comes to the stage or changes swells and its light flares (`ThingStage`).
- Enhance: beside the stage the name, the change, the chance of success and one line per other outcome that can happen. A bar in four parts under the stage repeats the odds without words. The price is on the button.
- From the press until the outcome has played, the window shows the piece as it was, so the answer is not told before the last blow. A broken piece leaves nothing chosen.
- Enchant: the scrolls are cells and the lines stand under the stage. Gems: the sockets are cells on the stage, the gems five across under it, and combining shows what goes in, the missing as empty outlines, and what comes out. The gem shown is the gem chosen: its level is marked and the button acts on it.
- Reduce Motion swells, drops, glides and sinks nothing; light fades. Reduce Flashes dims the flash, and Low quality draws no light.

**Crafting** has the same stage at the head of the recipe, `CraftingModalLayout.StageSide` high, with the result on it at `CraftHeadView.ResultSize`. A thing that fills its stage has a stronger light, and the foot of the stage takes the colour of its rarity. Beside it stand the name (written smaller rather than cut), what the thing is good for, and one line with the station and how many are owned; the station is green in reach, and red only as the reason beside the button. When the number owned of the shown result rises, the thing swells and the rise stands over it for half a second. The pin is at the foot, beside the quantity. Tab passes no button that cannot be pressed; every ingredient row is a stop, for its card. A line of the pinned tracker that became ready is lit once (`PinnedCards.LitSeconds`), with its notice. A recipe whose result another listed recipe also makes shows its ingredients on its row, faded where missing (`RecipeRowIngredients`). A short ingredient says where it is found on lines of its own while the pane has room for every row so (`IngredientRows`); else the item's card says it.

**The waystone window** puts before each destination the sign the World Map gives that place (`WaystoneDestinationSigns`), a stone in a cave world as the cave.

**A trade between players** writes each gold step as a coin and what it adds, with the number marks of the language (`PlayerTradeGoldChips`).

**The mailbox** is a list of envelopes and one page. Sealed and open envelopes differ in shape, a parcel is drawn on one that holds something, and an unread letter also has a bar at the edge. While no letter is read, a great envelope lies on a stage with one line: how many are unread, or that none has come. The seal breaks once, the first time a letter is opened (`MailMoments.OpenSeconds`; a press ends it). Claimed things rise and fade when the server has taken them (`MailMoments.ClaimSeconds`), and "Claimed" takes their place; **Delete** is not where **Claim** was. **Send** is off without a recipient, and the line above it says so.

**The auction house** shows a whole page of listings in two columns and the chosen one in a pane: the thing on a stage, the seller, the time, the price of all and of one, the player's gold and one button. A filter chip opens its list, the present choice marked; a list takes the arrows, Enter and the first Escape. What was just bought or listed stays on the stage, swells and says so, until something else is chosen; a refusal shows nothing. Reduce Motion fades the seal instead of raising the flap and lifts no cells.

**The pet window** (`GameAction.Pets`) is the pet. Square cells (`PetWindowLayout.Cells`) hold the stable, a free place as a bare outline and one line counting them; a flag marks the pet that is out, and in the other corner a cross marks a knocked out one and "!" a hungry one. The chosen pet stands on the stage, larger from the levels it is drawn larger from in the world (`PetSizes.StepOf`). **Call** or **Send away** is the one button that leads. **Feed** shows the thing in the hand in a cell and is off with a reason when the hand is empty; **Release** is small, apart, and red only while it asks. A knocked out pet lies in the dark under the time it has left, as a clock. It answers the server: fed, it hops 6 units in a pulse of light and its gauge glides (`PetMoments.FedSeconds`); a level gained, the level swells and a ring of cells opens (`PetMoments.LevelSeconds`). Reduce Motion keeps the light and drops the hop and the opening, Reduce Flashes keeps 35 % of the light, and Low draws none.

## The bag

The title row holds square signs of pixel glyphs beside the cross, in this order: Potential (flame), skills (open book), a gap, quick stack (arrow into a chest), sort (falling bars). No words: a pointer or the keyboard's focus opens a tip with the name, one line of what it does and, where there is one, what waits or why it cannot be used. Something to spend or a skill in training lights a small dot on its sign and adds a line to its tip, so colour is never the only mark.

The hero's card, top to bottom: name; `SM` power and `TN` Potential by the rule of the player frame (`FittedAmount`), `TN` green when it pays for a price; gold and diamonds; a few rows (`InventoryModalLayout.CardRows`: health, attack, armour, magic resistance, critical, dodge) with the words, writers and tips of `SheetValues`. The figure takes the larger share of its card; with a long thing in hand or a tall hat it stands smaller, so that all of it stays inside the well.

## The character sheet

The window about the hero shows the hero. Left card: the name across it, the bust of one's own look in a well framed in the realm's colour, and beside it title or realm, level, Power and a gauge of the way to the next realm, and under the well how much is missing to it. Under them every value in its group (`SheetValues`, one list for words, writer and tip). Right card: the Potential as one number beside its flame sign, then one row per attribute with its points of the cap, what a point gives, a thin gauge of the cap at its foot and the price as sign and number. A price that can be paid is light and its plus ember; one that cannot is muted with a cross. When the Potential pays for no open price one line under the header says where it comes from. A value a point would change is green with a small arrow before the new number. Resting on a value or a row, or on a plus by keyboard, opens a tip with the numbers of the synced rules.

## The codex

- **Six tabs:** bestiary, biomes, places, effects, compendium, achievements. Everything on the biome and place pages can be read from the start; only what was seen is bright.
- **Biomes.** Each cell is a small picture of the land (`CodexBiomeScenes`: its ground and one or two of its own plants or rocks; water and sky grow none) over its name, dimmed until entered. The page says in a few lines what the land is like and what to mind, over those who live there.
- **Places.** Every built place in a wall of pictures (`CodexPlaces`, one row each), named by the cell's tip, all on screen at once on the usual 1280x720 canvas; where a smaller canvas holds fewer rows, Tab and Shift-Tab scroll the wall along, as they do the effects wall. The page has the picture, the name, how many the explored map holds where it keeps that very kind (dimmed at none), what the place is, and short lines for where, what to do, what one gets and what to beware of. A line with no words is left out. Numbers come from the rules the client has. A text too long for the page scrolls with the wheel, and with the keyboard by Left, Right, Home and End.
- **Effects.** One cell for every effect of the synced catalog, with the icon of the status strip over its name, filtered by All, Good and Bad. The page (`CodexEffectWriter`) says the description, how long it lasts, what it does at the first and highest level, how it stacks and whether it can kill, then where it comes from and how to be rid of it. Only what the client is sent is listed: what the server alone knows (shrines, hot springs) is left to the description. An item or a monster named there opens its page; one not yet met is only counted.
- **Pictures** are drawn by `CodexScenePainter` from the art of the things themselves, fitted into their box.
- **A wall of creatures.** The bestiary is cells (`CreatureCell.Width` by `CreatureCell.Height`), in `CodexBestiaryLayout.WallColumns` columns, scrolled by whole rows: the figure standing still, the kills at the lower right, the star of a boss at the upper right, the ember bar on the chosen one. The atlas shows who lives in a land with the same cells.
- **Never met is a shape.** One tone that stands off its cell, no name anywhere, `???` as the cell's tip.
- **One page for the chosen creature.** A stage with the floor of the first land known, the name, health, attack and defense, and the way of knowledge: a gauge with marks where `BestiaryTiers` opens something, and one line that says what comes next. Drops not yet known are three empty cells, so their number is not told.

- **Achievements** have a medal at the left of each row, full once earned and faded until then, a gauge that ends where its row's words may end (short of a title button), and under each group's button a gauge of how many of it are earned.

## The guild page

The page of the player's guild (Social window, `SocialGuildTab`) has one red button at most on each card and one thing to look at first. Banner: the crest, `[TAG] Name`, three facts as a light number with a muted word (rank when the guild has one, power, members with those online) and, at its end, guild chat over leave or disband, both secondary; the question that follows stays red. The day of founding and the full numbers are its tip. Under it the roster of whole rows, one's own marked with a word, then the notice on a few lines (`NoticeLines.Count`; the rest in dots and whole in its tip), the chosen member, and the invite for a rank that may. The page opens on the first other member; on oneself the card says what one's rank may do. An empty place says what is missing.

**The crest** (`GuildCrest`, `GuildCrestPainter`) is a shield of squares (`GuildCrestPainter.Columns` by `GuildCrestPainter.Rows`) lit from the upper left: one of the dark fields (`GuildCrest.Fields`) and one of the signs (`GuildCrest.Devices`), both from a stable hash of the tag alone, so every client draws the same and nothing is sent or stored. The guild list draws it at half the size and the page for a new guild from the tag typed so far.

## Bottom of the screen

The HUD under the world follows [look.md](look.md). One responsibility per type: `VitalsLayout` holds every rectangle of
the cluster, `SlotReactions` every timer of a slot, `CooldownSweep` the veil of a wait.

1. **Vitals** are one rectangle (`VitalsLayout.Width`): health and mana (`VitalsLayout.BarWidth`), a food tile and a rest tile (`VitalsLayout.TileWidth`), `VitalsLayout.Gap` apart, with
   the stamina bar under both meters. A bar is three hard bands with a bright leading edge and a notch every `MeterPainter.NotchPoints`
   (every tenth above `MeterPainter.NotchByShareAbove`).
2. **A hit** drops the health at once, shows the lost part white for a moment and shakes the bar. Under `LowHealthWarning.StartFraction` of health (until above `LowHealthWarning.StopFraction`) the rim
   and the fill beat with the screen's edge, once every `LowHealthBeat.PeriodSeconds`. Reduce Flashes drops the white and holds
   both steady; Reduce Motion drops the shake and holds them too.
3. **Tiles** fill from the bottom behind a pixel glyph. Their words are a caption above them, shown only while there is
   something to say. The cosiness level is a badge on the rest tile's corner.
4. **Hotbar** slots lie on a `HudPlate`. The selected slot lifts and carries the ember ring, rarity is a bar at the foot, the
   wear bar shows only under full durability, coloured by how worn it is (`DurabilityBarStyle.GetFill`, as the tooltip and the bag are); the shares are in `repair.json:durabilityWarning`.
5. **Answers**: a key or a click sinks the icon and rings the slot, a gain swells the icon and raises `+N`, and a skill
   ready again pops. Reduce Motion keeps a still ring; Low draws no ring and no `+N`.
6. **Cooldowns** are a clockwise veil (at most `CooldownSweep.MaxTriangles` triangles) with a quiet hand at its edge. A waiting skill slot shows
   its dimmed icon and one number, whole seconds and under one second a decimal, with no key, cost or rank; ready, it
   shows the key and the mana cost, and its ranks are in the tooltip (`SkillSlotFace`). A slot says one thing, a wait
   before a lock before a lack: short of mana or stamina, the icon is dim and a bar at its foot, in that pool's colour,
   fills towards the cost (`SkillSlotReading`). A skill ready again is white (`SlotReactions.ReadyWhiteSeconds`) before it pops; Reduce Flashes
   weakens the white and the ring (`SlotReactions.FlashShare`). The tooltip says the same facts as the page (`SkillFacts`).
7. **Chat** has no box until it is hovered or typed in ([chat.md](../social/chat.md)).

## Under the ground

In the underworld the same interface is uneasy. Nothing moves to another place and nothing says anything false.

1. **One mood.** `UnderworldSense` alone asks whether the hero is below and makes the `UnderworldMood` from that and the
   `Dread` of the hero. The skin carries it (`NineSliceUiSkin.Mood`); plates, frames and screens read it. It sets in over
   `UnderworldSense.SetInSeconds`, lets go over `UnderworldSense.LetGoSeconds` and holds while no world is there. There is
   no second palette: the mood darkens and cools the colours of `UiPalette`.
2. **Never lie.** Life, mana, food, cooldowns, items, targets, numbers and buttons are right, still and readable. Text
   keeps its colour, and the glass under it only gets darker and more closed. No false chat line, blow or moved button.
3. **Plates.** The glass is colder and darker, the hairline breaks at `MoodLines.Breaks` places and the ember line burns
   low and uneven like a coal (`MoodLines`). With dread the plates lose their colour, and the line is nearly out but for
   single cells.
4. **Edge of the screen.** Dark cells that breathe (`UnderworldMood.BreathSeconds`), under every plate and never over an
   actor, whose room a monster's rig sets. With high dread broken fingers reach in, at most `DreadEdge.FingerShare` of the screen. The low-health edge
   takes its place (`DreadEdge`).
5. **Arrival.** No banner: the name of the land comes up letter after letter out of order, stands in the upper third over
   a smear of dark and goes out like a flame, with one short line under it. Its letters are bone, not brass, not quite
   level and not equally bright (`DeepArrivalWidget`). A land is named when the hero has
   stayed in it for a moment, and again only after two minutes. The name waits behind the film of a climb. It stays over the
   hero's name plate, and the interact prompt waits until it is gone.
6. **Map, compass, clock.** The unexplored stirs at its border and sends short roots out into itself, further with more
   dread; into what was explored it reaches one cell at most (`UnknownDark`). Marks lie over it, and the way to the ascent stays true. The brass rim of the maps
   is tarnished (`MapRim`). The clock has no hour: a dark dial whose hand trembles.
7. **Portrait and death.** With high dread and no fight the portrait looks aside for a moment, a few times in an hour. At a
   death the light closes in on the hero, stays a moment and goes out (`DeathVeil`). The window has a title of its own over
   the same cause as above ground.
8. **Settings.** Reduce Motion: nothing breathes, creeps or trembles. Reduce Flashes: the ember line burns evenly and the
   letters of an arrival fade together.

Stills at 1280x720 in Vietnamese; each window has its twin from above ground.

| Land | Low dread | High dread |
| :--- | :--- | :--- |
| Glowcap Forest | ![Glowcap Forest, low dread](../screenshots/478-a-screen-that-is-afraid/deep_glow_low.png) | ![Glowcap Forest, high dread](../screenshots/478-a-screen-that-is-afraid/deep_glow_high.png) |
| Sunless Shore | ![Sunless Shore, low dread](../screenshots/478-a-screen-that-is-afraid/deep_shore_low.png) | ![Sunless Shore, high dread](../screenshots/478-a-screen-that-is-afraid/deep_shore_high.png) |
| Crystal Forest | ![Crystal Forest, low dread](../screenshots/478-a-screen-that-is-afraid/deep_crystal_low.png) | ![Crystal Forest, high dread](../screenshots/478-a-screen-that-is-afraid/deep_crystal_high.png) |
| Sea of Fire | ![Sea of Fire, low dread](../screenshots/478-a-screen-that-is-afraid/deep_fire_low.png) | ![Sea of Fire, high dread](../screenshots/478-a-screen-that-is-afraid/deep_fire_high.png) |

| Screen | Under the ground | Above ground |
| :--- | :--- | :--- |
| HUD and arrival | ![The name of a land coming up out of the dark](../screenshots/478-a-screen-that-is-afraid/deep_arrival.png) | ![The HUD above ground](../screenshots/478-a-screen-that-is-afraid/deep_surface.png) |
| World Map | ![World Map under the ground](../screenshots/478-a-screen-that-is-afraid/deep_map.png) | ![World Map above ground](../screenshots/478-a-screen-that-is-afraid/deep_surface_map.png) |
| Bag | ![Bag under the ground](../screenshots/478-a-screen-that-is-afraid/deep_bag.png) | ![Bag above ground](../screenshots/478-a-screen-that-is-afraid/deep_surface_bag.png) |
| Death screen | ![Death screen under the ground](../screenshots/478-a-screen-that-is-afraid/deep_death.png) | ![Death screen above ground](../screenshots/478-a-screen-that-is-afraid/deep_surface_death.png) |
