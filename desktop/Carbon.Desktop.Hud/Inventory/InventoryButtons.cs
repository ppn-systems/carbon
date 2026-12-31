// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The buttons of the inventory window: which a page offers and where, and the drawing of the signs of its title row. The
/// close cross is drawn by the window's frame; the signs exist on the bag page only.
/// </summary>
internal sealed class InventoryButtons
{
    // The order the keyboard walks them in is the order the title row is read in.
    private static readonly InventoryButton[] s_focused =
        [InventoryButton.Potentials, InventoryButton.Skills, InventoryButton.QuickStack, InventoryButton.Sort, InventoryButton.Close];

    private const float DotSide = 5f;
    private const int SignGrow = 2;

    public static bool Offers(in InventoryPage page, InventoryButton button) => button == InventoryButton.Close || page.ShowsBag;

    public static RectangleF Rect(in InventoryPage page, InventoryButton button)
    {
        PlayerModalLayout layout = page.Layout;
        return button switch
        {
            InventoryButton.Potentials => InventoryModalLayout.GetCharacterDetailsButtonRect(in layout),
            InventoryButton.Skills => InventoryModalLayout.GetSkillsButtonRect(in layout),
            InventoryButton.Sort => InventoryModalLayout.GetSortButtonRect(in layout),
            InventoryButton.QuickStack => InventoryModalLayout.GetQuickStackButtonRect(in layout),
            InventoryButton.Close or _ => UiWindowFrame.CloseRect(page.Window, layout.Scale),
        };
    }

    /// <summary>Gets whether <paramref name="mouse"/> is on <paramref name="button"/>, which the page offers.</summary>
    public static bool Hit(in InventoryPage page, InventoryButton button, Vector2 mouse) =>
        Offers(in page, button) && Rect(in page, button).Contains(mouse);

    /// <summary>Puts every button the page offers on the keyboard's ring.</summary>
    public static void CollectFocus(HudFocusTargets targets, in InventoryPage page)
    {
        ArgumentNullException.ThrowIfNull(targets);
        foreach (InventoryButton button in s_focused)
        {
            if (Offers(in page, button))
            {
                targets.Add(Rect(in page, button));
            }
        }
    }

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BagSigns signs, IWorldCombatView combat, in InventoryPage page, Vector2? mouse,
            bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(signs);
        for (InventoryButton button = InventoryButton.Potentials; button < InventoryButton.Close; button++)
        {
            if (!Offers(in page, button))
            {
                continue;
            }

            RectangleF rect = Rect(in page, button);
            BagSignState state = signs.Of(combat, button);
            UiButtonState pressed = UiButton.Resolve(in rect, mouse, pointerDown, state.Enabled);
            UiButton.Draw(spriteBatch, skin, in rect, UiButtonKind.Secondary, pressed);
            RectangleF face = UiButton.LabelRect(in rect, pressed);
            UiPixelGlyphs.Draw(spriteBatch, skin, Glyph(button), face.Center, UiButton.TextColor(pressed), SignGrow);
            if (state.Lit)
            {
                // A shape, not a colour alone: the dot says that something waits, and the tip says what.
                RectangleF dot = new(face.Right - DotSide - 1f, face.Y + 1f, DotSide, DotSide);
                skin.DrawFill(spriteBatch, new RectangleF(dot.X - 1f, dot.Y - 1f, dot.Width + 2f, dot.Height + 2f), UiPalette.TextOutline);
                skin.DrawFill(spriteBatch, in dot, button == InventoryButton.Potentials ? UiPalette.SuccessText : UiPalette.Ember);
            }
        }
    }

    private static UiPixelGlyph Glyph(InventoryButton button) => button switch
    {
        InventoryButton.Potentials => UiPixelGlyph.Potential,
        InventoryButton.Skills => UiPixelGlyph.OpenBook,
        InventoryButton.QuickStack => UiPixelGlyph.IntoChest,
        InventoryButton.Sort or InventoryButton.Close or _ => UiPixelGlyph.SortBars,
    };
}
