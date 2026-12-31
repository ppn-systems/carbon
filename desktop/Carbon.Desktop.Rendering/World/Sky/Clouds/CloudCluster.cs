// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>
/// A cloud of cells: lumps on a scalloped base (<see cref="CloudBase"/>), lit from the upper left, blue-violet underneath.
/// </summary>
internal static class CloudCluster
{
    // Where each lump stands along the base and how large it is, both in units of the cloud's size.
    private static readonly (float Along, float Radius)[] s_lumps = [(-2.5f, 0.8f), (-1.3f, 1.45f), (0.3f, 1.95f), (1.8f, 1.35f), (2.9f, 0.75f)];

    // How far the centre of a lump stands above the base, in shares of its radius.
    private const float Stand = 0.45f;

    // A layer that reaches from its floor to the tops of its lumps.
    private const int Whole = int.MaxValue;

    /// <summary>Returns how far a cloud of this size reaches above its base.</summary>
    public static int Height(int size) => (int)(3f * size) + 1;

    /// <summary>
    /// Paints a cloud whose base is row <paramref name="baseRow"/> around column <paramref name="x"/>;
    /// <paramref name="turned"/> mirrors its lumps, so neighbours differ.
    /// </summary>
    public static void Paint(ICellCanvas canvas, int x, int baseRow, int size, bool turned, ColorRgba lit, ColorRgba body, ColorRgba under)
    {
        int side = turned ? -1 : 1;
        int depth = Math.Max(1, size / 3);
        CloudBase floor = Under(x, size, turned);
        Span<Disc> below = stackalloc Disc[s_lumps.Length];
        Span<Disc> middle = stackalloc Disc[s_lumps.Length];
        Span<Disc> top = stackalloc Disc[s_lumps.Length];
        for (int i = 0; i < s_lumps.Length; i++)
        {
            (float along, float radius) = s_lumps[i];
            int cx = x + (side * (int)(along * size));
            int cy = baseRow - (int)(radius * size * Stand);
            int r = (int)(radius * size);
            below[i] = new Disc(cx, cy, r);
            middle[i] = new Disc(cx, cy - depth, r - (depth / 2));
            top[i] = new Disc(cx - (int)(radius * size * 0.22f), cy - (int)(radius * size * 0.34f) - depth, (int)(radius * size * 0.62f));
        }

        // Of the lowest tone only a band along the underside is painted: up the sides it would turn the ends of the base
        // upwards.
        Layer(canvas, in floor, below, baseRow, depth + 1, under);
        Layer(canvas, in floor, middle, baseRow - depth - 1, Whole, body);
        Layer(canvas, in floor, top, baseRow - depth - 1, Whole, lit);
    }

    /// <summary>
    /// Paints a cloud that stands low in a bank, against a sky of its own body colour: a <paramref name="cap"/> over a
    /// <paramref name="belly"/>, with <paramref name="under"/> only as the one cell of its base.
    /// </summary>
    public static void PaintDeep(ICellCanvas canvas, int x, int baseRow, int size, bool turned, ColorRgba cap, ColorRgba belly, ColorRgba under)
    {
        int side = turned ? -1 : 1;
        int depth = Math.Max(1, size / 3);
        CloudBase floor = Under(x, size, turned);
        Span<Disc> whole = stackalloc Disc[s_lumps.Length];
        Span<Disc> top = stackalloc Disc[s_lumps.Length];
        for (int i = 0; i < s_lumps.Length; i++)
        {
            (float along, float radius) = s_lumps[i];
            int cx = x + (side * (int)(along * size));
            int cy = baseRow - (int)(radius * size * Stand);
            whole[i] = new Disc(cx, cy, (int)(radius * size));
            top[i] = new Disc(cx - 1, cy - depth - 1, (int)(radius * size) - (depth / 2) - 1);
        }

        Layer(canvas, in floor, whole, baseRow, 1, under);
        Layer(canvas, in floor, whole, baseRow - 1, Whole, belly);
        Layer(canvas, in floor, top, baseRow - depth - 1, Whole, cap);
    }

    // The underside spans what the lumps cover at the base.
    private static CloudBase Under(int x, int size, bool turned)
    {
        int left = int.MaxValue;
        int right = int.MinValue;
        foreach ((float along, float radius) in s_lumps)
        {
            int r = (int)(radius * size);
            int centre = x + ((turned ? -1 : 1) * (int)(along * size));
            int half = CellCanvasShapes.HalfWidth((int)(radius * size * Stand), r, r);
            left = Math.Min(left, centre - half);
            right = Math.Max(right, centre + half);
        }

        return new CloudBase(left, right, size, turned);
    }

    // The discs of one tone as one shape, row by row down to the layer's floor, so that no cell is painted twice.
    private static void Layer(ICellCanvas canvas, in CloudBase under, ReadOnlySpan<Disc> discs, int floor, int thickness, ColorRgba color)
    {
        int first = int.MaxValue;
        foreach (Disc disc in discs)
        {
            first = Math.Min(first, disc.Y - disc.Radius);
        }

        if (thickness != Whole)
        {
            first = Math.Max(first, floor - thickness - under.Deepest + 1);
        }

        Span<(int Left, int Right)> runs = stackalloc (int, int)[s_lumps.Length];
        for (int row = first; row <= floor; row++)
        {
            int count = 0;
            foreach (Disc disc in discs)
            {
                if (Math.Abs(row - disc.Y) > disc.Radius)
                {
                    continue;
                }

                int half = CellCanvasShapes.HalfWidth(row - disc.Y, disc.Radius, disc.Radius);
                int at = count++;
                while (at > 0 && runs[at - 1].Left > disc.X - half)
                {
                    runs[at] = runs[at - 1];
                    at--;
                }

                runs[at] = (disc.X - half, disc.X + half + 1);
            }

            for (int i = 0; i < count; i++)
            {
                (int left, int right) = runs[i];
                while (i + 1 < count && runs[i + 1].Left <= right)
                {
                    right = Math.Max(right, runs[++i].Right);
                }

                under.Span(canvas, left, right, row, floor, thickness, color);
            }
        }
    }

    private readonly record struct Disc(int X, int Y, int Radius);
}
