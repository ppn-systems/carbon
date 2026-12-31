// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>The two folded halves of the sheet, moving off the plot to both sides with their fold lit.</summary>
internal static class WorldMapUnfoldPainter
{
    private const float FoldLine = 2f;
    private const float Shadow = 6f;

    private static readonly ColorRgba s_back = new(61, 54, 47, 255);
    private static readonly ColorRgba s_fold = new(90, 79, 67, 255);
    private static readonly ColorRgba s_shadow = new(18, 22, 40, 110);

    /// <summary>Draws the halves over <paramref name="plot"/>; <paramref name="open"/> is <see cref="MapUnfold.Open"/>.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF plot, float open)
    {
        if (open >= 1f)
        {
            return;
        }

        float half = MathF.Ceiling(plot.Width * 0.5f * (1f - open));
        if (half <= FoldLine)
        {
            return;
        }

        // Each half casts a little shade onto the map it uncovers.
        float shade = MathF.Min(Shadow, plot.Width - (2f * half));
        if (shade > 0f)
        {
            skin.DrawFill(spriteBatch, new RectangleF(plot.X + half, plot.Y, shade, plot.Height), s_shadow);
            skin.DrawFill(spriteBatch, new RectangleF(plot.Right - half - shade, plot.Y, shade, plot.Height), s_shadow);
        }

        skin.DrawFill(spriteBatch, new RectangleF(plot.X, plot.Y, half, plot.Height), s_back);
        skin.DrawFill(spriteBatch, new RectangleF(plot.Right - half, plot.Y, half, plot.Height), s_back);
        skin.DrawFill(spriteBatch, new RectangleF(plot.X + half - FoldLine, plot.Y, FoldLine, plot.Height), s_fold);
        skin.DrawFill(spriteBatch, new RectangleF(plot.Right - half, plot.Y, FoldLine, plot.Height), s_fold);
    }
}
