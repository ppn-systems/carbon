// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>Slots and cards of in-world windows (docs/art/hud-ui.md).</summary>
public static class UiSurface
{
    private const float AccentHeight = 3f;

    /// <summary>Draws a card: a faint fill without an outline.</summary>
    public static void DrawCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, UiPalette.GlassCard);
    }

    /// <summary>
    /// Draws a slot or list row. An <paramref name="empty"/> slot keeps a faint outline; rarity and selection are an
    /// <paramref name="accent"/> bar under the cell (none when its alpha is 0).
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
    }
}
