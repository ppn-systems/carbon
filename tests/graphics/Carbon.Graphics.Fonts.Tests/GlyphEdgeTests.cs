// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Fonts.TrueType;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Fonts.Tests;

public sealed class GlyphEdgeTests
{
    private const int Size = 6;

    // A shape with a corner, a half covered texel and a gap.
    private static readonly byte[] s_face = Face();

    [Theory]
    [InlineData(1f, 1.5f, 2f, 0.5f)]
    [InlineData(1f, 1.25f, 2f, 0.25f)]
    [InlineData(2f, 2.5f, 3f, 0.5f)]
    public void An_edge_between_two_widths_lies_between_them(float narrow, float between, float wide, float fraction)
    {
        byte[] low = GlyphEdge.Bake(s_face, Size, Size, narrow);
        byte[] middle = GlyphEdge.Bake(s_face, Size, Size, between);
        byte[] high = GlyphEdge.Bake(s_face, Size, Size, wide);

        int cell = GlyphEdge.CellSize(Size, GlyphEdge.Margin(between));
        for (int y = 0; y < cell; y++)
        {
            for (int x = 0; x < cell; x++)
            {
                float expected = float.Lerp(At(low, narrow, between, x, y), At(high, wide, between, x, y), fraction);
                ((float)middle[(y * cell) + x]).Should().BeApproximately(expected, 1f, $"the texel at {x},{y}");
            }
        }
    }

    [Fact]
    public void Bake_LeavesAnEmptyTexelAroundTheEdge()
    {
        byte[] edge = GlyphEdge.Bake(s_face, Size, Size, 2f);
        int cell = GlyphEdge.CellSize(Size, GlyphEdge.Margin(2f));

        for (int i = 0; i < cell; i++)
        {
            new[] { edge[i], edge[((cell - 1) * cell) + i], edge[i * cell], edge[(i * cell) + cell - 1] }.Should().OnlyContain(static value => value == 0);
        }
    }

    // The texel of an edge of another width that lies on the same texel of the face; nothing outside its cell.
    private static float At(byte[] edge, float width, float asked, int x, int y)
    {
        int shift = GlyphEdge.Margin(asked) - GlyphEdge.Margin(width);
        int cell = GlyphEdge.CellSize(Size, GlyphEdge.Margin(width));
        int column = x - shift;
        int row = y - shift;
        return column < 0 || row < 0 || column >= cell || row >= cell ? 0f : edge[(row * cell) + column];
    }

    private static byte[] Face()
    {
        byte[] face = new byte[Size * Size];
        for (int i = 0; i < Size; i++)
        {
            face[i * Size] = byte.MaxValue;
            face[((Size - 1) * Size) + i] = byte.MaxValue;
        }

        face[(2 * Size) + 4] = 128;
        return face;
    }
}
