# 39 — Audit the UI and prototype two directions for one shared window style

> **Type:** docs
> **Scope:** `desktop/hud`
> **Depends on:** none. Runs in parallel with 33, 37 and 40, which own the code under `desktop/`, `graphics/` and `Directory.Packages.props`.
> **Declared paths:**
> - `docs/art/ui-audit.md`, `docs/art/ui-audit/**`
> - `docs/README.md`

## Context

The owner wants the UI and UX to look and feel clearly better. The next features (duels, guild vault, auction house) each add a window, so a shared style should exist first. This prompt finds the problems and shows the owner two directions to choose from. A later prompt implements the choice.

## Findings

- Verified in `docs/screenshots` (which may be older than the code): the social hub, the enchanting panel, the trade window and the furnace place their titles differently, draw three kinds of close button and use different frames and corner pieces.
- Verified in the same images: a tooltip covers the rows it explains in the enchanting panel, item tooltips mix text sizes and weights, and small secondary text is hard to read at 1280x720.
- Verified: `UiPalette`, `UiMetrics`, `UiPanelStyle` and `NineSliceUiSkin` in `desktop/Carbon.Desktop.Ui/Skin` are the shared style. Several HUD widgets still build their own colours, mostly in `LuckyWheel`, `Bounties` and `Social`.
- Verified: `docs/art/menu-ui.md` binds the menus. No document binds the in-world HUD.
- Suspected: windows differ in keyboard behaviour (Esc, Tab, hotkey to close). Check in code.

## Tasks

1. Capture every HUD and menu window the client has, in English and Vietnamese, at 1280x720, and the main ones at 1920x1080.
2. Write `docs/art/ui-audit.md`: numbered problems ranked by effect on the player, each with the window, a crop, the cause in code and the proposed fix. Cover readability, consistency, information order, feedback on hover, press and refusal, tooltips, keyboard use, motion, clipping of Vietnamese text, and colour as the only signal.
3. Prototype two clearly different directions of a shared window style, each on the same two windows: the inventory and one trade or crafting window. Change the client in your working tree, capture both, and commit only the images.
4. Close with a proposed implementation split: what the shared components are, which windows move in which order, and the cost.

## Constraints

- Keep the game's identity: dark fantasy, pixel art world, vector UI without new textures. No new font and no new dependency.
- The HUD carries no explanatory text; the fix for an unclear control is not a sentence beside it.
- Wrong result to avoid: a long list of opinions. Each problem needs an image or a line of code that shows it.
- Wrong result to avoid: a prototype that raises draw calls or allocates per frame. Give `CARBON_FRAME_STATS` for each against the present window.
- Do not commit prototype code. Attach each prototype as a patch file under `docs/art/ui-audit/` only if it is under 400 lines; otherwise describe it.
- Keep the committed images under 6 MB in total.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `docs/art/ui-audit.md` lists every window captured and the ranked problems, and is linked from `docs/README.md`.
- [ ] The PR shows, side by side, the present look and both directions for the two windows.
- [ ] Frame statistics for the present look and both directions are in the PR.
- [ ] The diff holds no code outside the attached patches.

## Out of scope

- Implementing any fix, and changes to gameplay or to what a window can do.
