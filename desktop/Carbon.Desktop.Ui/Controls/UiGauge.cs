// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>A share of something as a thin bar, 4 or 8 units high.</summary>
internal static class UiGauge
{
    public const float Thin = 4f;
    public const float Thick = 8f;

    private static readonly ColorRgba s_track = new(255, 255, 255, 24);

    /// <summary>Gets the filled part: at least 2 pixels when the share is above 0.</summary>
    public static RectangleF FillRect(in RectangleF bounds, float share, float pixelScale)
    {
        float width = share <= 0f ? 0f : MathF.Min(bounds.Width, MathF.Max(2f / pixelScale, MathF.Round(bounds.Width * share * pixelScale) / pixelScale));
        return new RectangleF(bounds.X, bounds.Y, width, bounds.Height);
    }

    /// <summary>Draws the gauge in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, float share, ColorRgba fill)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, s_track);
        RectangleF filled = FillRect(in bounds, share, skin.PixelScale);
        if (filled.Width > 0f)
        {
            skin.DrawFill(spriteBatch, in filled, fill);
        }
    }
}
