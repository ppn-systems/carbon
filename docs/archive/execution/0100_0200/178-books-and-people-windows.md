# 178 — Quest book, codex, bounty board, tower, rift, pets, world map, social and settings from the shared parts

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 175 (first push), 173
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Quests/QuestModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Quests/QuestWindowLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Quests/QuestGoalGlyph.cs`
> - `desktop/Carbon.Desktop.Hud/Codex/**`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyBoardLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyBoardModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyBoardTarget.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyExpiryText.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyTextFormatter.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyTierPalette.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyTierStyle.cs`
> - `desktop/Carbon.Desktop.Hud/Tower/TowerModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Tower/TowerWindowLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Rift/RiftModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Rift/RiftText.cs`
> - `desktop/Carbon.Desktop.Hud/Rift/RiftWindowAction.cs`
> - `desktop/Carbon.Desktop.Hud/Rift/RiftWindowLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Pets/PetText.cs`
> - `desktop/Carbon.Desktop.Hud/Pets/PetWindowLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Pets/PetWindowWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Travel/**`
> - `desktop/Carbon.Desktop.Hud/Minimap/WorldMap/**`
> - `desktop/Carbon.Desktop.Hud/Social/SocialConfirmDialog.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialConfirmKind.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialGlyphs.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialModalLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialModalState.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialPointer.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialSkinPrimitives.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialTab.cs`
> - `desktop/Carbon.Desktop.Hud/Social/SocialTimeFormatter.cs`
> - `desktop/Carbon.Desktop.Hud/Social/Tabs/**`
> - `desktop/Carbon.Desktop.Hud/Settings/**`
> - `desktop/Carbon.Desktop.Hud/Windows/QuestWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/CodexWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/BountyBoardWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/TowerWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/RiftWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/PetsWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/WaystoneWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/WorldMapWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/SocialWindow.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/SettingsWindow.cs`
> - `desktop/Carbon.Desktop/Gameplay/Bounties/**`
> - `desktop/Carbon.Desktop/Scenes/MenuSettingsScene.cs`

## Context

The windows of quests, knowledge and people are the least alike. Seen in the captures and the code: the quest book has its ember button on "Stop tracking" while "Turn in" is grey, tells goal and reward as sentences and shows of all other quests only a number (55 quests in ten chapters after prompt 129). The guild page is ruled by a large red "Disband Guild", a hovered member looks chosen, and names jump by 15 px. The world map opens with a legend over 12 % of it, the player's own marker is 11x13 px, a pin is deleted without a question, and the text counts "chunks". Settings show "On" as green tiles, the pet list draws a full brass outline and has no hover, and the bounty board can have eight ember buttons at once.

The wheel turns the codex lists the wrong way: `ScrollSlotDelta` is already +1 for down, and `CodexModalWidget.HandleScroll` turns it round again. The social lists had a similar fault, which prompt 138 has fixed. A double click on Release gives a pet away, because `PetWindowWidget` keeps its own `_releaseArmed` instead of `AskFirst`.

The prompt `window-parts` has pushed the shared parts: `ItemCell` (Small 36u, Medium 44u, Large 56u), `UiRow`, `ItemRow`, `MoneyText`, `ScrollRange`, `UiRowList`, `UiScrollBar`, `UiPager`, `UiGauge`, `UiTabStrip`, `UiChip`, `UiCheckBox`, `UiTextField`, `UiStepper`, `UiConfirmDialog`, `UiKeyCap`, `TextTip`, `TwoLineText`, `UiPixelGlyphs` and the item card. Start from that push. If a part lacks something, add it in the part in one small commit and say so in the PR. Files of `window-parts` (`HudOverlayRenderer`, `HudUiState`, `WorldGameplayScene`, `OpenWindowInput`) and HUD parts of prompt 140 use types of these windows, for example `BountyTierStyle` in the bounty tracker, `PetText` in the pet frame, `QuestGoalGlyph` in the minimap and `RiftText` in the rift panel: the members they call keep their signatures. New tests go into files of their own, so that packages that run at the same time do not meet in one file.

Units: u is one unit of the 1280x720 canvas that all layout code uses. One u is 1 px at 1280x720 and 1.25 px at 1600x900, so 44u is 55 px there; px in this prompt always means 1600x900. Colours are #RRGGBB with alpha from 0 to 255 (a20).

What must stay: undiscovered things in the codex keep their secret, and no page tells a drop rate; the quest book opened by talking is that person's dialogue; the wheel over the map zooms; Skip asks first (prompt 129), bounty abandon asks first; `LeaveConfirm` is also used by the HUD and stays; the menu draws the same settings pages (`MenuSettingsScene`), so they work in both places; rebinding a key on the controls page (`KeyCapture`, prompt 126) and the masked password fields of the account page (`SettingsAccountForm`, prompt 137) work as before; the options page still fits the smallest window, 960x540 (prompt 125).

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Hud/Settings/**`: except the mods page (`SettingsModsPage`, `SettingsModState` and what prompt 172 makes of them)
- `desktop/Carbon.Desktop.Hud/Travel/**`: comes with prompt 135
- `desktop/Carbon.Desktop.Hud/Windows/WaystoneWindow.cs`: comes with prompt 135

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

- Build these windows only from the shared parts and delete the rows, tabs, tiles, scroll code, fields, pagers and tips they replace. All use the measures of `UiMetrics` (16u at the sides and the bottom, content from 46u, 8u between cards, 12u inside a card), and hover, chosen and disabled look the same in every one of them.
- Every list scrolls with `ScrollRange` and `UiScrollBar`: the social tabs and the codex pages; `SocialModalLayout.RowAt` is deleted. The mods page of the settings and the lists of the menu scenes belong to prompt 172, which runs at the same time with the same parts; the static `MenuListScrollbar` goes with whichever of the two is merged second. The codex then turns the right way: one step of the wheel towards the player shows later rows.
- The quest book is 720x480u (900x600 px): on the left a 240u list with the chapters as muted captions, finished quests with a tick and the current one chosen, under a caption line "Quests" with "12 / 55"; later quests are not named. On the right stands the letter of the chosen quest, and a finished one can be read again but has no buttons.
- The letter has the portrait of the speaker in a 64u (80 px) box (`VectorRigRenderer.DrawPortraitRig`; no box when the book was opened with its key), the title, the wrapped words, the goal with a 4u `UiGauge` and "3 / 8", and the reward as Medium cells, `MoneyText` and the experience in words. Accept or Turn in is the only ember button and is disabled with its reason beside it until it can be used, tracking is a `UiCheckBox`, and Skip is secondary.
- Where the tower and the rift give items, the reward is Small cells with the item card and `MoneyText` instead of a sentence, a claimed one has a pixel tick, and the line that the items went to the mail stays. Floors, rules and members are `UiRow`s and the rift tier is a `UiStepper`.
- The bounty board stays 864u wide with two columns of four cards, each 412x104u (515x130 px): the rank as a 3u bar on the left and as a word, the task on two lines, a 4u goal gauge, the reward with `MoneyText`. Accept is a secondary button on every card, Abandon turns red only while it asks, and only a contract that can be handed in has an ember button, so the board has at most one accent.
- The codex keeps 940x590u and its four pages with `UiTabStrip`, `UiChip`s for the filters and `UiRow`s for the lists; the compendium is a grid of Small cells, in which an undiscovered item is an empty cell with "?". A new filter starts at the top.
- The details of an item in the codex use the content and layout of the item card, and the third drawing of the same facts in `CodexCompendiumPage` goes. Drops, ingredients and places of a monster or item are cells or rows with their card, never with a rate.
- Friends, members, invitations, blocked players and guilds are 44u `UiRow`s with a fixed 20u column for the sign of friend, rank or party, so that all names start at one x. The tab of a guild reads "Guild [RL]", and the number of people online is told once.
- "Disband guild" is a normal red button of 26u at the end of the leader's card, and "Leave guild" has the same place for members. Both ask with `UiConfirmDialog`, which replaces `SocialConfirmDialog`; `SocialSkinPrimitives` goes with it.
- The world map opens without the legend, the player's marker is 16x18u (20x23 px) with a #0F172A outline, the zoom buttons have pixel glyphs, and the side panel is there only when it has something to show. Deleting a pin asks with `AskFirst`, its name is a `UiTextField`, and the line that counts explored "chunks" goes.
- The pet list marks the active pet with the 3u ember bar instead of a brass outline and shows hover, and Release goes through `AskFirst`, so that a double click no longer gives a pet away. The waystone window of prompt 135 takes `UiRow`, `UiPager` and `UiTextField`.
- Options in the settings window are 36u `UiRow`s in the two columns they have today, with a `UiCheckBox` or the value at the right end and no green tile, and the controls page keeps its four columns with a `UiKeyCap` in each row. `LocalCheatsConfirmDialog` becomes a `UiConfirmDialog` with its long text wrapped.
- A steady frame allocates nothing, also with a row hovered: the lambdas that capture and the cut strings in the friends, guild and invitations tabs, and `WorldMapModalWidget` go. `WindowAllocationTests` covers every window of this package.
- When prompt 196 is on master, the guild window asks `GuildPermissions` of the contracts who may do what; when it is not, leave the client's rank rules where they are and list them in the pull request.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios, both languages at 1280x720 and English at 1600x900, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/books-and-people-windows/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- quest_book, quest_first, quest_elder, achievements_tab, worldmap_open, worldmap_village, worldmap_snow, social_friends, social_guild, social_no_guild, social_offers, pet_window, rift_offer, rift_room, rift_result, settings_options, settings_controls: English and Vietnamese at 1280x720, and quest_elder, social_guild and worldmap_open once more at 1600x900
- New scenarios (windows opened with the values that `window-parts` adds to `CaptureModalOpener`): codex_compendium (with a chosen item), codex_bestiary, bounty_board (one contract ready), tower_window, waystone_window, guild_disband (the question)

Tests:

- One wheel step down shows later rows and one up earlier rows in every list of this package, and stops at both ends.
- Quest book: 55 quests scroll, a later quest is never named, a finished one is read without buttons, Turn in is disabled with a reason until the goal is met; the longest words of both languages fit beside the portrait.
- Codex: an undiscovered item gives neither name nor facts, no page shows a rate, and an item's facts are the same as on its card.
- Bounty board: with eight open contracts there is no ember button; with one ready there is exactly one.
- Social: names start at the same x with and without signs; Disband and Leave need the dialog and a click or Enter on its button (`ConfirmationTests`, `SocialPanelTests`).
- World map: a pin is deleted only after the question, its name takes Vietnamese letters (`VietnameseTypingTests`), and the wheel over the map still zooms.
- Pets: a double click on Release releases nothing (`PetWindowTests`).
- Settings: every option of both languages fits its row at 1280x720, the options page fits 960x540, a key can be rebound with mouse and keyboard, all of it in the world and in the menu, and in the cheats question Tab reaches Cancel first.
- Each window with a hovered row allocates nothing in a steady frame, and the guard list in `DesktopArchitectureTests` has no file of this package left.
- Change on purpose: `HudModalLayoutCharacterizationTests`, `SingleplayerAndMultiplayerScenesTests`, `SocialListTests` and the tile rectangles in `WindowPreferencesTests` (its check that the options page fits 960x540 stays); `KeyBindingTests`, `MenuKeyboardTests` and `WindowKeyboardContractTests` stay green.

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

- Quest texts, goals and rewards (prompt 129), bounty rules (prompt 121), way finding on the map (prompt 131) and the account page (prompt 137), apart from the parts they are drawn with.
- Trackers, banners, run panels and other HUD parts (prompt 140).
- The look of the menus outside a world, except their scroll bars and the settings pages they share; the delete questions of the world and server lists stay as they are.
- New data from the server, for example portraits of guild members.
