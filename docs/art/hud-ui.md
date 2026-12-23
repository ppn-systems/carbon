# HUD and window style: night glass ("Kính đêm")

The rules for in-world windows and dialogs. Menus follow [menu-ui.md](menu-ui.md). The choice and the problems it answers are in [ui-audit.md](ui-audit.md). These windows follow them: the inventory, the trade window, crafting, forge and enchant, repair, furnace, chest, player trade, the character sheet and its popups, class skills, the skill master, the codex, the bounty board, the lucky wheel, social, the guild vault, the world map, and their confirm dialogs. Other windows move to them as they are changed.

The shared parts are in `desktop/Carbon.Desktop.Ui/Skin`. Use them instead of drawing chrome in a window.

## Rules

1. **Frame** (`UiWindowFrame`): a flat dark panel with a hairline edge, an ember line on top and a large left title over a hairline. No ornaments. The world behind is dimmed with `UiPalette.Scrim`.
2. **Close**: a bare cross at the top right, with a highlight on hover and press. Draw it and hit-test it from `UiWindowFrame.CloseRect`.
3. **Buttons** (`UiButton`): a flat fill, drawn over the rectangle that is clicked. Primary (ember) is the action the window is for, danger (red) destroys or removes, secondary is everything else. Every button has normal, hover, pressed and disabled. A pressed button also moves its label down by one unit (`UiButton.DrawLabel`).
4. **Disabled** is flat grey with dim text, the same for every kind. Disable a button whose action would be refused, and show the reason beside it.
5. **Cards** (`UiSurface.DrawCard`): a faint fill, no outline.
6. **Slots and rows** (`UiSurface.DrawSlot`): a faint fill. An empty slot keeps a faint outline so that slots can be counted. Rarity and selection are a bar under the cell, not a border.
7. **Text**: the three scales in `UiMetrics` only, always with a width. Check Vietnamese and 1280x720.
8. **Colour**: only `UiPalette`. No per-window copies of a palette colour.
9. **Cost**: flat fills from the skin atlas, so a window adds no texture and no draw call.
10. **Tooltips** (`TooltipPlacement`): anchored to the hovered rectangle, outside the window when there is room, always on screen, never over the anchor or the other party's offer.
11. **Lacking**: an unaffordable price, a missing material or an unmet requirement carries a red cross (`UiGlyphs.DrawLacking`) or the shortfall in words, never the colour alone.
12. **No instructions**: a window carries no sentence telling the player what to click. Use a key glyph (`[E]`), an empty-slot outline or the control itself.

## Captures

The first windows on these rules, before and after, at 1280x720: [Vietnamese](hud-ui/before-after-vi.jpg), [English](hud-ui/before-after-en.jpg).
