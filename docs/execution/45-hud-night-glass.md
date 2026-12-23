# 45 — Give in-world windows the shared "Kính đêm" frame, buttons and slots

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 39 (carbon#332) and 43 (carbon#336), both merged
> **Declared paths:**
> - `desktop/Carbon.Desktop.Ui/**`, `desktop/Carbon.Desktop.Hud/**`
> - `resources/localization/*.ini`
> - `docs/art/**`, `docs/README.md`
> - `tests/desktop/**`

## Context

The UI audit (`docs/art/ui-audit.md`) offers two directions. The choice is **B, "Kính đêm"**, with one change: empty slots keep a faint outline, so they can be counted. This prompt is PR 2 of the audit's plan: the shared parts, and the first two windows on them.

## Findings

- Verified: `docs/art/ui-audit/prototype.patch` draws direction B for the inventory and the trade window. It is a sketch behind an environment variable and must not be merged as it is.
- Verified: `docs/art/menu-ui.md` binds the menus only. No document binds in-world windows.
- Verified: `TradeModalWidget` ignores the gold balance when it decides whether Buy is enabled; `InventoryConfirmDialog` draws a destructive confirm in the green confirm colour; pressed states exist only in `MenuButton`.

## Tasks

1. Shared window frame, button (normal, hover, pressed, disabled, primary, danger), close button, slot and card in `Carbon.Desktop.Ui/Skin`. What is drawn and what is clickable come from the same rectangle.
2. The inventory and trade windows, and the inventory and social confirm dialogs, use them. Audit problems 5 and 7 are gone, and 10 and 11 for these windows. The inventory's close button works.
3. A HUD style guide in `docs/art/` states the rules of direction B for the windows that follow, briefly, and is linked from `docs/README.md`. The prototype patch is removed.
4. Tests for the button states, for a Buy that is refused by the client when the total exceeds the balance, and for the close button.

## Constraints

- No new texture, font or dependency. No more draw calls or allocated bytes per frame than now in the audit's two measured windows.
- Text uses the three `UiMetrics` scales, always with a width. Check every changed window in Vietnamese and at 1280x720.
- Wrong result to avoid: a second palette or per-window colours. New colours go to `UiPalette`, and the old ones that no window uses any more go away.
- Leave the other windows as they are. Prompts 42 and 44 add new windows in parallel; do not edit theirs.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR shows before and after captures of both windows and both dialogs, in Vietnamese and English.
- [ ] The PR has the frame statistics of the audit for both windows, before and after.
- [ ] The tests of task 4 pass and were seen failing without the change.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other windows, tooltip placement, the pause menu and the keyboard contract (later PRs of the audit's plan).
