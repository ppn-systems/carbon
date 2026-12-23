# 57 — Move the character, social and map windows to night glass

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

- Verified by the audit: problems 2 (Vietnamese text cut or under buttons), 3 (text too small or faint), 9 (states by colour alone), 11 (own chrome) and 12 (sentences of instruction) touch these windows.
- Verified: carbon#342 (guild vault) and carbon#345 (duels) add windows and buttons to the social side. Merge them first if they are on `master`.

## Tasks

1. Character, skills, skill master, codex, bounty board, lucky wheel, social, guild vault and world map use the shared frame, buttons, cards and slots.
2. No Vietnamese or English text in these windows is cut or runs under a control. Where a cut cannot be avoided, the full text is in a tooltip.
3. No text is below `UiMetrics.CaptionScale`.
4. An unmet requirement carries a glyph or the shortfall in text beside the colour.
5. The instruction sentences the audit names under problem 12 are gone or replaced by a key glyph.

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

- The crafting and container windows, settings, the keyboard contract, and new gameplay.
