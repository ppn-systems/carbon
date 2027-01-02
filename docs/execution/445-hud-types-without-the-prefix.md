# 445 — HUD types named for what they are, without the prefix

> **Type:** refactor
> **Scope:** `app/hud`
> **Depends on:** none. Runs beside 443 (Nalix packages) and 444 (`server/`); whoever is merged second takes `master` in and resolves the few shared lines.
> **Declared paths:**
> - `app/**`
> - `desktop/**`
> - `tests/desktop/**`
> - `tests/architecture/**`
> - `tools/**`
> - `docs/art/hud-ui.md`
> - `docs/technical/**`

## Context

The owner asked whether the classes of `Carbon.App.Hud` whose name starts with `Hud` can lose it. The namespace already says it, and 940 of the 980 files there do without. In several names the prefix also hides that the rest says little: `HudOverlayRenderer` is the whole HUD and not a renderer, `HudMap` is what is known of the land.

This is a rename. No behaviour changes.

## Findings

- Verified: 38 types of the project start with `Hud` or `IHud`. About 600 C# files in the repository hold a word that starts with `Hud`, many of them tests.
- Verified: a plain removal does not always work. `Elements`, `Windows` and `Composition` are namespaces of the same project, `TwoLineText` is a class of `Carbon.App.Ui`, `MouseButton` is an enum and `GameWindow` the operating system window in the graphics layer, and `Window`, `Step`, `Surface` and `Input` say nothing alone.
- Verified: files outside C# name some of these types or files: `tools/ci/test-seconds.json` (names of test classes), the allowlists of `OwnWorldAndAloneTests`, `WideSessionPortTests` and `TestClockGuardTests`, and `docs/art/hud-ui.md`.

## The names

| Now | New |
| :--- | :--- |
| `HudBackdrop` | `WorldBackdrop` |
| `HudBarLayout` | `BottomBarLayout` |
| `HudCardColors` | `CardColors` |
| `HudColumn`, `HudColumnFit`, `HudColumnLayout`, `HudColumnMoreNote` | `RightColumn`, `RightColumnFit`, `RightColumnLayout`, `RightColumnMoreNote` |
| `HudLeftColumn` | `LeftColumn` |
| `HudComposition` | `ElementOrder` |
| `HudElements` | `ElementCatalog` |
| `HudElementPasses` | `ElementPasses` |
| `HudElementView` | `ElementView` |
| `HudFrame`, `HudStep` | `ElementFrame`, `ElementStep` |
| `HudFramePainter`, `HudFrameStepper` | `FramePainter`, `FrameStepper` |
| `HudFocusTargets` | `FocusTargets` |
| `HudInput` | `InputRouting` |
| `HudTyping` | `TypingRouting` |
| `HudMap` | `LandMap` |
| `HudMouseButton` | `ClickButton` |
| `HudPinShape` | `PinnedRecipeShape` |
| `HudTopStack` | `TopCardStack` |
| `HudTwoLineText` | `CachedTwoLineText` |
| `HudWindow` | `InGameWindow` |
| `HudWindowFrame`, `HudWindowInput`, `HudWindowRegistry` | `WindowFrame`, `WindowInput`, `WindowRegistry` |
| `HudWindows` | `WindowCatalog` |
| `HudServerWindow`, `HudViewWindow`, `HudPlayerTab` | `ServerWindow`, `ViewWindow`, `PlayerTab` |
| `HudOverlayRenderer` | `HudOverlay` |
| `HudUiState` | `HudState` |
| `HudResourceSet` | `HudResources` |

`HudOverlay`, `HudState`, `HudResources`, `HudStores`, `HudSurface` and `IHudDisplay` keep the prefix: they are the HUD as a whole, and without it the name says nothing where the scenes use it. `HudPlate`, `HudNotice`, `HudButtonPresses` and `HudTakesPress` live in other projects, where the word is the meaning; they stay too.

## Tasks

1. Rename the types as the table says, with their files, in every project, test and tool. If a name collides with another type a file needs, choose the next best name for what the type is, and list it in the PR; do not add a `using` alias.
2. Rename the test classes named after a renamed type, with their files and their keys in `tools/ci/test-seconds.json`. A test class named for the HUD as a whole keeps its name.
3. Rename fields, parameters and comments that repeat an old type name where they now mislead. Leave the rest.
4. Correct the guards' allowlists and the living documents that name an old type or file.

## Constraints

- Rename with `git mv`, so that the history follows. No type moves to another folder or namespace.
- No alias, forwarder or `[Obsolete]` shell for an old name.
- No logic, layout, number, text or resource changes. An allowlist gains no entry; entries only change their name.
- Wrong result to avoid: a replacement of the bare text `Hud` that reaches namespaces, config or locale keys, file names of the player, or the types that stay. Replace whole words, one type at a time.
- Accepted ADRs and `docs/archive/` keep the old names.
- Commit in groups that build, and push after each.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep -nwE` over the old names finds nothing outside `docs/adr/`, `docs/archive/` and `docs/execution/`.
- [ ] Only `HudOverlay`, `HudState`, `HudResources`, `HudStores`, `HudSurface` and `IHudDisplay` in `app/Carbon.App.Hud` start with `Hud` or `IHud`.
- [ ] The number of tests that run in `tests/Carbon.Desktop.Tests.slnx` is the same before and after; the PR gives both.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet build Carbon.slnx -c Release
dotnet build Carbon.slnx -c Debug
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Other prefixes in the project, such as `Chat`, `Settings` or `Minimap`.
- Moving folders, splitting classes, and the name of the project.
