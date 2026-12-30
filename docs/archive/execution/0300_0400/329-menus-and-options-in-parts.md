# 329 — Menus and options, in parts

> **Type:** refactor (and four small faults: D2, D5, D6, D7)
> **Scope:** desktop, engine (the choice of mod packs), tools (the picture tool)
> **Depends on:** part 1: 316, 327 pull request 2 (it makes auto the start of the quality and edits the settings); part 2: part 1, 326 (both parts)
> **ADR:** none new (a dated line each in ADR-041 for D6 and D7 and in ADR-071 for D5; ADR-064, ADR-069, ADR-074 and ADR-111 keep their rules)
> **Declared paths:**
> - Part 1: `desktop/Carbon.Desktop/Scenes/{StartScene,LanguageScene,MenuScene}.cs`, new files under `desktop/Carbon.Desktop/Scenes/{Title,Language}/` and in `desktop/Carbon.Desktop/Menu/`, `desktop/Carbon.Desktop/Scenes/Frame/TitlePainter.cs`
> - Part 1: `desktop/Carbon.Desktop.Ui/Menu/{StartMenuModel,StartMenuAction}.cs`, `desktop/Carbon.Desktop/Menu/{MenuFlow,TitleSplash}.cs`, `desktop/Carbon.Desktop/Menu/ModPacks/**`, `desktop/Carbon.Desktop/Gameplay/ModPackChoices.cs`
> - Part 1: `desktop/Carbon.Desktop.Hud/Settings/{SettingsModState,LocalModListItem,ModPackList,SettingsModsPage,SettingsModsView,SettingsDisplayRows}.cs` and new files beside them, `desktop/Carbon.Desktop.Abstractions/Configuration/{DisplaySettings,GraphicsQualityPolicy,UiSettingsStore}.cs`, one new file in `desktop/Carbon.Desktop.Abstractions/Localization/` (D2)
> - Part 1: `engine/Carbon.Configuration/Modding/{ModDiscovery,ModToggleStore,ModToggleDocument}.cs` and one new file beside them, `tests/engine/Carbon.Configuration.Tests/**`, `docs/modding/README*.md`
> - Part 2: `desktop/Carbon.Desktop.Abstractions/Configuration/DesktopOptions.cs`, new files under `desktop/Carbon.Desktop.Abstractions/Configuration/Launch/`, `desktop/Carbon.Desktop.Abstractions/Localization/GameText.cs`, `desktop/Carbon.Desktop/Program.cs`, `desktop/Carbon.Desktop/Menu/EffectiveModAssets.cs`, `desktop/Carbon.Desktop/Scenes/BootSplashScene.cs`, `tools/screenshots/Carbon.ScreenshotTool/**`
> - Both: `desktop/Carbon.Desktop/DesktopApplication.cs` (part 1: the name of the chip, D6), `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**` (file and method names in lists), `docs/art/{menu-ui,graphics-quality}.md`, `docs/adr/{ADR-041,ADR-071}*.md`, `tools/screenshots/README.md`, `tools/screenshots/scenarios.txt`
> - Caller edits only: every other file under `desktop/` and `tools/load-bots/` that takes a `DesktopOptions`, `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Scenes/Mods/**`, `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`, `ARCHITECTURE.md`, `docs/adr/{ADR-014,ADR-037,ADR-068}*.md` (names that moved)

## Context

Prompts 265, 296 and 308 made the settings groups, the pages of the menu (`IMenuPage`, `MenuPageScene`, `MenuListView`, `MenuButtonRing`) and the mods screen. Four types beside them still do everything themselves. They were read on master 76fb07d42, nothing was run.

**`DesktopOptions`** (507 lines, 59 values) is at once the values, the reader of 56 environment variables and the parsing. Text, lower-case word, switch and clamped number are each written out again for every variable.

- It holds four unrelated things: how the client reaches a server and signs in, where files lie, how the world and the window look at the start, and what the client does by itself for a picture. `MultiplayerSession` is handed the preview of the forge, `ForgeAutomation` the password.
- `CustomServerEntry` (`CARBON_DEV_SERVERS`) is read by nobody. `ScreenshotPath`, `CaptureScene`, `CaptureSubject` and `CaptureMouse` are read by the picture tool alone, whose own words already have a home, `ToolWords`.
- `CARBON_LANG` is not among them. `GameText` asks the environment for it at every `Initialize`, and `BootSplashScene` asks a second time. `EffectiveModAssets` initializes again when packs change, so a language picked in the menu falls back to the forced one there.

**`StartScene`** (388) holds the look, places and arrival of six buttons, the walk of the focus with a loop of its own beside `MenuButtonRing`, the start of a capture, the automatic sign-in with its failure, the notice of an unsaved world, and the version line. Each label is written twice, in the field and in `RefreshButtonLabels`.

