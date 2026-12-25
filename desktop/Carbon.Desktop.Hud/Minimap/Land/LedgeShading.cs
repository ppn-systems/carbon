// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// A step in the ground as a band of rock: the high tile is a lit lip, and below and right of it, where the upper-left
/// light does not reach, two tiles lie in shade, broken into teeth. Rock is the ground turned brown.
/// </summary>
internal static class LedgeShading
{
    private const float LipLight = 1.20f;
    private const float ShadeNear = 0.64f;
    private const float ShadeFar = 0.80f;
    private const int TeethSalt = 71;

    private static readonly ColorRgba s_rock = new(132, 98, 70, 255);

    /// <summary>Gets the colour of a tile at <paramref name="height"/> with the heights around it.</summary>
    /// <param name="ground">The tile's flat colour.</param>
    /// <param name="height">The tile's height level.</param>
    /// <param name="around">The heights of the tiles beside it.</param>
    /// <param name="worldX">World tile column, which places the teeth.</param>
    /// <param name="worldY">World tile row.</param>
    public static ColorRgba Shade(ColorRgba ground, byte height, in LedgeHeights around, int worldX, int worldY)
    {
        if (around.North > height || around.West > height)
        {
            return Rock(ground, ShadeNear);
        }

        // The second row of shade breaks off here and there.
        if ((around.TwoNorth > height || around.TwoWest > height) && TileHash.At(worldX, worldY, TeethSalt) % 3 != 0)
        {
            return Rock(ground, ShadeFar);
        }

        bool lip = around.South < height || around.East < height || around.North < height || around.West < height;
        return lip && TileHash.At(worldX, worldY, TeethSalt) % 5 != 0 ? Rock(ground, LipLight) : ground;
    }

    private static ColorRgba Rock(ColorRgba ground, float value) =>
        MinimapPalette.Scale(
            new ColorRgba(
                (byte)((ground.R + s_rock.R) / 2),
                (byte)((ground.G + s_rock.G) / 2),
                (byte)((ground.B + s_rock.B) / 2),
                255),
            value);
}
