// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// A step in the ground as a cliff: the high tile has a lip in its own colour, lighter and warmer, and below and right of
/// it, where the upper-left light does not reach, a tile lies in blue-violet shade which runs a tile further every few
/// tiles, like the strokes of a map maker. Water takes neither.
/// </summary>
internal static class LedgeShading
{
    private const float LipRed = 1.20f;
    private const float LipGreen = 1.15f;
    private const float LipBlue = 1.00f;
    private const float Shadow = 0.40f;
    private const int StrokeSalt = 71;
    private const int LipSalt = 73;

    // The blue-violet every shadow on the ground leans to.
    private static readonly ColorRgba s_shadow = new(18, 22, 40, 255);

    /// <summary>Gets the colour of a tile at <paramref name="height"/> with the heights around it.</summary>
    /// <param name="ground">The tile's flat colour.</param>
    /// <param name="height">The tile's height level.</param>
    /// <param name="around">The heights of the tiles beside it.</param>
    /// <param name="water">Whether the tile is water, which keeps its own colour.</param>
    /// <param name="worldX">World tile column, which places the strokes.</param>
    /// <param name="worldY">World tile row.</param>
    public static ColorRgba Shade(ColorRgba ground, byte height, in LedgeHeights around, bool water, int worldX, int worldY)
    {
        if (water)
        {
            return ground;
        }

        if (around.North > height || around.West > height ||
            (around.TwoNorth > height && IsStroke(worldX, worldY)) || (around.TwoWest > height && IsStroke(worldY, worldX)))
        {
            return Shaded(ground);
        }

        bool lip = around.South < height || around.East < height || around.North < height || around.West < height;
        return lip && TileHash.At(worldX, worldY, LipSalt) % 6 != 0 ? Lit(ground) : ground;
    }

    // One tile in every block of four along the cliff, in one of its first two places: three to five tiles apart.
    private static bool IsStroke(int along, int across)
    {
        int block = along >> 2;
        return (along & 3) == (int)(TileHash.At(block, across >> 4, StrokeSalt) % 2);
    }

    private static ColorRgba Lit(ColorRgba ground) =>
        new(Byte(ground.R * LipRed), Byte(ground.G * LipGreen), Byte(ground.B * LipBlue), 255);

    private static ColorRgba Shaded(ColorRgba ground) =>
        new(
            Byte(ground.R + ((s_shadow.R - ground.R) * Shadow)),
            Byte(ground.G + ((s_shadow.G - ground.G) * Shadow)),
            Byte(ground.B + ((s_shadow.B - ground.B) * Shadow)),
            255);

    private static byte Byte(float value) => (byte)System.MathF.Min(255f, value);
}
