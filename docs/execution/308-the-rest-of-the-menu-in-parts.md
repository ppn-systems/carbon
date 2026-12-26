# 308 — The rest of the menu, in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 296 (both pull requests), 283 (it edits the language files and many texts of the HUD; it lands first)
> **ADR:** none (ADR-064, ADR-071, ADR-074 and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop/Scenes/{MenuScene,ProfileScene,ModsScene,StartScene,DoubleClickTracker}.cs`
> - `desktop/Carbon.Desktop/Scenes/Browsing/{IMenuPage,MenuButtonRing,MenuListView,PagedMenuScene}.cs`, new files under `desktop/Carbon.Desktop/Scenes/{Browsing,Frame,Profile,Mods}/`
> - new files under `desktop/Carbon.Desktop/Menu/ModPacks/`, `desktop/Carbon.Desktop/Menu/Launching/LocalWorldStart.cs`
> - `desktop/Carbon.Desktop.Ui/Menu/Widgets/{MenuCheckbox,MenuPicker,MenuToggle}.cs`, `desktop/Carbon.Desktop.Ui/Menu/Forms/Character/CharacterStagePreview.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/{SettingsModsPage,ModPackCursor,ModPackRowStyle,ModPackColumnPainter}.cs` and one new file beside them (D5)
> - `desktop/Carbon.Desktop.Networking/Identity/**`, `desktop/Carbon.Desktop.Networking/Connection/{ServerConnection,SignInRequests}.cs`
> - `resources/localization/{en,vi}.ini` (the two values of D8)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/art/menu-ui.md` (names that moved, rule 6)
> - Caller edits only: the other files under `Scenes/` that override a member of `MenuScene`, `Scenes/Browsing/*Page.cs` (the band's bottom), `desktop/Carbon.Desktop.Networking/Session/MultiplayerSession.cs`, `MultiplayerSession.Auth.cs`, `desktop/Carbon.Desktop.Networking/World/WorldEntrySession.cs`, `tools/screenshots/Carbon.ScreenshotTool/MenuCaptureScenes.cs`

## Context

Prompt 296 made pages, one ring of buttons and one list for the server and world screens. Four types beside them still hold everything in one class.

**`MenuScene`** (576 lines) is the base of nine scenes. It binds the keyboard and repeats Backspace, keeps the fonts and the scale, draws bands, a card, the title, a header, a status line, a footer hint and the progress of a mod download. Which of these a screen has is said by a dozen virtual members, but there are only three shapes: bands (server list, world list, language, options, mods, profile), a card over a veil (joining) and nothing (title, and loading over a veil of its own). Much of it never runs:

- `FooterHint` is null everywhere, so `DrawFooter` draws nothing; five scenes override it with the same null.
- Only `StartScene` shows the title, and it overrides the title's place and the splash. So `TitleTop` and the `login.subtitle` branch of `DrawTitle` never run, and `TitleArrival`, `GetTitleTop`, `UseRandomSplashSubtitle`, `SettlePanel` and `DrawBackdropText` exist for that one screen.
- `CurrentStatusMessage` forwards `StatusMessage` for the tests, which read it in many files.

**`ProfileScene`** (541) holds the rows of the look (race, body, options: label, count, index, step, each a `switch` over the row number), the scroll of the options, the name with its feedback, saving, and the drawing. "This row is a toggle, not a picker" is asked in four loops. `DrawTexts` calls `SyncRows`, so drawing changes state. Tab walks only the name and the rows: **turn left, turn right, Randomize, Save and Cancel are never reached**, against rule 6 of `docs/art/menu-ui.md` ("every button is reached from the keyboard"). Q and E turn the figure, but nothing on the screen says so.

**`ModsScene`** (543) loads, refreshes and saves the choice of packs, says which packs were left out, opens the folder in the system, and draws. One column (header, frame, rows, bar, empty text) is written twice in it and twice more in `SettingsModsPage` of the settings window, with other measures. It has its own ring, its own `Pressed` and its own double click: 0.35 s, where `DoubleClickTracker` says 0.40 s. Its key is the pack's id alone, although a server's pack and a local one can share an id (`ModPackCursor` says so and compares the kind too).

**`SignInSession`** (603) has the same 35 lines three times (check the address, open the link, ask, keep the sign-in, tell four kinds of failure apart) for a password, a new account and a token. It also asks for the state of a name, issues and revokes remembered tokens, changes the password, lists and creates characters, picks the starter look, and stops the reconnect when the hero is entered elsewhere. `RequireAuthenticatedTcpSession` is a question about the connection; `WorldEntrySession` asks it here. The lengths 6 and 128 stand beside `PasswordRules`, which owns them. `SignInRequests` promises that "the pooled request keeps no secret", but only the token is wiped by hand; the password of a sign-in or a registration is left to the reset of the pool.

Smaller faults, all seen in the code:

- `MenuCheckbox` and `MenuPicker` (and `MenuToggle`) cut with the overload of `UiText.TruncateToWidth` that makes a new string, in every frame in which a text is too long. The cheats note is always too long: about 523 pixels in English and 494 in Vietnamese in a room of 488, so the player reads "quyền quản..". The Vietnamese note under "remember me" is about 385 in a room of 384.
- `LocalWorldStart` stops the host when the hero is refused, but does not sign out. The session keeps the local account's secret and the state "signed in" for a host that is gone. Joining a server signs out in the same case (`MenuFlow.EndSignIn`), and leaving a world does so before it stops the host (`ReturnToTitleAsync`).

The plan was made by reading the source of 296's second branch; nothing was built for it. Widths were measured with the font file, not in the client.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a menu screen says its shape once.** The shape is one value (bands with their top and bottom, card, or free, with its veil), given by the screen instead of the booleans, and one class draws it. The status line, the progress of the mod download and the typed input (characters, editing keys, repeat of Backspace, caps lock, bound on entry and released on leaving) are a class each. `MenuScene` keeps the life of the scene and the order of the passes.
- **D2, the title belongs to the title screen.** Its drawing, arrival and splash move to `StartScene`'s side as a painter of its own; the members that existed for it leave `MenuScene`. `FooterHint`, `DrawFooter`, `TitleTop`, the subtitle branch and `CurrentStatusMessage` are deleted; the tests read the status from its class (D1). `login.subtitle` stays: `TitleSplash` falls back to it.
- **D3, one page is enough for a page.** What `PagedMenuScene` does for the page that shows (make the frame, hand on input and passes, go where the step leads) becomes usable by a scene with one page; list and form stay on top of it. The page names both edges of its band. The profile and the mods screen are such pages, tested without a window.
- **D4, the profile.** The rows of the look are one class that knows label, value, count, index and step of each row and the scroll, and nothing of drawing; a row is drawn by a picker or a toggle, decided in one place. The name with its feedback and saving is another. Texts follow in the update; drawing changes nothing.
- **D5, a column of packs stands once**, in `Carbon.Desktop.Hud/Settings`, with its measures as data like `ModPackRowStyle`; the mods screen and the settings window both use it. What the choice means (load, refresh, save, what was left out, the status that follows) is a class in `Menu/ModPacks` without window or batch. Opening the folder in the system is its own small class.
- **D6, one ring, one double click.** Both pages use `MenuButtonRing`. On the profile, Tab goes: name, rows, turn left, turn right, Randomize, Save, Cancel; Enter and Space press the focused button. The screen opens as today: the ring stands on the name, but nothing is marked and the field takes no typing, Q and E turn, the first Tab goes to the race and the first Shift+Tab to the last stop, now Cancel. Enter in the name still saves, Enter and Space on a row still do nothing. `DoubleClickTracker` serves any kind of key at 0.40 s; a pack's key is its id and its kind. The mods ring stays as it is; where nothing is focused, backwards leads to the last stop (`MenuButtonRing.Move` misses it by one today).
- **D7, signing in, in parts**, all in `Networking/Identity`: one attempt to sign in (the frame of the three ways stands once; a way gives its request and what is kept for a reconnect); the state of a name; remembered tokens with the change of password, which needs them; the characters (list, names, creation, starter look); and the notice that the hero was entered elsewhere, a `SessionFeature` in the place `SignInSession` has in the order today. "Give me the link if signed in" is a member of `ServerConnection`. `SignInSession` is gone. Password lengths come from `PasswordRules`. Every pooled request that carried a password or token is wiped, also after a failure.
- **D8, notes that fit.** The three widgets draw a cut text without making a string. The two notes get words that fit: `singleplayer.hint.allow_cheats` = "Unlock commands such as /tp, /give, /time, and admin tools" / "Mở khóa các lệnh như /tp, /give, /time và quyền quản trị"; `login.remember_note` in Vietnamese = "Chỉ lưu mã đăng nhập, không lưu mật khẩu." `MenuToggle.Flip`, which only a test calls, goes with that test, and the summary that promises Space.
- **D9, a start without a world leaves nobody signed in.** When the sign-in was accepted, or was cut off before its answer, and the start ends without a world, `LocalWorldStart` signs out first (`IAuthenticationGateway.LogoutAsync`) and then stops the host, each once. A sign-out that fails is logged and the host is stopped all the same. A refused sign-in needs none.
- **D10, nothing else changes**: pixels, words, keys, focus, sounds, what is written to disk and what is sent, except what D6, D8 and D9 name.

## Tasks

1. On the old code, commit first the records that must still hold. **Pictures**, with the stage of `MenuScreensRecordTests` (both languages, 1280x720 and 1920x1080, a fixed splash): title, profile (each stop Tab reaches today, a name refused, options scrolled with a race of six options), mods (empty, many packs, search, each stop, a locked pack, packs left out), language, options, and a running mod download; the joining cards if `JoinCardTests` does not cover the frame around them. Take each after a second frame, so that the late texts of D4 do not count. **Behaviour**: a table of keys and clicks on profile and mods with status, look or choice, sounds, files written and next scene.
2. Before D7, a record against `LiveServer` and `LoopbackRelay` of all three ways to sign in: bad address, empty fields, wrong password, taken name, unreachable, busy, cancelled, a late answer; written down are the outcome, the connection's phase and what `RememberedSignIn` keeps.
3. Tests that fail today: Tab reaches every button of the profile and Enter presses each; two clicks 0.38 s apart choose a pack, and a server's pack and a local one with one id are no double click; every note of a checkbox fits its place in both languages with the shipped fonts; drawing the world form and the sign-in card with a text that is too long allocates nothing; a start whose hero is refused signs out before the host stops; the requests of a sign-in and a registration hold no password when they go back to the pool, seen by a pool that looks before it resets (`RecordingPool` of `Carbon.Host.Tests` shows how; the registry is process-wide, so the class runs in a collection without parallel tests; without a pool nothing goes back).
4. First pull request: D9, then D7. Second: D8, D1 and D2, D3, D4, D5, D6. Each part its own commit that deletes the old code.
5. Where the screenshot tool can run, compare `menu_start_out`, `menu_login`, `menu_profile`, `mods_list` and `settings_mods` in both languages before and after.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors of the types this change makes or splits take at most seven parameters. A new part takes what it calls, not `MenuFlow`; scenes may.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it. `MultiplayerSession` implements the client's interfaces as today and calls the new parts directly; it gains no file.
- Existing tests may be rewired to the new types; what they expect stays. The tables in `CharacterChangeTests` and `SessionSubscriptionTests` name the new feature.
- These rules are the client's: nothing goes to `engine/`. No change to the wire or to a stored file.
- No allocation in a drawn frame beyond today's. Drawing code stays where the hot-path guard reads it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type made or split here has more than 250 lines; `MenuScene`, `ProfileScene` and `ModsScene` are among them, `SignInSession` is gone.
- [ ] `git grep -nwE "FooterHint|UseRandomSplashSubtitle|UseFullWidthBandLayout|ShowGlobalTitle|CurrentStatusMessage" -- desktop tests docs/art` finds nothing.
- [ ] `git grep -nE "DoubleClickSeconds|bool Pressed\(" -- desktop/Carbon.Desktop/Scenes` finds nothing.
- [ ] The records of tasks 1 and 2 changed only where D6 (Tab, the buttons, the double click), D8 (the two notes) and D9 name it, each line in the commit of that decision. In `menu-screens.txt` that is the pictures of the world form and the calls of the starts D9 names; `MenuRecordStage` writes the sign-out down from D9's commit on.
- [ ] The tests of task 3 pass, and each fails with its change reverted.
- [ ] Each pull request shows types and lines before and after, the screenshots compared or why not, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `LanguageScene`, `MenuSettingsScene`, `ServerJoinScene` and the server and world pages beyond the edits above; the automatic sign-in; the other parameters of `WorldEntrySession`; `MenuFlow`; the words `ProfileStatusOutcome` carries; the backdrop; a new look, new keys or other words. Faults you find: list them in the pull request, do not repair them.
