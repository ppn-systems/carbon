// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Land;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>
/// Where the grain of the paper lies: a few loose groups of short strokes with wide bare paper between them. A group holds
/// to a place of the world, so it travels with the land under a drag and a zoom.
/// </summary>
internal static class PaperGrain
{
    /// <summary>The side of a cell of grain.</summary>
    public const float Cell = 4f;

    /// <summary>The most strokes one group has.</summary>
    public const int MaxStrokes = 22;

    /// <summary>A group reaches this far from its middle.</summary>
    public const float Extent = 15f * Cell;

    // A lattice step is the power of two of tiles that is this many pixels or more, and less than twice as many.
    private const float MinSpacing = 128f;
    private const int Percent = 45;
    private const int GroupSalt = 41;
    private const int StrokeSalt = 43;

    /// <summary>Gets how far apart in tiles the places are that a group may hold to.</summary>
    public static int StepTiles(float pixelsPerTile)
    {
        int tiles = 1;
        while (tiles * pixelsPerTile < MinSpacing && tiles < 4096)
        {
            tiles *= 2;
        }

        return tiles;
    }

    /// <summary>
    /// Gets the middle of the group at lattice point <c>(i, j)</c> in world tiles; <see langword="false"/> where the paper
    /// is bare.
    /// </summary>
    public static bool TryGetGroup(int i, int j, int step, out Vector2 tile)
    {
        uint chance = TileHash.At(i, j, GroupSalt + step);
        float offX = ((int)((chance >> 8) % 100) - 50) * 0.006f;
        float offY = ((int)((chance >> 16) % 100) - 50) * 0.006f;
        tile = new Vector2((i + offX) * step, (j + offY) * step);
        return chance % 100 < Percent;
    }

    /// <summary>
    /// Writes the strokes of the group at <c>(i, j)</c> as cells from its middle, and returns how many there are.
    /// </summary>
    public static int Strokes(int i, int j, int step, Span<(int Column, int Row, int Length)> strokes)
    {
        uint seed = TileHash.At(i, j, StrokeSalt + step);
        int count = 10 + (int)(seed % (MaxStrokes - 9));
        for (int stroke = 0; stroke < count; stroke++)
        {
            uint h = TileHash.At((int)seed, stroke, StrokeSalt);
            int length = 1 + (int)(h % 3);

            // Two draws averaged gather the strokes toward the middle of the group.
            int column = (int)(((h >> 4) % 13) + ((h >> 10) % 13)) - 12;
            int row = (int)(((h >> 16) % 6) + ((h >> 22) % 6)) - 5;
            strokes[stroke] = (column, row, length);
        }

        return count;
    }
}
