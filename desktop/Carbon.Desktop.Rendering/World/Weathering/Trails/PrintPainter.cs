// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// Draws the prints in view: the wall under the upper edge in deeper shade, the hollow and the lower edge lit. Over snow
/// they are its own shade by hue; over sand and mud they are thin, so that they take the colour of the ground under them.
/// Allocation-free.
/// </summary>
internal static class PrintPainter
{
    private const float Cell = PuddleSpot.Cell;

    private static readonly Colours s_snow = new(new(0x56, 0x66, 0x9E, 245), new(0x74, 0x84, 0xB6, 240), FreshSnow.Light);
    private static readonly Colours s_sand = new(new(0x60, 0x3C, 0x1C, 110), new(0x70, 0x48, 0x24, 70), new(0xFF, 0xF4, 0xD4, 120));
    private static readonly Colours s_mud = new(new(0x0C, 0x14, 0x0A, 150), new(0x14, 0x1E, 0x10, 110), new(0xB4, 0xC8, 0xA0, 70));

    public static void Draw(GeometryBatch batch, ReadOnlySpan<Print> prints, in RectangleF view)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < prints.Length; i++)
        {
            ref readonly Print print = ref prints[i];
            if (print.Left <= 0f || !print.ShowsIn(in view))
            {
                continue;
            }

            // Full for half its life, then the ground closes it.
            float shows = MathF.Min(1f, print.Left * 2f);
            Colours colours = print.Soil switch
            {
                Soil.Sand => s_sand,
                Soil.Mud => s_mud,
                Soil.None or Soil.Snow or _ => s_snow,
            };
            if (print.Hoof)
            {
                DrawHoof(batch, print.At, in colours, shows);
            }
            else
            {
                Row(batch, print.At, 2, colours.Wall.WithAlphaFactor(shows));
                Row(batch, print.At + new Vector2(0f, Cell), 2, colours.Hollow.WithAlphaFactor(shows));
                Row(batch, print.At + new Vector2(0f, 2f * Cell), 2, colours.Lip.WithAlphaFactor(shows));
            }
        }
    }

    // A shoe of three cells by two, open below.
    private static void DrawHoof(GeometryBatch batch, Vector2 at, in Colours colours, float shows)
    {
        Row(batch, at, 3, colours.Wall.WithAlphaFactor(shows));
        ColorRgba hollow = colours.Hollow.WithAlphaFactor(shows);
        Row(batch, at + new Vector2(0f, Cell), 1, hollow);
        Row(batch, at + new Vector2(2f * Cell, Cell), 1, hollow);
    }

    private static void Row(GeometryBatch batch, Vector2 at, int cells, ColorRgba colour) =>
        batch.FillRectangle(new RectangleF(at.X, at.Y, cells * Cell, Cell), colour);

    private readonly record struct Colours(ColorRgba Wall, ColorRgba Hollow, ColorRgba Lip);
}
