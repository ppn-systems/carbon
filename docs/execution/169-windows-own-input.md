# 169 — A window owns its contents, its input and its reach

> **Type:** refactor
> **Scope:** `desktop`, `tests`
> **Depends on:** 167, 175 to 178 (merged)
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Windows/**`
> - `desktop/Carbon.Desktop.Hud/Trade/**`
> - `desktop/Carbon.Desktop.Hud/HudInput.cs`
> - `desktop/Carbon.Desktop.Ui/**/HeldKeyRepeat.cs`
> - `desktop/Carbon.Desktop/Gameplay/**`
> - `desktop/Carbon.Desktop/Scenes/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

A window draws itself, but others decide what it holds, what a key does in it and when it closes because the player walked away: `OpenWindowInput`, `WindowReach`, `TextEntry` and `WorldModalInputRouter` (831 lines) know every window, and `WorldGameplayScene` keeps about 15 fields for single ones. A new window means edits in all of them. Which window opens at a place is decided in two orders, one for the click and one for E.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- HudWindowInput (readonly struct in Carbon.Desktop.Hud/Windows: mouse, left pressed, held and released, right pressed, shift, wheel, confirm, tab, backspace, escape, dt) replaces HudPointer. The scene fills it from DesktopInputFrame, which the HUD project cannot see.
- HudWindow gets virtual members with an empty default: Sync(session) for its contents, HandleInput, TypeChar, CapturesText, HandleEscape and StaysOpen (its reach). A window that needs none of them overrides none.
- One commit per window, in this order: furnace, chest, guild vault, auction, mail, bounty board, repair, trader (with TradeWindowController), player trade; then the player window, forge, world map and social, which WorldModalInputRouter (831 lines) drives today. Each commit deletes its ...Interaction class or its part of the router.
- At the end OpenWindowInput, WindowReach, TextEntry and WorldModalInputRouter are gone, and WorldGameplayScene has lost its about 15 fields for single windows. What is not a window stays in Gameplay: notices of duel, party and guild war, farming, shrine, treasure card.
- The order in which windows fill their contents in a frame stays as it is today. The reach keeps its 10 px margin (StationReach.NpcPx + 10) in one shared method that each window calls with its own NPC, tile or station.
- HeldKeyRepeat (Carbon.Desktop.Ui) is the one repeat of a held key, 0.36 s and then every 0.055 s. It replaces four copies in WorldModalInputRouter, one in ChatInput and one in MenuScene.
- TradeModalWidget stops being a static class with six static text caches: TradeWindow owns an instance, and the caches become its fields.
- WindowOpener is one table from what the player stands at to the window that opens, used by the click, the E key and the prompt text. Its order is the click's. The cases where E chooses differently today (WorldInteractionInput against InteractionController) are the only change of behaviour, and the pull request lists them.
- SceneAutomation takes the CARBON_OPEN_* previews out of the scene and the interactions; the names of the variables stay.
- Faults that this change ends, each with a test: a click and E open different windows at the same place, and a click never opens the Skill Master (`WorldInteractionInput` 175-243 against `InteractionController` 323-334); the lists of windows that a chest, a trader and their siblings close by hand (`ChestInteraction` 48-55) go.
- The reach of a thing (door, chest, board, waystone, airship, mailbox, shrine) is asked from the engine's table beside `StationReach` that prompt 193 made; no number of a distance stands in the client.

## Tasks

1. Tests for the input of every window where none exists, green on the old code.
2. `HudWindowInput` and the virtual members; prompt 175 may have brought a part of them, then extend what is there.
3. One window per commit in the order of the decision; its interaction class or its part of the router goes with it.
4. `WindowOpener`, `SceneAutomation`, the end of the four central classes.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. HudInputRoutingTests, WindowKeyboardContractTests, TradeBasketTests, the tests of each window, WorldGameplaySceneInputTests, and the capture scenarios of tools/screenshots before and after.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: desktop/Carbon.Desktop.Networking/**. The rules a window asks (prices, materials, space), which prompt 161 put into the engine. Pixels.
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
