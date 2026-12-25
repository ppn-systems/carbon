# 296 — A menu, in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 204, 265, 270, 276
> **ADR:** none (ADR-064 keeps its screens, ADR-111 its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop/Scenes/ServerSelectScene.cs`, `ServerEntryForm.cs`, `ServerChecks.cs`, `SingleplayerWorldScene.cs`, `LocalWorldForm.cs`, `LocalWorldList.cs`, `LocalWorldRowPainter.cs`, `MenuDeleteQuestion.cs`, `MenuRowPointer.cs`, `DoubleClickTracker.cs`, `MenuFormAction.cs`, `WorldLoadingScene.cs`
> - new files under `desktop/Carbon.Desktop/Scenes/Browsing/` and `Scenes/Loading/`, `desktop/Carbon.Desktop/Menu/Browsing/` and `Menu/Launching/`
> - `desktop/Carbon.Desktop/Menu/LocalStartFailure.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/shared/HeadlessGl.cs` (only to record what a frame draws)
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (only the two values of D7)
> - Caller edits only: `Scenes/StartScene.cs`, `Scenes/LanguageScene.cs` (it uses `MenuRowPointer`), `Scenes/ServerJoinScene.cs`, `Scenes/Joining/**`, `tools/screenshots/Carbon.ScreenshotTool/MenuCaptureScenes.cs`

## Context

`ServerSelectScene` (660 lines) and `SingleplayerWorldScene` (633) are the same screen written twice: a scrolled list with hover, click and double click, a delete question, a footer of buttons with a keyboard ring, and a form in place of the list.

- Each asks `_mode != List` in layout, update, the three drawing passes and for typed characters.
- Each has its own `Pressed` helper and one `IsFocused` line per button. The rings differ in kind: numbers offset by the server count, an enum with a skip loop, and in `ServerEntryForm` and `LocalWorldForm` two more sets of numbers.
- Which server a button acts on, what may be edited or deleted, and what follows a delete, a cancel or a submit are decided between the drawing code. Deleting a world and its status words are too.
- `LocalWorldForm` says four times that an existing world changes its game mode only with cheats allowed (the `SelectedGameMode` setter, the `AllowCheatsChecked` setter, `Update`, `Submit`). Its `Update` also builds the two strings of the mode picker in every frame.
- The world list is read in the constructor and again in `Enter`.

`WorldLoadingScene` (531) holds the start of a local world (host, waiting for the sign-out before, last played, sign-in, hero, seven ways to end without a world, the cancel included, each stopping the host), the progress bar as three copies of one easing, the chunk picture and the screen. `DrawTexts` applies the outcome of the start, so drawing changes state.

The titles of the screens read "Select World", "Language", "Mods & Resource Packs", but the server list reads "CHOOSE A SERVER" / "CHỌN MÁY CHỦ" and the profile screen "HERO NAME & SKIN" / "TÊN NHÂN VẬT & SKIN".

The plan was made by reading the source; nothing was built for it. Other branches change `MenuScene`, the text fields and the tests of these scenes: take what master has when you start and after each merge.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one page at a time.** A list and each form is a page: it owns its title, band, layout, input, typed characters and three drawing passes, and says what comes next (another page, another scene, nothing). The scene holds the current page and passes the frame on; no class asks which mode it is in to draw or to hit. `BrowserMode` and `WorldScreenMode` go.
- **D2, buttons and their ring stand once.** One class holds the stops of a page in Tab order (the whole list is one stop, a hidden or disabled one is skipped), shows the focus, and answers which button was clicked or activated with Enter or Space. Both lists and both forms use it. What differs stays where it belongs: Up and Down in the server list also reach Back, the search box is a stop of the world list, Space on a chosen server joins it but on a chosen world does nothing, Enter on the empty world list opens the form of a new world, Enter submits the server form from every stop but Cancel and the world form only from its text fields and its confirm button.
- **D3, the list stands once.** Scroll range, wheel, scroll bar, hover, click, double click and the delete question over it are one class that knows nothing of servers or worlds. Each kind of row has its painter, the server row too. The play mark at the right end of a chosen world row stays a matter of the world page.
- **D4, what a list means is not drawing.** `Menu/Browsing` holds, for servers and for worlds, what is selected, what may be done with it, what delete, cancel and submit lead to and which status follows. It needs no window, batch or scene; `LocalWorldList` belongs to it, without its scroll range if D3 owns that. The list is read once per visit.
- **D5, the game mode rule stands once**, in the state of the world form. The picker's texts are built when the mode or the language changes, not in a frame.
- **D6, starting a local world is not a screen.** A class in `Menu/Launching` runs the steps, reports the phase, stops the host once for any failure or cancel and names each failure; it takes at most seven of the things it calls, not `MenuFlow`. The progress bar is one rule with three numbers per phase: the target, the pull towards it and the steady step (the last phase has no pull). The chunk picture is a painter that needs only seed, progress and rectangle. Drawing changes no state: an outcome is taken in the update.
- **D7, titles in one manner:** `login.header.server` = "Choose a Server" / "Chọn máy chủ", `profile.header` = "Hero Name & Skin" / "Tên nhân vật & skin". The three titles of the joining cards (`server_join.register_header`, `login_header`, `change_name_header`) lose their capitals in the same manner.
- **D8, nothing else changes**: pixels, words, keys, focus order, sounds, what is written to disk, what is sent, and in which frame an answer is taken (apart from D6's last sentence).

## Tasks

1. Before the split, on the old code, commit first a record that must still hold at the end. Pictures: a hash of what one frame sends to the headless device (vertices, indices, draw calls), at 1280x720 and 1920x1080 with menu motion off, a fixed time and fixed probe answers, in both languages, for: each list empty (worlds), short and scrolled, hover, each focus stop, the delete question, every form; the loading screen at several progress values and failed with a one-line and a two-line reason. Behaviour: a table of keys and clicks on each page with the next page or scene, the status, the selection and the calls to the stores (how often the world list is read is left out, D4 changes it); for the start, every outcome and a cancel in each phase with the calls to host, session and hero.
2. Tests that fail today: the update of an open world form allocates nothing in a frame that changes nothing (its drawing may: `MenuCheckbox` cuts a long note anew in every frame, and the widgets are out of scope); drawing the loading screen after the start has ended changes nothing; no title named in the context or in D7 is written all in capitals, in both languages.
3. First pull request: D4 with its tests, then D2, D3, D1, D5 and D7, each commit deleting what it replaces. Only the two title values may change the record of task 1.
4. Second pull request: D6, with tests of the start that build no scene.
5. Where the screenshot tool can run, compare `menu_server`, `menu_worlds` and `world_list` (many rows; there is no such scenario for servers), before and after.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors of the types this change makes or splits take at most seven parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it, no member that exists for one test's convenience (`CountMergedQuads` is one). Existing tests may be rewired to the new types; what they expect stays.
- These rules are the client's: nothing goes to `engine/`. No change to the wire or to a stored file.
- `MenuScene` stays as it is; an override that repeats its default goes.
- No allocation in a drawn frame beyond today's. Drawing code stays where the hot-path guard reads it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type made or touched under the declared `Scenes/` and `Menu/` paths has more than 250 lines, caller edits apart.
- [ ] `git grep -nwE "BrowserMode|WorldScreenMode" -- desktop tests tools` finds nothing (`-w`: the guild window has a `SocialGuildBrowserMode` of its own).
- [ ] `git grep -n "bool Pressed(" -- desktop/Carbon.Desktop/Scenes/ServerSelectScene.cs desktop/Carbon.Desktop/Scenes/SingleplayerWorldScene.cs desktop/Carbon.Desktop/Scenes/Browsing` finds nothing.
- [ ] `git grep -nE "LocalWorld\.|LoginAsync|Hero\.EnterAsync|TouchLastPlayed|LocalStartFailure" -- desktop/Carbon.Desktop/Scenes/WorldLoadingScene.cs` finds nothing.
- [ ] The record of task 1 did not change, apart from the pictures that show a title of D7.
- [ ] The tests of task 2 pass, and each fails with its change reverted.
- [ ] Each pull request shows types and lines before and after, the screenshots compared or why not, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `ModsScene`, `ProfileScene` (beyond its title), `LanguageScene`, `MenuSettingsScene`, `StartScene`, joining a server, `MenuScene`, `MenuFlow`, the widgets, the backdrop, new words, keys or a new look. Faults you find: list them in the pull request, do not repair them.
