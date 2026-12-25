// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Shapes that lie on the ground, built from whole art pixels on the world grid, so their edges are hard and no stroke
/// is thinner than a pixel (docs/art/look.md rules 1 and 4). Every shape is a few merged rows of quads; nothing is
/// allocated.
/// </summary>
internal static class PixelGround
{
    /// <summary>Height of a ground marker or shadow over its width.</summary>
    public const float Flatten = 0.42f;

    /// <summary>One art pixel in world units where the batch has no minimum (the full-resolution path).</summary>
    private const float FallbackPixel = 1.5f;

    /// <summary>One art pixel of the world in world units.</summary>
    public static float Pixel(GeometryBatch batch) => batch.MinLineThickness > 0f ? batch.MinLineThickness : FallbackPixel;

    /// <summary>A filled ellipse with a hard edge.</summary>
    public static void Disk(GeometryBatch batch, Vector2 centre, float rx, float ry, ColorRgba color)
    {
        float px = Pixel(batch);
        Grid grid = Grid.Of(centre, rx, ry, px);
        for (int row = -grid.Rows; row < grid.Rows; row++)
        {
            int half = grid.Half(row);
            Span(batch, in grid, px, -half, half, row, color);
        }
    }

    /// <summary>
    /// An ellipse in two steps: <paramref name="inner"/> inside, <paramref name="outer"/> in the band of
    /// <paramref name="band"/> of the size around it. The two never overlap, so each keeps its own alpha.
    /// </summary>
    public static void SteppedDisk(GeometryBatch batch, Vector2 centre, float rx, float ry, ColorRgba inner, ColorRgba outer, float band = 0.34f)
    {
        float px = Pixel(batch);
        Grid grid = Grid.Of(centre, rx, ry, px);
        int innerRows = Math.Max(1, (int)MathF.Round(grid.Rows * (1f - band)));
        int innerColumns = Math.Max(1, (int)MathF.Round(grid.Columns * (1f - band)));
        Grid core = grid with { Columns = innerColumns, Rows = innerRows };
        for (int row = -grid.Rows; row < grid.Rows; row++)
        {
            int half = grid.Half(row);
            int heart = row >= -innerRows && row < innerRows ? Math.Min(half, core.Half(row)) : 0;
            Span(batch, in grid, px, -half, -heart, row, outer);
            Span(batch, in grid, px, -heart, heart, row, inner);
            Span(batch, in grid, px, heart, half, row, outer);
        }
    }

    /// <summary>The outline of an ellipse, one art pixel thick.</summary>
    public static void Ring(GeometryBatch batch, Vector2 centre, float rx, float ry, ColorRgba color)
    {
        float px = Pixel(batch);
        Grid grid = Grid.Of(centre, rx, ry, px);
        for (int row = -grid.Rows; row < grid.Rows; row++)
        {
            (int half, int thick) = grid.Edge(row);
            if (thick * 2 >= half * 2)
            {
                Span(batch, in grid, px, -half, half, row, color);
                continue;
            }

            Span(batch, in grid, px, -half, -half + thick, row, color);
            Span(batch, in grid, px, half - thick, half, row, color);
        }
    }

    /// <summary>
    /// The part of an ellipse's outline from the angle <paramref name="from"/> over <paramref name="sweep"/> radians
    /// (screen space: zero is east, a quarter turn is south).
    /// </summary>
    public static void Arc(GeometryBatch batch, Vector2 centre, float rx, float ry, float from, float sweep, ColorRgba color)
    {
        float px = Pixel(batch);
        Grid grid = Grid.Of(centre, rx, ry, px);
        for (int row = -grid.Rows; row < grid.Rows; row++)
        {
            (int half, int thick) = grid.Edge(row);
            float y = (row + 0.5f) / grid.Rows;
            int run = int.MinValue;
            for (int column = -half; column <= half; column++)
            {
                bool lit = column < half && (column < -half + thick || column >= half - thick);
                if (lit)
                {
                    float turn = MathF.Atan2(y, (column + 0.5f) / grid.Columns) - from;
                    turn -= MathF.Floor(turn / MathF.Tau) * MathF.Tau;
                    lit = turn <= sweep;
                }

                if (lit)
                {
                    run = run == int.MinValue ? column : run;
                }
                else if (run != int.MinValue)
                {
                    Span(batch, in grid, px, run, column, row, color);
                    run = int.MinValue;
                }
            }
        }
    }

    /// <summary>One square of <paramref name="columns"/> by <paramref name="rows"/> art pixels, its corner on the grid.</summary>
    public static void Block(GeometryBatch batch, float px, int column, int row, int columns, int rows, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(column * px, row * px, columns * px, rows * px), color);

    private static void Span(GeometryBatch batch, in Grid grid, float px, int from, int to, int row, ColorRgba color)
    {
        if (to > from)
        {
            Block(batch, px, grid.CentreColumn + from, grid.CentreRow + row, to - from, 1, color);
        }
    }

    private readonly record struct Grid(int CentreColumn, int CentreRow, int Columns, int Rows)
    {
        public static Grid Of(Vector2 centre, float rx, float ry, float px) => new(
            (int)MathF.Round(centre.X / px),
            (int)MathF.Round(centre.Y / px),
            Math.Max(1, (int)MathF.Round(rx / px)),
            Math.Max(1, (int)MathF.Round(ry / px)));

        // Cells each side of the centre column in this row.
        public int Half(int row)
        {
            if (row < -this.Rows || row >= this.Rows)
            {
                return 0;
            }

            float y = (row + 0.5f) / this.Rows;
            return Math.Max(1, (int)MathF.Round(this.Columns * MathF.Sqrt(MathF.Max(0f, 1f - (y * y)))));
        }

        // The half width of a row and how many cells of each end belong to the outline: enough to meet the next row out.
        public (int Half, int Thick) Edge(int row)
        {
            int half = this.Half(row);
            int next = this.Half(row < 0 ? row - 1 : row + 1);
            return (half, Math.Clamp(half - next, 1, half));
        }
    }
}
