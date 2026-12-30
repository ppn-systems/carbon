// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// Draws a puddle: the sky in the water, a value above the wet ground, a dark bank under its upper edge, two rows deep
/// where the water is at least three rows high, a lit lip along its lower edge, broken glints that drift like a cloud
/// and, in grass, blades that stand over the edge. At night the water takes the colour of a moonlit sky and the bank all
/// but goes.
/// </summary>
internal static class PuddlePainter
{
    private const float Cell = PuddleSpot.Cell;
    private const byte WaterAlpha = 165;

    // How far the sky in the water goes toward the blue-violet of the ground's shade: water keeps less light than air.
    private const float Depth = 0.35f;

    // How far the water takes the blue of open sky, whatever the hour's tint.
    private const float Blue = 0.45f;
    private const float DriftsPerSecond = 0.5f;
    private const int Tufts = 2;

    private static readonly ColorRgba s_bank = new(0x12, 0x16, 0x28, 150);
    private static readonly ColorRgba s_deep = new(0x22, 0x30, 0x52, 255);
    private static readonly ColorRgba s_blue = new(0x7C, 0xB4, 0xE4, 255);
    private static readonly ColorRgba s_moonWater = new(0x74, 0x90, 0xC8, 255);
    private static readonly ColorRgba s_blade = new(0x5C, 0x8A, 0x40, 255);
    private static readonly ColorRgba s_bladeShade = new(0x35, 0x5C, 0x32, 255);

    /// <summary>Draws the water of <paramref name="shape"/> at <paramref name="spot"/>.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="spot">Where the puddle lies.</param>
    /// <param name="shape">Its water now.</param>
    /// <param name="sky">The tint of the sky at this hour.</param>
    /// <param name="night">How far into night, 0..1.</param>
    /// <param name="time">The clock that drifts the glints.</param>
    public static void Draw(GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, ColorRgba sky, float night, float time)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ColorRgba open = Toward(Toward(sky, s_blue, Blue), s_deep, Depth);
        ColorRgba water = Toward(open, s_moonWater, night) with { A = WaterAlpha };
        ColorRgba lip = Toward(water, ColorRgba.White, 0.4f) with { A = 110 };
        ColorRgba bank = s_bank.WithAlphaFactor(1f - (0.7f * night));
        Body(batch, in spot, shape, water);
        Sheen(batch, in spot, shape, Toward(water, ColorRgba.White, 0.2f) with { A = 70 });
        for (int row = 0; row < shape.Rows; row++)
        {
            ulong edge = shape.Row(row) & ~shape.Row(row - 1);
            ulong roomy = edge & shape.Row(row + 1) & shape.Row(row + 2);
            Runs(batch, in spot, roomy, row, bank, 2);
            Runs(batch, in spot, edge & ~roomy, row, bank);

            // The lip is the lowest cell of the water, unless the bank already covers it.
            ulong covered = shape.Row(row - 1) & ~shape.Row(row - 2) & shape.Row(row + 1);
            Runs(batch, in spot, shape.Row(row) & shape.Row(row - 1) & ~shape.Row(row + 1) & ~covered, row, lip);
        }