**`LanguageScene`** (343) is a list of its own beside `MenuListView`: rows, bar, pointer, wheel and reveal stand twice, with the same measures. It also filters, takes a language and saves it (`SettingsDisplayRows.TakeNextLanguage` does the same again) and knows the first start. Two things differ from the other lists for a player: Space does not press Done, against rule 6 of `docs/art/menu-ui.md`; and Up or Down in the search or on Done moves a mark that is not shown, after which Enter in the search takes the first row, whatever was moved to.

**`SettingsModState`** (434) stands in the HUD and reads the disk, keeps the choice (on, off, order, unsaved, kept over a refresh), judges missing dependencies, writes the document for `mods.json`, and has `SetForTesting`.

- Reading the packs and saving the choice stand twice: `ModPackChoice` for the menu and `ModPackChoices` in a world, two names one letter apart. A third caller, `WorldGameplayScene`, loads.
- A pack with a missing dependency satisfies nobody: this rule stands in `FindMissingDependencies` and in `ModDiscovery.KeepSatisfied`. `ModDiscovery` says twice which pack is on.
- `LocalModListItem` copies `DiscoveredModEntry` through twelve parameters; its `ManifestEnabled` is read by nobody.
- **A pack that cannot be switched on.** A pack whose `mod.json` says `"enabled": false` is offered under Available. The player chooses it and it is saved into `loadOrder`. But a pack is on only if its manifest says so and it is not in `disabledMods`, so it never loads, and the next visit shows it under Available again. The summary of `ModManifest.Enabled` promises that `mods.json` can override it.

**Quality in the menus.** `MenuFlow.RefreshBackdrop` and `MenuScene.Enter` compare the saved choice with Low. On auto that is never Low, also on a machine for which `GraphicsQualityPolicy` picks Low, and `CARBON_GRAPHICS_QUALITY` is not looked at. With 327 every new player is on auto. The other way round: `DisplaySettings` used to start with High, and saving any row of the page writes the whole group, so `display.graphics_quality = high` stands in the file of every player who ever changed one. For them the choice by the machine never comes, and the file cannot say who chose High.

Not to be done again: notes that make a string each frame, buttons Tab does not reach on the profile, and a second time for a double click. 308 repaired them.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the title in parts.** The six buttons (label, place, arrival, sign, focus, drawing) are one class that answers which action was taken; it uses `MenuButtonRing`, and `StartMenuModel` goes. What the client does by itself once at the title (a capture, the automatic sign-in and what its end leads to) is another, without window or batch; starting a capture needs the `MenuFlow`, so the scene hands that step in as a call. `TitlePainter` also draws the two lines at the bottom. `StartScene` keeps the life of the screen, the notice and which scene an action opens. Left, Right, Up, Down and Tab walk as today, and a button is still named by `StartMenuAction`.
- **D2, the language is a page.** It becomes an `IMenuPage` over `MenuListView`. Which languages match, which one is marked and what leaving the first start saves is a class without drawing. Taking a language and saving it is one operation in `Carbon.Desktop.Abstractions`, called by the page and by the settings row.
  - Space presses Done and takes the marked row, but in the search it is a letter. Up and Down put the focus on the list, so Enter takes the row that is marked; Enter in a search nobody left still takes the first. Tab stops at every language, as today.
- **D3, the choice of packs in parts.** One class holds the choice and its rules and is handed what was found; it touches no disk and stays in `Carbon.Desktop.Hud/Settings`, where both windows read it. One class in `Menu/ModPacks` reads the folder, saves and reloads; the mods screen and the world both use it, each with its own way to tell a failure. In the world only the moment of saving is left. `SetForTesting`, `ToggleLocal`, the pairs by index and by id and `LocalModListItem` go: a row is the found pack and what the player and the rules made of it. No two of these names differ by one letter.
- **D4, a dependency is judged once**, by a pure function in `engine/Carbon.Configuration/Modding`: given packs and the ids that are there, which are missing for whom, until nothing more drops out. `ModDiscovery` and the choice call it. What each counts as there stays: the page also counts the packs of the server.
- **D5, whoever chose a pack has it.** `ModToggleDocument` answers whether a pack is on: not in `disabledMods`, and either on by its manifest or named in `loadOrder`. `Discover` and `DiscoverAll` ask it. The file keeps its form. This also holds for a server, whose admin named the pack in the order: say it in both READMEs and in the dated line of ADR-071.
- **D6, one quality in the menus.** `MenuFlow` answers which quality is in use, with `GraphicsQualityPolicy.Resolve` over the forced value, the choice and the name of the graphics chip; backdrop and soft shadows both ask it. The composition tells it the name once the window is loaded; no parameter is added to its constructor. A software driver now draws the Low menu, so the `menu_*` and `mods_list` scenes of the picture tool force High, or their pictures would change.
- **D7, High is chosen, not left over.** The line is called `display.quality` from now on. An old `display.graphics_quality` is an unknown line like any other: reported by number, dropped at the next save, kept in the `.bak`. No conversion. Who had chosen Low or Medium starts once on auto; the pull request says so.
- **D8, options are values, in groups.** `DesktopOptions` holds four immutable groups: server and sign-in, files, view (window, start of the world, forced quality, motion, language), and what the client does by itself for a picture. A class that needs one group takes that group, not the whole; only the composition, `MenuFlow` and the world scene hold all four.
  - One class reads a word of the environment (text, word, switch, number in a range, point, size), another builds the groups from it. Names, defaults, ranges and the silence about an unusable word stay as they are. The server's `VariableReader` refuses the start instead and is not shared.
  - The two focus tiles are one value. `CustomServerEntry` goes with its variable; the four words of the tool move to `ToolWords`.
