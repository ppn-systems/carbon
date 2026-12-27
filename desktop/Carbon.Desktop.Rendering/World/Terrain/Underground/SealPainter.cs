// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Tower;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// The seal cut into the middle of an arena, four tiles wide: two rings, and inside them one stroke for each number of a
/// rift room or the stair of the tower.
/// </summary>
internal static class SealPainter
{
    private const float Cell = 3f;
    private const int FirstTile = 8;
    private const int LastTile = 11;
    private const float Centre = TowerArenaLayout.ArenaSize * 0.5f * TileCanvas.Side;
    private static readonly ColorRgba s_stone = new(0x55, 0x59, 0x6D);
    private static readonly ColorRgba s_cut = new(0x6E, 0x74, 0x8B);
    private static readonly ColorRgba s_groove = new(0x26, 0x28, 0x37);

    /// <summary>Paints what of the seal lies on the tile.</summary>
    public static void Paint(in TileCanvas canvas, in UndergroundSpot spot)
    {
        int inX = canvas.TileX - ((int)MathF.Floor(canvas.TileX / (float)TowerArenaLayout.Spacing) * TowerArenaLayout.Spacing);
        int inY = canvas.TileY - ((int)MathF.Floor(canvas.TileY / (float)TowerArenaLayout.Spacing) * TowerArenaLayout.Spacing);
        if (inX is < FirstTile or > LastTile || inY is < FirstTile or > LastTile)
        {
            return;
        }

        float originX = canvas.Left - (inX * TileCanvas.Side);
        float originY = canvas.Top - (inY * TileCanvas.Side);
        int columns = (int)(TileCanvas.Side / Cell) + 1;
        for (int row = 0; row < columns; row++)
        {
            float y = canvas.Top + (row * Cell);
            float from = canvas.Left;
            ColorRgba? run = null;
            for (int i = 0; i <= columns; i++)
            {
                float x = canvas.Left + (i * Cell);
                ColorRgba? here = i < columns
                    ? ColourAt(x + (Cell * 0.5f) - originX - Centre, y + (Cell * 0.5f) - originY - Centre, in spot)
                    : null;
                if (here == run)
                {
                    continue;
                }

                if (run is { } colour)
                {
                    canvas.Fill(from, y, x, y + Cell, colour);
                }

                run = here;
                from = x;
            }
        }
    }

    // The colour of the seal this far from its middle; null where the floor shows.
    private static ColorRgba? ColourAt(float x, float y, in UndergroundSpot spot)
    {
        float distance = MathF.Sqrt((x * x) + (y * y));
        if (distance > 62f)
        {
            return null;
        }

        if (distance >= 56f || (distance >= 44f && distance < 47f))
        {
            return s_cut;
        }

        if (distance >= 47f)
        {
            return s_groove;
        }

        return spot.Place == UndergroundPlace.TowerArena ? Stair(x, y) : Strokes(x, y, spot.Room);
    }

    private static ColorRgba? Strokes(float x, float y, int number)
    {
        const float Width = 8f;
        const float Gap = 8f;
        float total = (number * Width) + ((number - 1) * Gap);
        float from = x + (total * 0.5f);
        if (from < 0f || from >= total || MathF.Abs(y) > 24f || from % (Width + Gap) >= Width)
        {
            return null;
        }

        return from % (Width + Gap) < 3f || y < -21f ? s_cut : s_stone;
    }

    // Four steps climbing to the right, seen from above: each a lit edge and its riser.
    private static ColorRgba? Stair(float x, float y)
    {
        if (x is < -26f or >= 26f)
        {
            return null;
        }

        int step = (int)((x + 26f) / 13f);
        float top = 18f - ((step + 1) * 9f);
        if (y < top || y > 21f)
        {
            return null;
        }

        return y < top + 3f ? s_cut : (y < top + 6f ? s_stone : s_groove);
    }
}
