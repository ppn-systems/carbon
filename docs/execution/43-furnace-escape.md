# 43 — Close the furnace window with Escape

> **Type:** fix
> **Scope:** `desktop`
> **Depends on:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/**`
> - `desktop/Carbon.Desktop/Gameplay/**`, `desktop/Carbon.Desktop/Scenes/**`
> - `tests/desktop/**`

## Context

The UI audit (`docs/art/ui-audit.md`) found that Escape does not close the furnace window.

## Findings

- Verified: `HudUiState.CloseAllModals` clears every window except `Furnace`.
- Suspected: other paths that open or close a window (opening a second window, death, leaving the world, walking away) leave the furnace open for the same reason.

## Tasks

1. Escape closes the furnace window, and so does everything that closes the other windows.
2. A test opens every window `HudUiState` can show, closes all, and proves none stays open. It must fail when a later window is added and not cleared, without a hand-kept list if the type allows it.

## Constraints

- Closing tells the server whatever closing by the window's own button tells it, once.
- Change no layout, colour or text. The restyle of the windows is separate work.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The test of task 2 was seen failing without the fix.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other findings of the audit.