- **D9, the environment is asked once, at the start.** The forced language is a value of the view. The start hands it to `GameText`, whose methods take no reader any more; the first start looks at that value; later changes of the packs keep the language in use. `Program` of the picture tool does the same for its sheets.
- **D10, nothing else changes**: pixels, words, keys, sounds, the order of a start, what is written and what is sent, except what D2, D5, D6, D7 and D9 name.

## Tasks

1. On the old code, records that must still hold, in the form of `MenuRestRecordTests`: for title and language a table of keys and clicks with focus, scene, sounds and saved language (each stop forward and back, Enter and Space on each, an automatic sign-in that waits, fails and succeeds, the unsaved notice, a search with one, two and no hits, the first start left by each way), and pictures of a search and of each stop in both languages. For the packs: a table of on, off, up, down, refresh with a pack gone and one new, a server's pack, two packs that need each other, with rows, warnings and the document after each step.
2. On the old code, a table over every variable of `DesktopOptions`: unset, usable, unusable, at and beyond its range, blank, with spaces, and what came out. It must pass before and after part 2; only how it reads a value changes.
3. Tests that fail today, kept with their output for the pull request:
   - Space_presses_Done_on_the_language_page; Enter_takes_the_language_that_is_marked
   - A_pack_off_by_its_manifest_loads_once_chosen, through the page, the file and a new discovery; and one in both lists stays off
   - A_menu_on_auto_is_drawn_as_the_machine_is_judged, for Low, Medium and High, and with the forced value over a saved one
   - A_quality_left_over_from_the_old_start_is_auto, with the line kept in the copy
   - A_picked_language_stays_when_packs_change, with a forced one at the start
4. Part 1, one pull request: D5, D4, D3, D2, D1, D6, D7, each its own commit that deletes the old code.
5. Part 2, one pull request: D9, then D8 group by group; the tests follow in the commit of their group.
6. Where the picture tool can run, compare `menu_start_out`, `menu_options`, `mods_list` and `settings_mods` in both languages before and after.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors of the types this change makes or splits take at most seven parameters. A new part takes what it calls, not `MenuFlow`; scenes and pages may.
- Old code goes in the commit that replaces it. No forwarding member on `DesktopOptions` for a value that moved, no `Obsolete`, no interface with one implementation, no member that exists for one test's convenience.
- No change to the wire. Of the stored forms only the one line of D7 changes.
- No allocation in a drawn frame beyond today's. No test writes into the real player data folder or reads the real environment.
- `GameTextCollectionTests` finds a change of the language by the names of methods: whatever is renamed is renamed there too, so that it still catches it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type made or split here has more than 250 lines; `StartScene`, `LanguageScene` and `DesktopOptions` are among them, `SettingsModState` is gone or holds only the choice.
- [ ] `git grep -nwE "SetForTesting|StartMenuModel|LocalModListItem|ManifestEnabled|CustomServerEntry|CARBON_DEV_SERVERS" -- desktop tests tools docs/adr docs/art` finds nothing.
- [ ] `git grep -n "GetEnvironmentVariable" -- desktop` finds only the start of the client.
- [ ] `git grep -nE "GraphicsQuality (==|!=)" -- desktop/Carbon.Desktop/Menu desktop/Carbon.Desktop/Scenes` finds nothing that reads the saved choice.
- [ ] `git grep -nE "ModDiscovery\.|ModToggleStore\." -- desktop/Carbon.Desktop.Hud desktop/Carbon.Desktop/Gameplay` finds nothing.
- [ ] The records of tasks 1 and 2 changed only where D2, D5 and D8 name it, each line in the commit of that decision; the existing pictures of `menu-rest.txt` did not change.
- [ ] The tests of task 3 pass, and each fails with its change reverted.
- [ ] Each pull request shows types and lines before and after, the pictures compared or why not, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.LoadBots.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The seventeen parameters of `MenuFlow`; `BootSplashScene` beyond D9; `MenuSettingsScene`, the server, world, profile and joining screens; the drawing of `SettingsModsPage`; `SettingsAccountForm`; `WorldPreset` and the quality in the world.
- A new look, new keys, new words, new variables, a message for an unusable variable. Faults you find: list them in the pull request, do not repair them.
