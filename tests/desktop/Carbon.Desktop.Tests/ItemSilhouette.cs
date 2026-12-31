// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Desktop.Tests;

/// <summary>
/// An item filled in black as the game draws it, on 44 by 44 cells over its design box and the outline round it: the size
/// of an icon in the bag. A cell is filled when an opaque triangle covers its middle.
/// </summary>
internal static class ItemSilhouette
{
    public const int Side = 44;

    // Two cells a design unit: the box of 20 units and one unit of outline on every side.
    private const float Scale = 2f;

    public static bool[] Of(GeometryCapture capture, CompiledItemVectorArt art)
    {
        ItemArtTint black = ItemArtTint.Silhouette(new ColorRgba(0, 0, 0, 255));
        (IReadOnlyList<VertexColor> vertices, IReadOnlyList<ushort> indices) = capture.Triangles(
            batch => ItemShapePainter.Draw(batch, art, new Vector2(Side * 0.5f, Side * 0.5f), Scale, 0f, in black));

        bool[] cells = new bool[Side * Side];
        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            VertexColor a = vertices[indices[i]];
            if ((a.Color >> 24) > 127)
            {
                Fill(cells, a.Position, vertices[indices[i + 1]].Position, vertices[indices[i + 2]].Position);
            }
        }

        return cells;
    }

    /// <summary>Common area over joined area of two silhouettes, the best of a shift by at most one cell.</summary>
    public static float Likeness(bool[] a, bool[] b)
    {
        float best = 0f;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                int common = 0;
                int joined = 0;
                for (int y = 0; y < Side; y++)
                {
                    for (int x = 0; x < Side; x++)
                    {
                        bool one = a[(y * Side) + x];
                        int fromX = x - dx;
                        int fromY = y - dy;
                        bool other = fromX >= 0 && fromX < Side && fromY >= 0 && fromY < Side && b[(fromY * Side) + fromX];
                        common += one && other ? 1 : 0;
                        joined += one || other ? 1 : 0;
                    }
                }

                best = MathF.Max(best, joined == 0 ? 0f : (float)common / joined);
            }
        }

        return best;
    }

    /// <summary>How many pieces lie apart from one another, cells that share a side being one piece.</summary>
    public static int Pieces(bool[] cells)
    {
        bool[] left = [.. cells];
        Stack<int> next = new();
        int pieces = 0;
        for (int start = 0; start < left.Length; start++)
        {
            if (!left[start])
            {
                continue;
            }

            pieces++;
            next.Push(start);
            left[start] = false;
            while (next.TryPop(out int cell))
            {
                int x = cell % Side;
                Take(left, next, x > 0, cell - 1);
                Take(left, next, x < Side - 1, cell + 1);
                Take(left, next, cell >= Side, cell - Side);
                Take(left, next, cell < left.Length - Side, cell + Side);
            }
        }

        return pieces;
    }

    private static void Take(bool[] left, Stack<int> next, bool inside, int cell)
    {
        if (inside && left[cell])
        {
            left[cell] = false;
            next.Push(cell);
        }
    }

    private static void Fill(bool[] cells, Vector2 a, Vector2 b, Vector2 c)
    {
        int left = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))));
        int right = Math.Min(Side - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))));
        int top = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y))));
        int bottom = Math.Min(Side - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))));
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Vector2 p = new(x + 0.5f, y + 0.5f);
                float first = Cross(a, b, p);
                float second = Cross(b, c, p);
                float third = Cross(c, a, p);
                if ((first >= 0f && second >= 0f && third >= 0f) || (first <= 0f && second <= 0f && third <= 0f))
                {
                    cells[(y * Side) + x] = true;
                }
            }
        }
    }

    private static float Cross(Vector2 from, Vector2 to, Vector2 p) =>
        ((to.X - from.X) * (p.Y - from.Y)) - ((to.Y - from.Y) * (p.X - from.X));
}
