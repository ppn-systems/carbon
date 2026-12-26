# 167 — One list of HUD parts and one owner of the open window

> **Type:** refactor
> **Scope:** `desktop`, `tests`
> **Depends on:** 166, 172 (merged)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/*.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/**`
> - `desktop/Carbon.Desktop.Hud/Elements/**`
> - `desktop/Carbon.Desktop.Abstractions/Hud/**`
> - `desktop/Carbon.Desktop.Audio/**`
> - `desktop/Carbon.Desktop/Scenes/**`
> - `desktop/Carbon.Desktop/Gameplay/**`
> - `desktop/Carbon.Desktop/CaptureHooks/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

Which window is open is written down in several places: an enum, a set of open kinds, one flag per window, seven copies of the last content for the fade, and four priority lists plus a fifth order for the mouse wheel that do not agree with each other. `HudUiState` has 768 lines and knows the drag slot of every window.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Tests first: HudModalPriorityTests runs every pair of windows and records which one is drawn, gets the click and the wheel, and closes on Escape. The pull request lists every pair that differs afterwards.
- HudWindowRegistry becomes the only writer of which window is open: Open(window), Close, CloseAll, Current, Displayed (during the fade) and Step(dt). At most one window is open, with Settings above it. Nobody else sets a flag.
- One ordered list of windows replaces the four priority lists of HudComposition and the order in OpenWindowInput, which differ from each other today. The order is that of drawing.
- With it go the enum HudModalKind, `_openModals`, the Show...Modal properties and Open... methods of HudUiState (768 lines), its seven `_last...` copies with `_repairSnapshot`, and CloseAllModals(keepSettings) with its 17 calls. A window keeps what it showed last until its fade has ended.
- What belongs to one window leaves HudUiState with it: the network id of its NPC, its tile, page, tab, drag slot, text field and scroll. HudUiState keeps only what several parts of the HUD read.
- The always-visible elements are instances in ordered lists (main, step, world read, layout, veil, notices), and the enum HudElement goes. A new element is one class and one line.
- Audio reads two facts instead of the kind (a window is open; it is the trader's). WorldSoundFrame, WorldSoundProbe and WorldSoundDirector follow.
- HudOverlayRenderer loses its pass-throughs to the forge (ForgeVfx, TryResolveForgeProtection, BeginEnchantPending, ForgeEnchantMode, PickEnchantScroll, ResolveForgeTargetSlot): callers ask ForgeWindow.
- The CARBON_OPEN_* and preview variables keep their names, because tools/screenshots uses them. Pixels, fade times and sounds stay the same, and nothing is allocated per frame.

## Tasks

1. `HudModalPriorityTests` over every pair of windows on the old code.
2. `HudWindowRegistry` as the only writer, then the one ordered list.
3. State of single windows moves into them, one window per commit.
4. The always-visible elements as instances in ordered lists; the enums go.
5. Audio reads the two facts; the pass-throughs of the renderer go.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. HudRegistrationTests, HudModalPriorityTests (extended first), WindowKeyboardContractTests, HudInputRoutingTests, WindowFrameTests, HudUiStateRulesTests, WindowAllocationTests, SoundsOfTheWorldTests.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: What a window draws. The input rules of single windows, which prompt 169 moves. desktop/Carbon.Desktop.Networking/**.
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
