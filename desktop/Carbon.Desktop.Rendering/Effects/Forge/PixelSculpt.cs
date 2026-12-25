// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The three values of one material.</summary>
internal readonly record struct Material(ColorRgba Light, ColorRgba Mid, ColorRgba Dark);

/// <summary>One part of a prop: a convex outline in cells and its material. Later parts cover earlier ones.</summary>
internal readonly record struct SculptPart(Material Material, Vector2[] Points);

/// <summary>A prop as runs of cells, made once.</summary>
internal sealed class PixelSprite
{
    private readonly Run[] _runs;

    public PixelSprite(Run[] runs) => _runs = runs;

    public void Paint(in StageCanvas canvas, int column, int row)
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            ref readonly Run run = ref _runs[i];
            canvas.Fill(column + run.Column, row + run.Row, run.Length, 1, run.Color);
        }
    }

    internal readonly record struct Run(int Column, int Row, int Length, ColorRgba Color);
}

/// <summary>
/// Cuts a prop's art from convex parts: each cell takes its part's light value where the part ends above or to the left
/// of it, the dark one where it ends below or to the right, and a near-black cell surrounds the whole (docs/art/look.md
/// rules 2 to 4).
/// </summary>
internal static class PixelSculpt
{
    public static PixelSprite Cut(int left, int top, int width, int height, ReadOnlySpan<SculptPart> parts)
    {
        int[] owner = new int[width * height];
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                Vector2 centre = new(left + column + 0.5f, top + row + 0.5f);
                for (int i = 0; i < parts.Length; i++)
                {
                    if (Contains(parts[i].Points, centre))
                    {
                        owner[(row * width) + column] = i + 1;
                    }
                }
            }
        }

        int At(int column, int row) => (uint)column < (uint)width && (uint)row < (uint)height ? owner[(row * width) + column] : 0;

        List<PixelSprite.Run> runs = [];
        for (int row = -1; row <= height; row++)
        {
            for (int column = -1; column <= width; column++)
            {
                int part = At(column, row);
                ColorRgba color;
                if (part == 0)
                {
                    if (At(column - 1, row) == 0 && At(column + 1, row) == 0 && At(column, row - 1) == 0 && At(column, row + 1) == 0)
                    {
                        continue;
                    }

                    color = ForgePalette.Ink;
                }
                else
                {
                    Material material = parts[part - 1].Material;
                    color = At(column, row - 1) != part || At(column - 1, row) != part ? material.Light
                        : At(column, row + 1) != part || At(column + 1, row) != part ? material.Dark
                        : material.Mid;
                }

                int x = left + column;
                int y = top + row;
                if (runs.Count > 0 && runs[^1] is var last && last.Row == y && last.Column + last.Length == x && last.Color.PackedValue == color.PackedValue)
                {
                    runs[^1] = last with { Length = last.Length + 1 };
                }
                else
                {
                    runs.Add(new PixelSprite.Run(x, y, 1, color));
                }
            }
        }

        return new PixelSprite([.. runs]);
    }

    private static bool Contains(Vector2[] points, Vector2 p)
    {
        bool positive = false;
        bool negative = false;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            float cross = ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
            positive |= cross > 0f;
            negative |= cross < 0f;
        }

        return !(positive && negative);
    }
}
