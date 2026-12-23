# 58 — Finish the HUD, pause and dialogs, and give windows one keyboard contract

> **Type:** feat
> **Scope:** `desktop/hud`
> **Depends on:** 45 (carbon#346), merged
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/**`, `desktop/Carbon.Desktop.Ui/**`
> - `desktop/Carbon.Desktop/Gameplay/Input/**`, `desktop/Carbon.Desktop/Scenes/WorldModalInputRouter.cs`, `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`
> - `resources/localization/*.ini`
> - `docs/art/**`
> - `tests/desktop/**`

## Context

`docs/art/hud-ui.md` is the style ("Kính đêm") and `docs/art/ui-audit.md` lists the problems with file and line; read both first. Prompt 45 moved the inventory and trade windows and is the model.

## Findings

- Verified by the audit: problems 2 (clock), 3 (oxygen bar, mods page), 4 (build palette over the chat), 8 (keyboard) and 13 (pause and settings) are open.
- Verified in review of carbon#343: names on the build palette cards are cut, for example "Giá Treo V.." and "Đuốc Treo..".

## Tasks

1. The clock, oxygen bar, death screen, build palette and every remaining dialog follow the style and show their Vietnamese text whole. The palette and the chat no longer overlap.
2. The pause menu and the settings opened from it use the shared frame inside a world. The start menus keep `docs/art/menu-ui.md`.
3. One keyboard contract for every in-world window: Esc closes the top layer; a window's key toggles it; another window's key switches to it, the map included; Enter confirms a dialog, except one that destroys or spends, where it needs the button focused; Tab moves focus inside a window and locks a target only when none is open. Keys typed into a text field do nothing else.
4. The contract is written in `docs/art/hud-ui.md`, and a test holds every `HudModalKind` to it, so a new window without it fails.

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

- Rebinding keys, gamepads, and the windows of prompts 56 and 57.
