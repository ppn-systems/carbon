# 265 — Settings that are one thing

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 204
> **ADR:** none new (a dated update line in ADR-074 D1; ADR-111 keeps its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Abstractions/Configuration/UiSettings*.cs`, `.../WindowPreferences.cs`, `.../CharacterMarks.cs`, `.../PlayerIniFile.cs` (reading and writing line by line; accounts and servers keep their way), new files beside them for settings and for the hero's file
> - `desktop/Carbon.Desktop.Hud/Settings/**`, `desktop/Carbon.Desktop.Hud/Windows/SettingsWindow.cs`, `desktop/Carbon.Desktop.Hud/Elements/TrainingWatch.cs`
> - `desktop/Carbon.Desktop/Scenes/MenuSettingsScene.cs`, new files under `desktop/Carbon.Desktop/Menu/` for what a change does (`Carbon.Desktop.Hud` references neither the audio project nor the menu)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/adr/ADR-074-profile-first-skin-and-direct-world-entry.md`, `docs/progression.md`, `docs/art/hud-ui.md`, `docs/art/menu-ui.md`
> - Caller edits only: the other scenes, `desktop/Carbon.Desktop/Menu/**` (with 204, `HeroWorldEntry` reads the hero there), `DesktopApplication`, `WindowPreferenceBinding`, `GameplayHotkeyRouter`, `WorldModalInputRouter`, `TextEntry`, `HudOverlayRenderer` and the HUD elements and windows that read a setting, `GameAudio`, `ForgeSheen`, `tools/screenshots/Carbon.ScreenshotTool/**`, `tests/architecture/Carbon.Architecture.Tests/GameTextCollectionTests.cs`

## Context

`UiSettings` (504 lines) is one bag: language, display, comfort, audio, key bindings, the hero's name and look, favourites, pinned recipes and pending trainings. It parses and writes each of them by hand, holds three facts that are not stored (`EffectiveGraphicsQuality`, `SourcePath`, `MissedFile`), and forwards to `UiSettingsStore`. Its rules stand in pieces: a volume is clamped on load, in `StepSlider`, in `SliderValueAt` and in the drawing, but not by the property; the camera zoom's 0..2 is written in the load, in `NextCameraZoomPreset` and in `ZoomLabelKey`.

`SettingsModalWidget` (749 lines) is the game menu, the frame of five pages, the leave question, key capture and fifteen `Get…RectForTesting` members. `HandleClick`, `DrawSkin` and `DrawText` each have an older overload that takes loose flags. The kind of page is switched on again in each of click, skin, text, `FocusCount` and `FocusRect`, and `SettingsWindow.CollectFocus` is a second list of the same keyboard stops. A row of the Options page is described by three switches over `SettingsOptionId`; a row of the Audio page by bare indexes 0..9 in five places.

`MenuSettingsScene` (497 lines) shows the same pages through the widget, with its own enum of them, its own focus stops, and four hub tiles (zoom, graphics, UI scale, pixel art) that cycle, save and apply apart from the rows that do the same. What a change does is answered in several places: `ApplyChangedSettings` in the menu; in a world `Audio.Apply` on every frame the pause menu is open, the UI scale in `SettingsWindow`, the zoom in `WorldModalInputRouter`.

The two ways differ for a player. In the menu a volume slider can be dragged and moved with Left and Right. In a world it only jumps to where it is clicked: `WorldModalInputRouter.HandleSettingsModalClick` returns unless the button was just pressed. And in the menu, Escape while a slider is held leaves the page before the release is seen, so the dragged volume is heard but not written until a page is opened again or something else is saved.

The file is `settings.ini` with sections. `PlayerIniFile` skips what it cannot read and keeps a `.bak`. But one broken section header loses every key under it, and a value that cannot be used (`music_volume = loud`) is replaced by the default on the next save, with no message and no copy. A value that ends in a single backslash takes the next line with it. `WindowPreferences.Save` reads the whole file into a new `UiSettings` and writes it back.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, groups with their own rules.** General (language), display (with comfort), audio, keys. Each keeps itself valid on every change (a volume 0..100, the zoom steps, the offered UI and pixel scales), says what the next choice is, and reads and writes its own entries. A rule stands in its group only. These are client rules: nothing goes to `engine/`. The window preferences stay a group that only the window writes.
- **D2, the hero is not a setting.** Name and look, and per character id the favourites, pinned recipes and pending trainings, move to the hero's own file, `heroes.ini`, with its own type. `CharacterMarks` and `TrainingWatch` talk to it, not to settings. No reading of the old sections of `settings.ini`.
- **D3, one line, one fact.** Both files have one full key per line and no section headers (`audio.master_volume = 80`). No line can take another with it, also a line that ends in a backslash or looks like a section header. `IniDocument` read as a whole cannot promise that and its grammar stays, so these two files are parsed one line at a time with it; of two lines with one key the first counts. A second line of a key and a section header are unusable lines too. A line with an unknown key or a value that cannot be used is reported by file and line number and keeps the `.bak`, as `PlayerIniFile` does for unreadable lines. Saving a group replaces the lines of that group and leaves every other usable line as it stands in the file; unusable lines go with that save and stand in the copy. So no group, the window included, writes another from its own memory or from a default. A file that could not be opened is still not written over without a copy.
- **D4, one class per page**, used by the menu scene and the pause window alike: game menu (in a world only), Display, Audio, Controls, Mods, Account. A page knows its frame size, its rows, its hit test, its keyboard stops and its drawing. The widget, if one is left, only holds which page is open. A row is described once (label, kind, value, what a press does) and the hub tiles of the menu use the same description. The menu scene's own enum of pages goes.
- **D5, a change is taken once.** Changing, saving and telling the game (audio, UI scale and fonts, key names, zoom, backdrop) happen in one place for both ways. No page calls `Save` itself, and no frame applies the audio again when nothing changed. The graphics quality in use is not a setting: it lives where the renderer's result is published, and settings keeps only the choice. What asks for the next choice on Auto hands in the quality in use. In the menu no world renderer runs, and Auto counts as High there, as today.
- **D6, sliders work the same.** In a world a held volume slider follows the pointer, as in the menu. A drag writes the file one time when it ends, whether by release, Escape, a page change or the window closing (another window's key, a hidden HUD, death, leaving the world). Arrow keys on a slider in a world stay as they are.
- **D7, pixels, texts and key stops stay the same** apart from D6. Allocation in a drawn frame does not grow.

## Tasks

1. Before the split, on the old code, tests that stay green: for every page, menu and world, singleplayer and server, in a run and not, the rectangles, strings and keyboard stops; a click on every row and hub tile with what then changed (setting, window, returned action). A screenshot of each page where the screenshot tool can run, to compare after.
2. Tests that fail today: D6's drag in a world, D6's Escape during a drag, and for D3 a broken line of every kind in each file, which loses that one fact only and keeps the copy.
3. D1 and D3 with table tests for each group's rules, then D2. The commit that moves a fact deletes its old home.
4. D4 and D5, a page at a time, each its own commit. Then D6.
5. Update `GameTextCollectionTests` so that it still catches a test that presses the language button, and the four documents.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors of the types this change makes or splits take at most seven parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it, no member that exists for one test's convenience.
- No compatibility with the old files. No change to the wire or to anything the server stores.
- No test writes into the real player data folder through the hero's file.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched under `Hud/Settings`, the menu settings scene or the settings and hero files has more than 250 lines, apart from `SettingsModsPage`, `SettingsAccountForm`, `SettingsModState` and `ModPackRowPainter`, whose insides are out of scope and which do not grow by more than being a page needs; `UiSettings`, if the name stays, holds only the groups.
- [ ] `git grep -nE "RectForTesting" -- desktop/Carbon.Desktop.Hud/Settings` finds nothing.
- [ ] `git grep -nE "FavoriteItems|PinnedRecipes|PendingTrainings|CharacterAppearance" -- desktop/Carbon.Desktop.Abstractions/Configuration` finds nothing in `UiSettings*.cs` or in a file of a settings group.
- [ ] The tests of task 1 did not change what they expect; screenshots compared, or the reason they were not.
- [ ] The tests of task 2 pass, and each fails with its change reverted.
- [ ] The pull request shows types and lines before and after, says that favourites, pins, look and settings start fresh, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New settings, new looks of a page, arrow keys in the pause menu, the insides of the Mods page and the Account form beyond being a page, `ModsScene`, the files of accounts and servers, `IniDocument`'s grammar. Faults you find: list them in the pull request, do not repair them.
