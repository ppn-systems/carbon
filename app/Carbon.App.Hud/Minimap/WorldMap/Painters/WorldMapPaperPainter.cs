// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Minimap.Land;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Minimap.WorldMap.Painters;

/// <summary>The sheet of the World Map: paper from rim to rim with its grain, for the explored land to be painted on.</summary>
internal static class WorldMapPaperPainter
{
    /// <summary>Fills <paramref name="sheet"/> and sets the grain into <paramref name="grained"/>.</summary>
    public static void Draw(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapView view, in RectangleF sheet, in RectangleF grained)
    {
        UnderworldMood mood = skin.Mood;
        skin.DrawFill(spriteBatch, in sheet, ColorRgba.MixOpaque(MapColors.Paper, UnknownDark.Dark, mood.Depth));
        int step = PaperGrain.StepTiles(view.PixelsPerTile);
        float spacing = step * view.PixelsPerTile;
        Vector2 origin = view.Project(0f, 0f);
        float reach = PaperGrain.Extent + spacing;
        int firstI = (int)MathF.Floor((grained.X - reach - origin.X) / spacing);
        int lastI = (int)MathF.Ceiling((grained.Right + reach - origin.X) / spacing);
        int firstJ = (int)MathF.Floor((grained.Y - reach - origin.Y) / spacing);
        int lastJ = (int)MathF.Ceiling((grained.Bottom + reach - origin.Y) / spacing);
        Span<(int Column, int Row, int Length)> strokes = stackalloc (int, int, int)[PaperGrain.MaxStrokes];
        for (int j = firstJ; j <= lastJ; j++)
        {
            for (int i = firstI; i <= lastI; i++)
            {
                if (!PaperGrain.TryGetGroup(i, j, step, out Vector2 tile))
                {
                    continue;
                }

                Vector2 middle = view.Project(tile.X, tile.Y);
                middle = new Vector2(MathF.Round(middle.X), MathF.Round(middle.Y));
                int count = PaperGrain.Strokes(i, j, step, strokes);
                for (int s = 0; s < count; s++)
                {
                    (int column, int row, int length) = strokes[s];
                    Fill(
                        spriteBatch, skin,
                        new RectangleF(
                            middle.X + (column * PaperGrain.Cell), middle.Y + (row * PaperGrain.Cell), length * PaperGrain.Cell, PaperGrain.Cell),
                        in grained);
                }
            }
        }
    }

    private static void Fill(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, in RectangleF clip)
    {
        float x0 = MathF.Max(rect.X, clip.X);
        float y0 = MathF.Max(rect.Y, clip.Y);
        float x1 = MathF.Min(rect.Right, clip.Right);
        float y1 = MathF.Min(rect.Bottom, clip.Bottom);
        if (x1 > x0 && y1 > y0)
        {
            skin.DrawFill(spriteBatch, new RectangleF(x0, y0, x1 - x0, y1 - y0), ColorRgba.MixOpaque(MapColors.Grain, UnknownDark.Grain, skin.Mood.Depth));
        }
    }
}
