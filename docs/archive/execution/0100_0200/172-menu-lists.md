# 172 — One list, one delete question and one mod picker for the menus

> **Type:** refactor
> **Scope:** `desktop`
> **Depends on:** 118, 137, 138, 158 (merged), 175 (first push)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop/Scenes/ServerSelectScene.cs`
> - `desktop/Carbon.Desktop/Scenes/SingleplayerWorldScene.cs`
> - `desktop/Carbon.Desktop/Scenes/LocalWorldForm.cs`
> - `desktop/Carbon.Desktop/Scenes/ModsScene.cs`
> - `desktop/Carbon.Desktop/Scenes/LanguageScene.cs`
> - `desktop/Carbon.Desktop/Scenes/ServerEntryForm.cs`
> - `desktop/Carbon.Desktop/Scenes/ServerChecks.cs`
> - `desktop/Carbon.Desktop/Scenes/LocalWorldList.cs`
> - `desktop/Carbon.Desktop/Scenes/LocalWorldRowPainter.cs`
> - `desktop/Carbon.Desktop/Scenes/MenuFormAction.cs`
> - `desktop/Carbon.Desktop.Ui/Menu/Widgets/MenuListScrollbar.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/SettingsModsPage.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/SettingsModState.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/SettingsModalWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/ModPackList.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/ModPackRowPainter.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/SettingsWindow.cs`
> - `tests/desktop/Carbon.Desktop.Tests/MenuDrawTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/SingleplayerAndMultiplayerScenesTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/MenuKeyboardTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ClientFileFailureTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ModSettingsUiTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ModPackFailureTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/HiddenHudInputTests.cs`

## Context

The menus keep a list each: servers, worlds, languages, two mod lists, the mods page of the settings window and five social tabs scroll with a static helper and fields of their own; the question before deleting stands twice and has a fault in one copy; the row of a mod pack is drawn by two copies. `ServerSelectScene` and `SingleplayerWorldScene` hold fields, focus, checks, probes and drawing in one class each.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- First commit, on its own: a test that fails today, then the fault that would otherwise move along. After the delete question of ServerSelectScene the buttons Direct connect and Add stay disabled (lines 430 to 432; nothing enables them again, also not on branch 138).
- MenuDrawTests draws every mode of the list scenes on HeadlessGl (list, empty list, form, delete question) before anything moves.
- The server list, the world list, the language list, both mod lists and the mods page of the settings window use `ScrollRange`, `UiRowList` and `UiScrollBar` of prompt 175 (`desktop/Carbon.Desktop.Ui/Controls`) and draw `UiRow`s; no second scroll type is written. The static `MenuListScrollbar` goes with whichever of this prompt and 178 (social tabs) is merged second.
- The question before a server or a world is deleted is `UiConfirmDialog` of prompt 175; both lists use it, and no private copy stays.
- ServerEntryForm holds fields, focus and checks for add, edit and direct connect, as LocalWorldForm does for worlds. Both answer with one enum MenuFormAction. ServerChecks owns the probes of the servers: start, result, cancel.
- LocalWorldList (load, filter, sort, select) and LocalWorldRowPainter leave SingleplayerWorldScene.
- ModPackList (available, chosen, filter, order, locked by the server) and ModPackRowPainter (row, emblem, badges, version, warning) serve ModsScene and the mod page of the settings window, which draw the same row from two copies today. Both layouts stay. The static SettingsModsPage becomes an instance that SettingsModalWidget owns.
- Text per frame goes with the move: the version label keeps one text per row in place of one static cache for all mods (SettingsModsPage 818), and the message of an empty search is built when the search changes (ModsScene 535).
- Dead code goes: SubmitCreateWorld() without a context, ResolveSeed, _pendingLaunchWorld, TryParseAddress and the parameters overrideName and overrideAddress. The tests fill the form as a player does.
- Keys, focus order and wording stay the same. The look changes only through the shared parts; captures of every menu before and after are compared, both languages at 1280x720, with new scenarios settings_mods, world_list and language_list that hold more rows than fit.
- More faults that move along, each with a test: the `read_failed` message of the world list is cleared at once after an edit (`SingleplayerWorldScene` 585-588); the row texts of the mods page refresh only when the language changes (`SettingsModsPage` 63, `ModsScene` 449 and 518); Esc and a click outside leave the mods page of the pause menu without saving and without a word, while Done, the cross and the full-screen scene save: every way out saves; the mods page and `ModsScene` answer the keyboard (Tab, arrows, Space, Enter) like the other lists.
- `docs/art/menu-ui.md` line 12 names `ModsMenuScene`, which does not exist.

## Tasks

1. The failing tests and the faults, one commit each.
2. `MenuDrawTests` on the old code.
3. The scroll parts, then the delete question, then the forms and lists of worlds and servers, then the mod picker; captures compared after each.
4. Dead code, last.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. SingleplayerAndMultiplayerScenesTests, MenuKeyboardTests, MenuScreensTests, ClientFileFailureTests, UiScaleTests, ModSettingsUiTests, ModPackFailureTests, HiddenHudInputTests. Write first: the failing test and MenuDrawTests.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: ServerJoinScene and ServerJoinView, MenuFlow, MenuScene, ProfileScene, StartScene, the backdrop (158), HudUiState, and all colours and styles (138).
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
