// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>Slots and cards of in-world windows (docs/art/hud-ui.md).</summary>
public static class UiSurface
{
    private const float AccentHeight = 3f;
    private const float BracketLength = 8f;
    private const float BracketThickness = 2f;

    /// <summary>Draws a card: a faint fill with a lit top edge and no outline.</summary>
    public static void DrawCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, UiPalette.GlassCard);
        skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Y, bounds.Width, 1f), UiPalette.CardLight);
    }

    /// <summary>
    /// Draws a slot or list row. An <paramref name="empty"/> slot keeps a faint outline; rarity and selection are an
    /// <paramref name="accent"/> bar under the cell (none when its alpha is 0). A hovered one gets four brackets one unit
    /// outside it, so hover is told by shape and not by the fill alone.
    /// </summary>
    public static void DrawSlot(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool empty, bool hover, ColorRgba accent = default)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, hover ? UiPalette.GlassCellHover : UiPalette.GlassCell);
        if (empty)
        {
            skin.DrawOutline(spriteBatch, in bounds, UiPalette.SlotOutline);
        }

        if (accent.A > 0)
        {
            skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Bottom - AccentHeight, bounds.Width, AccentHeight), accent);
        }

        if (hover)
        {
            DrawBrackets(spriteBatch, skin, in bounds);
        }
    }

    private static void DrawBrackets(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds)
    {
        float left = bounds.X - 1f;
        float top = bounds.Y - 1f;
        float right = bounds.Right + 1f;
        float bottom = bounds.Bottom + 1f;
        float length = MathF.Min(BracketLength, MathF.Min(right - left, bottom - top) * 0.5f);
        for (int corner = 0; corner < 4; corner++)
        {
            bool east = (corner & 1) != 0;
            bool south = (corner & 2) != 0;
            float x = east ? right - length : left;
            float y = south ? bottom - BracketThickness : top;
            skin.DrawFill(spriteBatch, new RectangleF(x, y, length, BracketThickness), UiPalette.HoverBracket);
            x = east ? right - BracketThickness : left;
            y = south ? bottom - length : top + BracketThickness;
            skin.DrawFill(spriteBatch, new RectangleF(x, y, BracketThickness, length - BracketThickness), UiPalette.HoverBracket);
        }
    }
}
