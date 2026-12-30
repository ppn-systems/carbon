// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The heal: leaf motes rising from the figure.</summary>
internal static class HealPainter
{
    private const float Rise = 40f;
    private const float Life = 0.6f;
    private const float Apart = 0.04f;
    private const int Motes = 10;
    private const int SipLeaves = 4;

    private static readonly ColorRgba s_dark = ElementInks.Of(Element.Life).Rim;
    private static readonly ColorRgba s_light = ElementInks.Of(Element.Life).Core;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = ElementInks.Of(Element.Life).Middle;

    /// <summary>Paints leaf motes rising around the figure, one after another.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        ColorRgba middle = Mote;
        Span<ColorRgba> inks = [s_dark, middle, surface.IsLow ? middle : s_light];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, surface.Cell, frame.Origin + new Vector2(0f, -18f), new Vector2(42f, 46f));
        float time = frame.Timeline((Apart * (Motes - 1)) + Life);
        int step = surface.IsLow ? 2 : 1;
        for (int i = 0; i < Motes; i += step)
        {
            float age = (time - (i * Apart)) / Life;
            if (age is < 0f or > 1f)
            {
                continue;
            }

            Leaf(ref shapes, frame.Origin, i, age);
        }

        shapes.Shade(1);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }

    /// <summary>
    /// Paints four leaves rising by the figure at <paramref name="feet"/>, what a heal with no skill behind it shows, at
    /// <paramref name="share"/> of their way up.
    /// </summary>
    public static void Sip(ref PixelSurface surface, Vector2 feet, float share)
    {
        ColorRgba middle = Mote;
        Span<ColorRgba> inks = [s_dark, middle, surface.IsLow ? middle : s_light];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, surface.Cell, feet + new Vector2(0f, -18f), new Vector2(42f, 46f));
        for (int i = 0; i < SipLeaves; i += surface.IsLow ? 2 : 1)
        {
            // Each a little behind the one before, so they rise as a string and not as a row.
            float age = (share * 1.3f) - (i * 0.1f);
            if (age is >= 0f and <= 1f)
            {
                Leaf(ref shapes, feet, i, age);
            }
        }

        shapes.Shade(1);
        shapes.Flush(ref surface, inks, 1f);
    }

    // A leaf: a pointed lens along a slant, lit along its upper side, shrinking as it fades.
    private static void Leaf(ref PixelShapes shapes, Vector2 origin, int i, float age)
    {
        float block = shapes.Block;
        // Spread to both sides of the figure in a fixed order, so neighbours in time are apart in space. None on the body.
        float x = ((i & 1) == 0 ? 1f : -1f) * (14f + (i * 7 % Motes / (float)(Motes - 1) * 8f));
        float sway = MathF.Sin((age * 5f) + i) * 2.5f;
        Vector2 at = origin + new Vector2(x + sway, 4f - (age * Rise));
        Vector2 along = new((i & 1) == 0 ? 0.7f : -0.7f, -0.7f);
        Vector2 side = new(-along.Y, along.X);
        float size = age < 0.75f ? 1f : 0.55f;
        Vector2 tip = at + (along * (6f * size));
        Vector2 stem = at - (along * (5f * size));
        shapes.Triangle(tip, at + (side * (3.2f * size)), stem, 2);
        shapes.Triangle(tip, at - (side * (3.2f * size)), stem, 2);
        shapes.Line(tip - (along * 2f), at - (along * (2f * size)), block, block, 3);
        shapes.Line(stem, stem - (along * (3f * size)), block, block, 1);
    }
}
