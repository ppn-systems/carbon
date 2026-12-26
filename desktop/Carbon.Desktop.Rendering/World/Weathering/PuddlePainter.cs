// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// Draws a puddle: the sky half mixed with the wet ground, one dark row under its upper edge where the bank is mirrored,
/// a lit lip along its lower edge, and runs of lighter cells that drift like a cloud.
/// </summary>
internal static class PuddlePainter
{
    private const float Cell = PuddleSpot.Cell;
    private const byte WaterAlpha = 150;

    // How far the sky in the water goes toward the blue-violet of the ground's shade: water keeps less light than air.
    private const float Depth = 0.42f;
    private const float DriftCellsPerSecond = 2.2f;

    private static readonly ColorRgba s_bank = new(0x12, 0x16, 0x28, 165);
    private static readonly ColorRgba s_deep = new(0x22, 0x30, 0x52, 255);

    /// <summary>Draws the water of <paramref name="shape"/> at <paramref name="spot"/>; <paramref name="time"/> drifts the glints.</summary>
    public static void Draw(GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, ColorRgba sky, float time)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ColorRgba water = Toward(sky, s_deep, Depth) with { A = WaterAlpha };
        ColorRgba lip = Lighten(sky, 0.2f) with { A = 75 };
        Body(batch, in spot, shape, water);
        for (int row = 0; row < shape.Rows; row++)
        {
            (int from, int to) = shape.Run(row);
            if (to > from)
            {
                Edge(batch, in spot, shape, from, to, row, row - 1, s_bank);
                Edge(batch, in spot, shape, from, to, row, row + 1, lip);
            }
        }

        ColorRgba glint = Lighten(sky, 0.4f) with { A = 140 };
        Glint(batch, in spot, shape, (int)(shape.Rows * 0.36f), time, 0u, glint);
        Glint(batch, in spot, shape, (int)(shape.Rows * 0.68f), time, 1u, glint);
    }

    // The water itself; rows that reach as far as the one above are one quad with it.
    private static void Body(GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, ColorRgba water)
    {
        int top = 0;
        for (int row = 1; row <= shape.Rows; row++)
        {
            (int from, int to) = shape.Run(top);
            if (row < shape.Rows && shape.Run(row) == (from, to))
            {
                continue;
            }

            if (to > from)
            {
                batch.FillRectangle(
                    new RectangleF(spot.Corner.X + (from * Cell), spot.Corner.Y + (top * Cell), (to - from) * Cell, (row - top) * Cell),
                    water);
            }

            top = row;
        }
    }

    // The part of a run that has no water beside it on row <paramref name="other"/>.
    private static void Edge(
        GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, int from, int to, int row, int other, ColorRgba color)
    {
        int start = -1;
        for (int column = from; column <= to; column++)
        {
            bool open = column < to && !shape.Holds(column, other);
            if (open && start < 0)
            {
                start = column;
            }
            else if (!open && start >= 0)
            {
                Band(batch, in spot, start, column, row, color);
                start = -1;
            }
        }
    }

    // A run of two to five cells that wanders over the water and shows only where water is.
    private static void Glint(
        GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, int row, float time, uint which, ColorRgba color)
    {
        int length = 2 + (int)(WeatherHash.Of(row, (int)which, spot.Seed) % 4u);
        int span = spot.Columns + length;
        float along = (WeatherHash.Share(row, (int)which, spot.Seed + 1u) * span) + (time * DriftCellsPerSecond * (which == 0u ? 1f : 0.7f));
        int from = (int)(along % span) - length;
        int start = -1;
        for (int column = from; column <= from + length; column++)
        {
            bool wet = column < from + length && shape.Holds(column, row) && shape.Holds(column, row - 1);
            if (wet && start < 0)
            {
                start = column;
            }
            else if (!wet && start >= 0)
            {
                Band(batch, in spot, start, column, row, color);
                start = -1;
            }
        }
    }

    private static void Band(GeometryBatch batch, in PuddleSpot spot, int from, int to, int row, ColorRgba color) =>
        batch.FillRectangle(
            new RectangleF(spot.Corner.X + (from * Cell), spot.Corner.Y + (row * Cell), (to - from) * Cell, Cell), color);

    private static ColorRgba Lighten(ColorRgba color, float share) => Toward(color, ColorRgba.White, share);

    private static ColorRgba Toward(ColorRgba color, ColorRgba other, float share) => new(
        (byte)(color.R + ((other.R - color.R) * share)),
        (byte)(color.G + ((other.G - color.G) * share)),
        (byte)(color.B + ((other.B - color.B) * share)),
        color.A);
}
