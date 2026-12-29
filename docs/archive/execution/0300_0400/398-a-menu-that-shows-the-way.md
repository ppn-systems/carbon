# 398 — A menu that shows the way

> **Type:** `feat`
> **Scope:** a menu that shows the way
> **Depends on:** nothing
> **Declared paths:** `desktop/Carbon.Desktop/`, `desktop/Carbon.Desktop.Ui/`, `resources/localization/`, `tests/desktop/`, `tools/screenshots/`, `docs/art/`

## Context

The owner asks for a better UI and UX, and for more beautiful and more detailed pictures. What follows was seen at master f1ee48c04 in captures of the running game at 1280x720 (scenario name and pixel box in brackets), enlarged where it was small.

## Decisions

- **D0, the measure.** The rules of [look.md](../art/look.md), [hud-ui.md](../art/hud-ui.md) and [menu-ui.md](../art/menu-ui.md) hold: shared parts before new ones, one clear action, sharp text. The numbers are a start: build it, look at it in both languages, at 1280x720 and at a large window, and change it until it is clear and beautiful.
- What the player may do does not change, only what they see and how fast they understand it. No allocation a frame in the steady state. Mouse and keyboard reach everything that they reach today.

### D1, Empty world list has no next step: the ember button is missing and seven buttons are dead

- **Seen:** menu/menu_worlds.png. A 720x72 box at (280,118)-(1000,190) holds one grey line. 'Play Selected World' (280,606)-(634,642) is disabled grey. 'Create New World' (646,606)-(1000,642) is plain secondary glass. Edit, Delete, Re-Create, Back Up and Open Folder (280-878 x 648-682) are all greyed. About 400 px between them is empty.
- **Why:** This is the second screen a new player ever sees (Singleplayer, then here). The one thing to do looks no more important than 'Back'.
- **Do:** When the list is empty, set _create.Style = Primary (ember) and give it the focus. Hide the five row actions and keep Back. Make the box 720x220, centred in the band. Put a 96 px emblem in it built from cells, such as the balloon from the flight or MenuEmblems.DrawWorldEmblem, with the existing 'singleplayer.empty' line under it in TextPrimary and a 240x40 Create button inside the box. No new strings are needed.
- **Where:** `WorldFooter.cs`, `WorldListPage.cs`, `WorldRows.cs`

### D2, A new player is never led to the hero creator; its only door is an unlabelled head icon

- **Seen:** menu/menu_start_out.png. A 44x44 head icon at (870,444)-(914,486) and a globe at (366,444)-(410,486) have no words. StartScene.Run opens ProfileScene only from that icon. HeroProfile.DefaultName is 'adventurer', and menu_profile.png shows it pre-filled. The path from start to play is Singleplayer, Create New World, Create & Play: three clicks, none of which mentions the hero. Multiplayer does ask for a name when it is the default (JoinState.IsDefaultName), single player does not.
- **Why:** The player can spend hours as the default male 'adventurer' and never learn that name, body, hair and eyes can be chosen.
- **Do:** In TitleButtons, under or beside the icons, draw a caption on hover or focus with the existing keys 'profile.header' and 'language.header' (caption font, TextWarm, 4 px gap). Better: replace the bare profile square with a 190x44 chip holding the hero's face through InterfaceArt and the hero's name. While the name is still DefaultName, give that chip a 3 px ember bar on its left and always show the 'profile.header' caption.
- **Where:** `TitleButtons.cs`, `StartScene.cs`

### D3, Hair tone, eye and skin colours are chosen by word only

- **Seen:** menu/menu_profile.png and creator_female.png. Rows at (600,386)-(1000,496) read 'TONE: RAVEN 1/4', 'EYES: COBALT 1/4', 'SKIN: FAIR 1/4' with no colour shown. The card has about 60 px free below (600,500)-(1000,558). The eyes are a few pixels on a figure that faces away on one of the four turns.
- **Why:** The player must click through all four to learn what exists, and 'Cobalt' or 'Mystic' does not say what colour that is.
- **Do:** For every option whose choices carry 'colors' in races.json, draw one 14x14 swatch per choice, 4 px apart, right of the label and left of the '1/4' index. Fill with colors[0] and a 3 px top band of colors[1] when present, with a 1 px #141824 outline. Put the 2 px ember ring on the chosen one and let a click pick it. The arrows and the keyboard stay as they are.
- **Where:** `LookRowControls.cs`, `LookRows.cs`, `MenuPicker.cs`

### D4, World rows look alike and carry technical noise