        ColorRgba glint = Toward(water, ColorRgba.White, 0.85f) with { A = 170 };
        Glint(batch, in spot, shape, (int)(shape.Rows * 0.34f), time, 0u, glint);
        Glint(batch, in spot, shape, (int)(shape.Rows * 0.66f), time, 1u, glint);
        if (spot.Grassy)
        {
            Grass(batch, in spot, shape);
        }
    }

    // The water itself; rows that are the same as the one above are one quad with it.
    private static void Body(GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, ColorRgba water)
    {
        int top = 0;
        for (int row = 1; row <= shape.Rows; row++)
        {
            ulong bits = shape.Row(top);
            if (row < shape.Rows && shape.Row(row) == bits)
            {
                continue;
            }

            while (PuddleShape.TryTakeRun(ref bits, out int from, out int to))
            {
                batch.FillRectangle(
                    new RectangleF(spot.Corner.X + (from * Cell), spot.Corner.Y + (top * Cell), (to - from) * Cell, (row - top) * Cell),
                    water);
            }

            top = row;
        }
    }

    // The paler sky that lies in the upper part of the water, well inside its edge.
    private static void Sheen(GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, ColorRgba color)
    {
        for (int row = shape.Rows / 4; row < shape.Rows / 2; row += 2)
        {
            ulong bits = shape.Row(row) & (shape.Row(row) << 5) & (shape.Row(row) >> 9) & shape.Row(row - 2);
            int from = System.Numerics.BitOperations.TrailingZeroCount(bits);
            if (bits != 0UL)
            {
                int to = 64 - System.Numerics.BitOperations.LeadingZeroCount(bits);
                batch.FillRectangle(
                    new RectangleF(spot.Corner.X + (from * Cell), spot.Corner.Y + (row * Cell), (to - from) * Cell, Cell), color);
            }
        }
    }

    // Dashes of light that sway over the water, never off it: two high on the left, one low on the right, three to five
    // cells each with two between them, every other one a row lower, as ripples break a reflection.
    private static void Glint(
        GeometryBatch batch, in PuddleSpot spot, PuddleShape shape, int row, float time, uint which, ColorRgba color)
    {
        float phase = WeatherHash.Share((int)which, 0, spot.Seed + 1u) * MathF.Tau;
        float sway = MathF.Sin((time * DriftsPerSecond) + phase) * spot.Columns * 0.08f;
        int at = Math.Max(0, (int)((spot.Columns * (which == 0u ? 0.16f : 0.5f)) + sway));
        for (int dash = 0; dash < (which == 0u ? 2 : 1); dash++)
        {
            int length = 3 + (int)(WeatherHash.Share(dash, (int)which, spot.Seed + 3u) * 2.99f);
            int line = row + (dash & 1);
            Runs(batch, in spot, (((1UL << length) - 1UL) << at) & shape.Row(line) & shape.Row(line - 2), line, color);
            at += length + 2;
        }
    }

    // A few tufts that stand on the lower edge and lean over the water.
    private static void Grass(GeometryBatch batch, in PuddleSpot spot, PuddleShape shape)
    {
        for (int tuft = 0; tuft < Tufts; tuft++)
        {
            int column = (int)(WeatherHash.Share(tuft, 0, spot.Seed + 7u) * spot.Columns);
            int row = shape.Rows - 1;
            while (row >= 0 && !shape.Holds(column, row))
            {
                row--;
            }

            if (row < 0)
            {
                continue;
            }

            Blade(batch, in spot, column, row, 3, s_bladeShade);
            Blade(batch, in spot, column + 1, row + 1, 5, s_blade);
            Blade(batch, in spot, column + 3, row, 2, s_bladeShade);
            Blade(batch, in spot, column - 2, row + 1, 3, s_blade);
        }
    }

    private static void Blade(GeometryBatch batch, in PuddleSpot spot, int column, int foot, int high, ColorRgba color) =>
        batch.FillRectangle(
            new RectangleF(spot.Corner.X + (column * Cell), spot.Corner.Y + ((foot + 1 - high) * Cell), Cell, high * Cell), color);

    private static void Runs(GeometryBatch batch, in PuddleSpot spot, ulong bits, int row, ColorRgba color, int rows = 1)
    {
        while (PuddleShape.TryTakeRun(ref bits, out int from, out int to))
        {
            batch.FillRectangle(
                new RectangleF(spot.Corner.X + (from * Cell), spot.Corner.Y + (row * Cell), (to - from) * Cell, rows * Cell), color);
        }
    }

    private static ColorRgba Toward(ColorRgba color, ColorRgba other, float share) => new(
        (byte)(color.R + ((other.R - color.R) * share)),
        (byte)(color.G + ((other.G - color.G) * share)),
        (byte)(color.B + ((other.B - color.B) * share)),
        color.A);
}
