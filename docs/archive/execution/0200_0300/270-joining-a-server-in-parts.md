# 270 — Joining a server, in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 204, 265, 264 (it renames the text calls in `ServerJoinView`)
> **ADR:** none (ADR-075 keeps its flow, ADR-111 its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop/Scenes/ServerJoin*.cs`, new files under `desktop/Carbon.Desktop/Scenes/Joining/`
> - new files under `desktop/Carbon.Desktop/Menu/Joining/`
> - `desktop/Carbon.Desktop.Ui/Menu/Forms/ServerJoin*.cs`
> - `tests/desktop/Carbon.Desktop.Tests/ServerJoin*.cs`, new files `Join*Tests*.cs` there, `MenuVisualLanguageTests.cs`
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (only the one dead key of D3)
> - Caller edits only: `desktop/Carbon.Desktop/Menu/HeroWorldEntry.cs`, `Scenes/WorldLoadingScene.cs`, `Scenes/ServerSelectScene.cs`, `tests/desktop/Carbon.Desktop.Tests/LoginFlowTests.cs`, `MenuFlowMemoryTests.cs` and `ProfileSceneTests.cs` there (they call `EnterAsync`), `tools/screenshots/Carbon.ScreenshotTool/MenuCaptureScenes.cs`

## Context

Prompt 204 split the menu flow: `PlayTarget`, `RememberedSignIns`, `HeroWorldEntry`, `MenuNotice`, `SignInWording`. Joining itself was not split. Use those parts.

`ServerJoinScene` (877 lines) is at once:

- the state of joining, spread over `ServerJoinForm.Mode`, five task fields of which at most one runs, `_busy`, `_autoTokenAttempted` and `_manualTokenAttempt` (together: which kind of sign-in runs), `_signedIn`, `_refusal`, `_fileWarning` and the way back from "Change Name";
- the rules of what each answer leads to, inside `CompletePending`, about 250 lines with the `try`/`catch` of four tasks;
- keyboard, mouse and typing, with `_form.Mode is Login or Register` asked again and again;
- seven tab rings, while `ServerJoinForm` holds three other orders and a `Tab` method that only tests call.

`ServerJoinView` (522 lines) switches on the mode in the height, the layout and each of three drawing passes. Login and Register repeat each other in all of them. The typed name, password, repeated password and "remember me" are held twice, in the widgets and in the form, and copied over in `RefreshFeedback` and `SubmitPrimary`. The scene loads the remembered account in the constructor and again in `Enter`. It sets button texts that the view has already set. The text `login.continue` can only reach a button that is never shown.

`ServerSelectScene`, `SingleplayerWorldScene` and `WorldLoadingScene` share little with joining beyond the parts of 204: the server's shown name (`ServerSelectScene.DisplayName`, used by the join view) and the step into the world. The latter is where a player can be hurt: "Continue as magpie" signs in as `magpie` but leaves the saved name, and `HeroWorldEntry.EnterAsync` creates a missing hero under the saved name. The account gets a hero with another name (ADR-075 D1 says they are one), or the card says `magpie` is taken when the saved name is.

The plan was made by reading the source; nothing was built for it. Other branches edit the hero's name (265 may move it out of `UiSettings`) and `HeroWorldEntry`: take what master has when you start and after each merge.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one state of joining.** A class in `Menu/Joining` holds the step the card shows, the name joined with, what is in flight, the status line and the way back. Everything that can happen is a method on it: entered, an answer arrived, submit, back, change name, continue as, forget, retry. It says what to do next: ask one thing of the server or the disk, go back to the server list, go into the world, or nothing. It needs no window, scene, batch, file or session, and it holds no `Task`. "Busy" and "which sign-in runs" follow from what is in flight; no second flag says it.
- **D2, one request at a time.** A second class carries out what D1 asks, holds the one running task and the cancel, and turns a result, an exception and a cancellation each into one answer for D1. Nobody else catches them. The revoke that nobody waits for stays outside it, and a screen that was left acts on nothing that still arrives.
- **D3, one home per fact.** A typed value is held once. The tab ring of each step, with its buttons and with or without the other remembered account, stands once; `ServerJoinForm.Tab` and its orders go. The form keeps the field rules ("reward early, punish late"). Where focus lands (a new step, a refused submit, the error card) is a rule of the form or of D1, not of the frame update. The account is loaded once per visit, when the screen is entered; a button text is set once per step; and the dead `login.continue` goes if nothing else uses it.
- **D4, one class per kind of card**: waiting, failed, change name, sign-in (Login and Register, which differ by the confirm field, the meter and their words). A card owns its title, height, rectangles, controls, clicks, typed characters and three drawing passes, so no other class asks which step it is in order to draw or hit. What all cards share (server name, Back) stands once. The scene picks the card for the step and wires input, D1 and D2.
- **D5, the server's shown name** is wording of its own, used by the server list and the card.
- **D6, the hero is made with the name the player signed in with.** `HeroWorldEntry` is told the name by both callers instead of reading it; a local world passes the saved one. A name that `CharacterNameRules` refuses still becomes the default one, decided in one place. The look still comes from the saved profile. The saved name is not changed by "Continue as".
- **D7, nothing but D6 changes.** Pixels, words, keys, tab order, what is sent, in which frame an answer is taken, what is written to disk and when.

## Tasks

1. Before the split, on the old code, tests that stay green:
   - every step of the card, with and without another remembered account and a status line: rectangles, strings, tab ring and focus, drawn through a headless recorder;
   - a table of paths, each with the calls to the session, the account file, the status line and the next step: a matching token (accepted, rejected, refused for another reason, thrown), "Continue as" in the same four, probe with each `ProfileAvailability` and unreachable and thrown, password sign-in and registration refused, `AccountExists` on registration, remember-me on, off and failing, forget with a file that cannot be written, world entry failing and name taken, Back and Escape in each step and during each request, a sign-out still running when the screen is entered. In the "Continue as" rows the account has a hero; the one without is task 2.
2. A test of D6 that fails today: "Continue as" an account with no hero creates it under that account's name. Then D6, as its own commit.
3. D1 and D2, with tests of D1 alone that cover the table of task 1. Then D3, D4 and D5, each commit deleting what it replaces.
4. Where the screenshot tool can run, compare the Login and Register captures before and after.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Constructors of the types this change makes or splits take at most seven parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it, no member that exists for one test's convenience. Existing tests may be rewired to the new types; what they expect stays.
- These rules are the client's: nothing goes to `engine/`. No change to the wire or to a stored file.
- No allocation in a drawn frame beyond today's. Drawing code stays where the hot-path guard reads it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type made or touched under `Menu/Joining`, `Scenes/Joining` or `Scenes/ServerJoin*` has more than 250 lines.
- [ ] `git grep -nE "_pending(Status|Auth|Remember|EnterWorld|Leave)|_autoTokenAttempted|_manualTokenAttempt|_busy" -- desktop/Carbon.Desktop/Scenes/ServerJoin*.cs desktop/Carbon.Desktop/Scenes/Joining desktop/Carbon.Desktop/Menu/Joining` finds nothing.
- [ ] `git grep -nE "LoginTabOrder|RegisterTabOrder|ChangeNameTabOrder|ServerSelectScene\.DisplayName" -- desktop tests` finds nothing.
- [ ] The tests of D1 build no scene, window, batch or session.
- [ ] The tests of task 1 did not change what they expect; the test of task 2 passes and fails with D6 reverted.
- [ ] The pull request shows types and lines before and after, the screenshots compared or why not, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other menu scenes beyond the caller edits, `SignInSession`, `RememberedSignIns`, `MenuScene`, the widgets, new words, keys or a new look. Faults you find: list them in the pull request, do not repair them.