- **Seen:** menu/world_list.png and world_ended.png, rows (280,118)-(1000,528). The 56x56 thumbnails are a generic sun-and-lake emblem picked by hashing the seed (MenuEmblems.DrawWorldEmblem), so worlds 1, 3 and 5 look the same. Each row also shows the folder id 'sample-world-1' and 'Seed: 1001'. The create page already draws the real land map with the landing mark (menu_world_new.png, (936,122)-(1260,446)).
- **Why:** A player with several worlds tells them apart only by name. The picture promises a place that is not there.
- **Do:** Use a 56x56 thumbnail of the real land, from the same LandPictureArtist as the create page, built on its worker and cached per seed, with the current emblem until it is ready. Remove the folder id from the row (Open Folder reaches it). Keep the seed on the third line in the current muted colour.
- **Where:** `LocalWorldRowPainter.cs`, `WorldRows.cs`, `LandPictureArtist.cs`

### D5, Create and Rename World pages are lopsided, with the map jammed against the right edge

- **Seen:** menu/menu_world_new.png, menu_world_edit.png and world_form.png. The form is centred at x 380-900. The map plate is at 931-1265, 15 px from the window edge. x 0-375 is empty. The heading is centred over the form only, so the whole page reads as shifted right.
- **Why:** The nicest thing on the page, the land the player is about to enter, looks like an overflow panel.
- **Do:** In WorldFormPage.Layout, when the map is shown, centre the pair: form 520 + gap 32 + map plate 336 = 888, so fx = (1280-888)/2 = 196 and the map starts at 748. Keep the footer buttons under the form and the centred layout when there is no room for the map.
- **Where:** `WorldFormPage.cs`, `LandPicturePanel.cs`

### D6, Page headings are blurry from a 1.15 text scale

- **Seen:** Crop of menu/world_rules.png (540,14)-(740,50) at 6x: 'World Rules' has soft, uneven strokes. The same soft heading is on Select World, Options, Create New World and Hero Name & Skin. MenuShapePainter.DrawHeading draws bands headings at 1.15f, against menu-ui.md rule 2 (integer steps only, headings at the plain size).
- **Why:** The first line of every menu page is the least crisp text on it, small and weak over a wide screen.
- **Do:** Draw at 1.0f with a face baked at heading size (pass GameFontSet.Display if it is baked larger than the Ui face). Add the diamond rule that cards already have: a 160x1 line in MenuPalette.Divider with a 4 px BorderActive diamond, at y 52. The same 1.15f is in WorldLoadingScene, WorldExit and UnsavedWorldDialog.
- **Where:** `MenuShapePainter.cs`, `MenuScene.cs`

### D7, Sign-in and register cards: the read-only account line looks like a text field, and the note crowds the buttons

- **Seen:** menu/menu_login.png (432,289)-(733,323) and menu_register.png (432,245)-(733,279). 'Account: hero' and 'New hero: hero' sit in the same bordered inset as the password fields below. 'Keeps a sign-in token here, never your password.' ends at about y 468 (register 512), and Back and the primary button start at 473 (517), a 5 px gap.
- **Why:** Players click the line and try to type their account name in it, and nothing happens. The bottom of the card looks squeezed.
- **Do:** In IdentityStrip, drop DrawInset. Draw a 24 px hero face or the Character field icon, then the line in TextWarm, on the bare card with a 1 px MenuPalette.Divider under it, and keep 'Change name' at the right. In SignInJoinCard.Place, change y += 54f to y += 64f and add 10 to ContentHeight.
- **Where:** `IdentityStrip.cs`, `SignInJoinCard.cs`

### D8, World search field wears the language globe

- **Seen:** menu/world_list.png and menu_worlds.png: 'Search worlds...' at (400,54)-(880,92) has a globe at about (415,73). The same globe means Language on the title screen (menu_start_out.png (394,466)). WorldListPage sets Icon = MenuFieldIcon.Globe.
- **Why:** The same sign means two things, and the field does not read as a search box at a glance. The mods search box has no sign at all.
- **Do:** Add MenuFieldIcon.Search: a magnifier with a ring of radius 5 px, 2 px thick, and a 5 px handle down-right, in MenuPalette.Icon. Use it for the world search and the pack search.
- **Where:** `MenuFieldIcon.cs`, `MenuIcons.cs`, `WorldListPage.cs`, `ModsControls.cs`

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

The page of servers and the LAN window (375). One hero a player in a world, as today: no list of heroes. Windows inside the game (397). Faults you find: list them in the pull request, do not repair them.
