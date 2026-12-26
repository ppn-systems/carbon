# 275 — A key does one thing

> **Type:** fix
> **Scope:** desktop
> **Depends on:** 257, 259, 265, 267, 276
> **ADR:** none (ADR-111 keeps its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Abstractions/Configuration/KeyBindings.cs` and the file of the keys group that 265 makes
> - `desktop/Carbon.Desktop/Input/**`, `desktop/Carbon.Desktop/Gameplay/Input/**`
> - `desktop/Carbon.Desktop/Scenes/WorldModalInputRouter.cs`
> - `desktop/Carbon.Desktop.Hud/Settings/**` (the Audio page's keyboard stops and steps), `Carbon.Desktop.Hud/HudInput.cs`, `Windows/HudFocusTargets.cs` (a stop that Enter does not press)
> - `docs/art/hud-ui.md`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - Caller edits only: `Scenes/WorldGameplayScene.cs`, `Scenes/MenuScene.cs`, `Scenes/MenuSettingsScene.cs`, `Gameplay/Parties/PartyInteraction.cs`, `Gameplay/Duels/DuelInteraction.cs`, `Gameplay/GuildWars/GuildWarInteraction.cs`, `Gameplay/PlayerTrade/PlayerTradeInteraction.cs`, `Gameplay/Treasure/TreasureInteraction.cs`, `Carbon.Desktop.Hud/Elements/**`, `Carbon.Desktop.Hud/Windows/SettingsWindow.cs`

## Context

`DesktopInputController.Poll` reads the mouse twice: once as the raw `LeftClickPressed` and `RightClickPressed`, once through the bindings as the actions. Who then owns a press is decided in pieces. `MiddleClickPressed` is withheld when an action holds the middle button. `RightButtonBound` is handed on and asked at two places in the world. For the left button nothing is asked. So an action other than Attack bound to the left button happens **and** the same press still opens an NPC's window, places a held kit or opens the build palette; a press on the hotbar selects the slot and fires the action too; a click in the bag fires a window toggle bound to that button.

What is drawn over the world takes the left button only. `WorldGameplayScene.HandleHudButtons` and `ChatInput.Route` look at `LeftClickPressed` alone, and so does the navigation banner. A right press on the banner, the treasure card, a rift or tower run card, the party frame, a duel or guild war notice, a trade invite, the player target buttons or the chat box falls through to the world: it demolishes the tile behind, or opens the palette with the hammer in hand. A middle press there pings or picks. 267 D7 closes this for the palette, status strip, hotbar, skill bar and minimap only (`PointerOverHud`), and only for the right and middle button: a left press between two hotbar slots or on the border of the skill bar still strikes (rows HotbarGap and SkillBarBorder of 267's table).

`KeyBindings.Load` sets one stored binding at a time over the defaults, and the file holds only what differs from them. A swap of two actions is two lines. If one cannot be read or bound, its action stays on its default, which the other line has taken: two actions, one key.

In a world the pause menu's volume sliders are no keyboard stop (`SettingsWindow.CollectFocus` starts the Audio page at `AudioSliderCount`), and Left and Right do nothing there; in the menu they move a slider. 265 leaves this as it is. The other stops of the pause menu were found complete.

`WorldModalInputRouter.TryHandleCreativeInventoryInput` (about 200 lines) holds the block for a carried catalog item two times, word for word: under `IsSurvivalTab` and at its end.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request. 265 and 267 move much of the code named here: build on their classes, do not remake them.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one place says whose a press is.** For each mouse button and frame, the first that applies: (1) an open window or menu under the pointer; (2) a plate drawn over the world under the pointer; (3) the action bound to the button, other than Attack on the left; (4) the button's own meaning in the world (267's lists). One class decides it once per frame, before anyone reads the input; readers see only what is theirs. No reader asks again whether a button is bound: `RightButtonBound` and the special case for the middle button go.
  - The owner is decided when the button goes down and keeps it until release, so a drag in a window or of a blueprint goes on outside it. While a window is open, a press beside it that (2) and (3) do not take still goes to that window (which may close or drop what is carried), never to the world. Enter's click on a focused control (`WindowKeyboard`) is always the window's.
  - Left and right over a window are the window's. The middle button over a window is its own only where the window uses it (the world map); otherwise its action keeps it, so that it can close what it opened. The two side buttons are never the pointer's.
  - Attack on the left button keeps today's composite click. With nothing on the left button it stays a plain click. Attack on another button strikes there, and that button loses its own meaning in the world, as today.
  - What keys do does not depend on the pointer. With no action on the right button and no window open, a right press still drops an armed build tool anywhere but on the hotbar, also over the other plates (267 D7): the one exception to (2).
- **D2, a plate says what is its own.** Every plate that takes a press answers one question, "is this point mine", from the rectangles it draws, and takes left, right and middle there; what a button does on it stays as it is (left on its buttons, right on a hotbar slot, middle on the minimap). This is 267's question "is the pointer on the HUD", widened; it stands once. A plate with nothing to press (player frame, quest, bounty and recipe trackers, clock) takes nothing, as today. A left press beside open effect details or the chat's name menu still closes them and then does what it does today. A ping bound to any mouse button still pings the place under the pointer on the minimap and the world map. A held attack does not strike over any plate.
- **D3, one binding, one action.** `KeyBindings` takes the stored entries as a whole, not one by one. A stored binding wins over a default: an action still on a default that a stored line has taken is left without a key. Of two stored lines with one binding the first in the file counts; the second, like a line that cannot be read or bound, counts as not stored, so its action has its default if that is free. After any load no two actions hold one binding. `Load` for one entry goes.
- **D4, sliders by keyboard.** In a world each volume slider is a Tab stop, and Left and Right move the focused one by the step the menu uses, through 265's one way of taking a change. The Audio page answers this for both. Enter on a slider does nothing.
- **D5, the creative catalog's input is a class of its own**, out of the router; the carried item stands there once. No behaviour changes.
- **D6, the keys come from 276**: its one event for the editing keys tells the slider's Left and Right too, in order with the letters.

## Tasks

1. Before any change, on the old code, extend 267's table of scene frames: button (left, held, right, middle, side) × what is bound to it (Attack, another action, ping, nothing) × where the pointer is (open ground, each plate, a window) → what was asked of the session and the HUD. Do the same for the creative catalog's presses on every tab, carried and empty. Green before and after, except the rows D1 and D2 change.
2. Red tests for: the swapped pair with one bad line; an action on the left button over open ground and over the hotbar; a right press on the navigation banner and on each other plate; a slider reached and moved by keys in a world.
3. D5, then D3, then D1 with D2, then D4; each its own commit that deletes the old code.
4. Update the keyboard and mouse rules in `docs/art/hud-ui.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. A list of special cases per button or per plate is not D1.
- At most seven parameters per constructor. No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation per frame in steady state. No wire, stored-form or server change; no new package or project.
- Other branches edit the files listed as caller edits: keep your edits there to the call sites and the hit test.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 2 failed before and pass now; the pull request shows their messages.
- [ ] The tables of task 1 changed only in rows that D1 and D2 name, each listed.
- [ ] `git grep -nE "RightButtonBound|\.Uses\(InputButton" -- desktop graphics tests` finds nothing outside the one class of D1.
- [ ] A test loads a swapped pair with either line broken and finds no two actions on one binding.
- [ ] `WorldModalInputRouter` has no creative catalog code, and the calls of `TryCreativeSpawnItem` for a carried item stand once each.
- [ ] No new type has more than 200 lines.
- [ ] An allocation test over frames with the pointer on a plate reports zero.
- [ ] The pull request says what a player notices and what was not run.
- [ ] No existing assertion got weaker; those on `RightButtonBound` and `MiddleClickPressed` stand for the class of D1.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New bindings or actions, the wheel, arrow keys that walk the pause menu. Faults you find: list them in the pull request, do not repair them.
