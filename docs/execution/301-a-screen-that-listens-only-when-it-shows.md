# 301 — A screen that listens only when it shows

> **Type:** fix
> **Scope:** desktop
> **Depends on:** 166 part 2, 275, 281
> **ADR:** none (ADR-058 and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/HudUiState.cs`
> - `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`
> - `desktop/Carbon.Desktop.Hud/WorldExplorationTracker.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/**`
> - `desktop/Carbon.Desktop.Hud/Elements/ToastsElement.cs` and the class of the feed it steps
> - `desktop/Carbon.Desktop.Hud/Minimap/**` or where `MinimapRadarWidget` and `MinimapOverlayPainter` stand
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Gameplay/Input/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/art/hud-ui.md` or the document that holds these rules today (a sentence each)

## Context

Three faults with one root: something on the screen is not shown, and goes on taking keys or time as if it were. Each was followed through the code on master 7827b29a.

- **The name menu of the chat.** A click on a sender's name opens it. A key (I, M) then opens a window, the menu is no longer drawn (`HudOverlayRenderer.Render` draws it only without a modal) and stays open. `RouteEscape` asks it before every window, so the first Escape seems to do nothing. After a close by the X the old menu is there again. `ChatPanelState.HasBox` counts it as an open box, so on the All tab every new line is marked as read. Prompt 275 brought `CloseMenus`, called for a mouse press only.
- **The flight to and from town** covers the whole screen until its last 0.35 s (prompt 295). No input code asks for it: a player who holds a key or clicks walks, swings, builds and drinks without seeing it, and a window opened meanwhile lies under the picture.
- **The HUD hidden with F1.** `HudOverlayRenderer.Update` returns before it looks for a change of world and before notices age. A journey made meanwhile plays its flight minutes later in the middle of the game, and notices from long ago slide in as new. A flight interrupted by F1 freezes and goes on afterwards.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1.** A window that opens closes the name menu of the chat, whichever way it opens: key, click, a trader, repair, social, settings. This stands once, where the HUD knows that a window has the screen, not at each way to open one.
- **D2.** While the flight covers the world, nothing reaches the world or the HUD: no step, no press, no hotbar or window key, no HUD button. Escape does nothing. A key held through the flight does not count as a new press afterwards; a direction still held moves the hero at once. The world is given back when the picture opens (`FlightTimeline.SweepStart`), not at its end.
- **D3.** Only input stops during the flight. The session goes on with zero movement, and so do feeds, exploration, sounds and what else a frame does. No early return from `Update`.
- **D4.** With the HUD hidden there is no flight: a change of world is noticed when it happens and passes without a film, and hiding the HUD ends a running one. So a hidden HUD never holds the input.
- **D5.** Notices grow old whether the HUD is shown or not, once a frame. What ran out while hidden is not shown later. What a player must not miss (death, a lost connection) brings the HUD back by itself today; that stays.
- **D6.** `MinimapRadarWidget.DrawGeometry` and `MinimapOverlayPainter.Draw` take `IWorldReadModel`, and the painter's type test `world is IWorldReadModel model &&` goes (a leftover of 166).

## Tasks

1. Red tests first, each failing on today's code for the reason named: the menu open, then each kind of window opened by its key, then one Escape closes the window and nothing returns; a new line on the All tab under a window stays unread; during the cover a held direction, a press, a hotbar key, a window key and a click on a HUD button do nothing, and the session was still updated each frame; the first frame after the sweep starts takes a held direction and no old press; a journey with the HUD hidden, then shown: no flight; F1 in the middle of a flight: input is free in the next frame and the flight does not go on; a notice that ran out while hidden does not appear, one that did not has only its rest left; notices with the HUD shown age once a frame.
2. D1 to D6, a commit each.
3. The sentences in the document.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): whether the world listens is one question with one answer, asked by the scene and by nobody twice. `HudOverlayRenderer` and `WorldGameplayScene` do not grow: what needs state gets a class of its own.
- No compatibility with older versions. No forwarding member, no interface with one implementation.
- No allocation per frame in steady state. Zero warnings, no suppression.
- Tests take their clock from `tests/shared`.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every test of task 1 failed before its fix and passes after it; the pull request says how each failed.
- [ ] `HudOverlayRenderer.cs` and `WorldGameplayScene.cs` have no more lines than before.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The look or length of the flight, and the hour of its light.
- Which press belongs to whom (275).
- Faults you find beside these: list them in the pull request, do not repair them.
