// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>The mark of a tile: which drawing of the land, whether mirrored, and where in the tile it lies (0..1 on each axis).</summary>
internal readonly record struct GroundMark(int Variant, bool Mirrored, float AlongX, float AlongY);

/// <summary>
/// Where the small marks of the ground grow: in patches of 3 to 7 of one kind, with bare ground between. A pure function of
/// world position, so chunk borders do not show and a rebake draws the same ground.
/// </summary>
internal static class GroundMarks
{
    /// <summary>The side of the square of the world that holds at most one patch, in tiles.</summary>
    internal const int Cell = 6;

    /// <summary>The side of a patch, in tiles. A patch starts 0 or 1 tiles into its cell, which leaves 2 bare tiles between patches.</summary>
    internal const int Patch = 3;

    private const int FewestMarks = 3;
    private const int MostMarks = 7;
    private const int MeanMarks = (FewestMarks + MostMarks) / 2;

    /// <summary>
    /// The mark on the tile at (<paramref name="wtx"/>, <paramref name="wty"/>), if a patch reaches it. Over a large area there
    /// are at most as many marks as one tile in <paramref name="chancePercent"/> of 100 would give.
    /// </summary>
    public static bool TryGet(int wtx, int wty, int variants, int chancePercent, out GroundMark mark)
    {
        mark = default;
        if (variants <= 0 || chancePercent <= 0)
        {
            return false;
        }

        int cellX = (int)MathF.Floor((float)wtx / Cell);
        int cellY = (int)MathF.Floor((float)wty / Cell);
        int inX = wtx - (cellX * Cell);
        int inY = wty - (cellY * Cell);

        uint patch = Hash(cellX, cellY, 1u);

        // Of MeanMarks marks a patch, this share of the cells must hold one to reach the chance, never more than all of them.
        if (patch % 1000u >= (uint)Math.Min(1000, chancePercent * 10 * Cell * Cell / MeanMarks))
        {
            return false;
        }

        int column = inX - (int)((patch >> 10) % 2u);
        int row = inY - (int)((patch >> 11) % 2u);
        if (column is < 0 or >= Patch || row is < 0 or >= Patch)
        {
            return false;
        }

        // The marks take tiles of the patch in the order a step coprime with nine visits them.
        int count = FewestMarks + (int)((patch >> 12) % (MostMarks - FewestMarks + 1));
        int first = (int)((patch >> 16) % (Patch * Patch));
        int step = ((patch >> 20) % 4u) switch { 0 => 2, 1 => 4, 2 => 5, _ => 7 };
        int tile = (row * Patch) + column;
        for (int i = 0; i < count; i++)
        {
            if ((first + (i * step)) % (Patch * Patch) == tile)
            {
                uint own = Hash(wtx, wty, 2u);
                mark = new GroundMark(
                    (int)((patch >> 4) % (uint)variants),
                    (own & 1u) != 0u,
                    ((own >> 4) & 0xFF) / 255f,
                    ((own >> 12) & 0xFF) / 255f);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// How far to move the shapes of a mark from where they were drawn, in tile units on the art pixel grid, so that they
    /// stay inside their tile wherever <paramref name="mark"/> puts them.
    /// </summary>
    public static Vector2 Drift(ReadOnlySpan<CompiledVectorShape> shapes, in GroundMark mark)
    {
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        foreach (ref readonly CompiledVectorShape shape in shapes)
        {
            shape.Grow(ref low, ref high);
        }

        if (low.X > high.X)
        {
            return Vector2.Zero;
        }

        if (mark.Mirrored)
        {
            (low.X, high.X) = (32f - high.X, 32f - low.X);
        }

        return new Vector2(Along(low.X, high.X, mark.AlongX), Along(low.Y, high.Y, mark.AlongY));
    }

    // The whole art pixels a mark may move by along one axis, from the near edge of the tile to the far one.
    private static float Along(float low, float high, float share)
    {
        float first = MathF.Ceiling(-low / ArtPixels.Size);
        float last = MathF.Max(first, MathF.Floor((32f - high) / ArtPixels.Size));
        return (first + MathF.Floor((last - first) * share)) * ArtPixels.Size;
    }

    private static uint Hash(int x, int y, uint salt)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) ^ ((uint)y * 668265263u) ^ (salt * 0x9E3779B1u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
