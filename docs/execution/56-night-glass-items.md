# 56 — Move the crafting and container windows to night glass

> **Type:** feat
> **Scope:** `desktop/hud`
> **Depends on:** 45 (carbon#346), merged
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/**`, `desktop/Carbon.Desktop.Ui/**`
> - `resources/localization/*.ini`
> - `docs/art/**`
> - `tests/desktop/**`

## Context

`docs/art/hud-ui.md` is the style ("Kính đêm") and `docs/art/ui-audit.md` lists the problems with file and line; read both first. Prompt 45 moved the inventory and trade windows and is the model.

## Findings

- Verified by the audit: problems 6 (tooltips cover what they explain), 9 (states by colour alone) and 11 (own chrome) touch these windows.
- Verified: `TooltipRenderer.cs` places the box from the mouse and does not know the hovered cell or the window.

## Tasks

1. Crafting, forge and enchant, repair, furnace, chest and player trade use the shared frame, buttons, cards and slots.
2. A tooltip is anchored to the hovered rectangle, prefers the side outside the window, stays on screen, and never covers its anchor or the other party's offer. This holds for the inventory, hotbar and trader too.
3. An unaffordable price, a missing material and an item above the player's level carry a glyph or the shortfall in text beside the colour.
4. Left over from carbon#346: the creative catalog uses only the `UiMetrics` text scales; the trade window draws every string with a width and only `UiPalette` colours; a pressed button also shifts its label by 1 px, so the state is not told by fill alone.

## Constraints

- Use the parts in `desktop/Carbon.Desktop.Ui/Skin`. Extend them only for something two windows need.
- Appearance and layout only: what a click does, and what is sent to the server, stays the same unless a task says otherwise.
- Wrong result to avoid: a click area that no longer matches what is drawn. Draw and hit-test from one rectangle.
- Wrong result to avoid: new sentences of instruction on screen.
- Draw calls and allocated bytes per frame do not rise in steady state for any window moved.
- Other prompts change other windows in parallel. Touch `HudOverlayRenderer`, `HudUiState`, `HudModalDispatcher` and the locale files only where needed, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Before and after captures of every window moved, in Vietnamese, at 1280x720, committed once and removed in the next commit.
- [ ] Tests cover the new hit areas and each fixed problem, and the PR says which were seen failing without the change.
- [ ] The PR gives draw calls and allocated bytes per frame, before and after, for the two busiest windows.
- [ ] `docs/art/hud-ui.md` names the windows that follow the rules now.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The character, social, map and settings windows, the keyboard contract, and new gameplay.
