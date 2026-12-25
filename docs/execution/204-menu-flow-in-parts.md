# 204 — The menu flow in parts with one job each

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** 137, 154, 173, 175, 194, 232
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `desktop/Carbon.Desktop/Menu/**`
> - `desktop/Carbon.Desktop/Scenes/**`
> - `desktop/Carbon.Desktop/Program.cs`
> - `desktop/Carbon.Desktop.Abstractions/Identity/**`
> - `desktop/Carbon.Desktop.Networking/Identity/SignInSession.cs`
> - `desktop/Carbon.Desktop.Networking/Session/ServerBusyException.cs`
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

Every menu scene holds one `MenuFlow` (`desktop/Carbon.Desktop/Menu/MenuFlow.cs`, about 530 lines, about 40 members). It has six jobs. It keeps the shared objects (session, options, camera), picks the line under the title, loads the pictures of mods, remembers sign-ins, enters the world with the last hero, and knows which server or local world was chosen. A scene that needs one of these gets all of them. The door into the world has two methods: `EnterWorldWithProfileAsync` only turns the answer of `EnterWorldFromProfileAsync` into a tuple and loses the answer that the name is taken. `WorldLoadingScene` calls the first and `ServerJoinScene` the second. Seven of the twelve constructor arguments are optional, with a replacement made inside, so a test can run with parts that the program never uses. Five test files call the constructor by hand.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `ClientModAssets` (`desktop/Carbon.Desktop/Menu`) takes `PollModAssetRefresh`, `ReloadLocalModAssets`, `ApplyEffectiveModAssets`, `ModAssetsVersion` and the one pending field that prompt 194 leaves.
- `RememberedSignIns` takes `RememberAsync`, `ChangePasswordAsync`, `SaveRememberedAsync`, `ForgetAsync`, `TryClearRemembered` and `SignOutAsync`.
- `HeroWorldEntry` has one method that enters the world with the saved hero and returns a `WorldEntryOutcome`, and `ResolveValidLook`. `WorldLoadingScene` and `ServerJoinScene` both call it. The method that gives a tuple goes, and `WorldLoadingScene` shows the same words as today.
- `PlayTarget` holds the chosen server, the local world and where the player plays (`PlayPlace`).
- `TitleSplash` holds the 16 lines under the title and which one is shown.
- `MenuFlow` keeps the shared objects, the way back to the title, leaving, the notice and `RefreshBackdrop`. It gives the new parts as properties. It has no method that only passes a call on.
- Every constructor argument is required. The class that builds `MenuFlow` today makes the parts. The tests get one builder in `tests/desktop/Carbon.Desktop.Tests/Fakes`.
- Texts and the order of awaits stay. Leaving ends before the next sign-in begins.
- The wording of a refused sign-in stands once. Prompt 194 brought `SignInWording`, but the words for a busy server also stand in `ServerBusyException.Describe` and those for a refused request in `SignInSession.DescribeSignInRejectionAsync`. One class beside `GameText` in `Carbon.Desktop.Abstractions` words both, and all three call it. The arms `SignedIn`, `Registered` and `Created` of `SignInWording`, its parameter `characterName` and the three texts `auth.signed_in`, `auth.registered` and `auth.character_created` go, because every call stands behind a refusal.
- **A local world that cannot start says why.** Two mods that own one command stop the server at start (229), and `WorldLoadingScene.DescribeStartFailure` only knows packs that were left out, so the player reads "could not start". The reason of a refused start reaches the scene with the names of both mods. This rule stands in one class that finds the reason, not in the scene.
- Prompt 194 repairs the faults of mod assets and of remembered servers. Keep its tests green.

## Tasks

1. Write first on the old code: a table of the outcomes of entering the world (hero exists, no hero, name taken, refused look, server says no) as both scenes show them; and the order of leaving and signing in again.
2. `TitleSplash`, `PlayTarget` and `ClientModAssets`.
3. `RememberedSignIns` and `HeroWorldEntry`; delete the method that gives a tuple.
4. Make all arguments required, add the builder for the tests, delete the replacements inside.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `MenuScreensTests`, `ServerJoinSceneTests` with its files for sign-in, failure and keyboard, `ProfileSceneTests`, `UiScaleTests`, `SingleplayerAndMultiplayerScenesTests`, `SessionModAssetSyncTests`, `AudioSettingsAndDirectorTests`, `ExploredMapPerServerTests`, `MenuKeyboardTests`, `LoginFlowTests`. Written first: the table of task 1.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: The conversation of signing in inside `ServerJoinScene`, the menu lists (prompt 172), the rest of `Carbon.Desktop.Networking`, every text that a player can still see.
- Beside this prompt runs 166 (features of the client session; its first pull request stays in `Carbon.Desktop.Networking`), 237 (texts) and 240 (windows).
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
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

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
