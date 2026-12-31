// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>The four corner brackets of a hovered cell, so hover is told by shape and not by the fill alone.</summary>
internal static class UiBrackets
{
    private const float Length = 8f;
    private const float Thickness = 2f;

    /// <summary>Draws the brackets one unit outside <paramref name="bounds"/> in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF outer = new(bounds.X - 1f, bounds.Y - 1f, bounds.Width + 2f, bounds.Height + 2f);
        float length = MathF.Min(Length, MathF.Min(outer.Width, outer.Height) * 0.5f);
        for (int corner = 0; corner < 4; corner++)
        {
            bool east = (corner & 1) != 0;
            bool south = (corner & 2) != 0;
            RectangleF arm = new(east ? outer.Right - length : outer.X, south ? outer.Bottom - length : outer.Y, length, length);
            skin.DrawEdge(spriteBatch, in arm, south ? UiSide.Bottom : UiSide.Top, Thickness, color);
            float thickness = UiPixelGrid.EdgePixels(Thickness, skin.PixelScale) / skin.PixelScale;
            RectangleF side = new(arm.X, south ? arm.Y : arm.Y + thickness, arm.Width, arm.Height - thickness);
            skin.DrawEdge(spriteBatch, in side, east ? UiSide.Right : UiSide.Left, Thickness, color);
        }
    }
}
