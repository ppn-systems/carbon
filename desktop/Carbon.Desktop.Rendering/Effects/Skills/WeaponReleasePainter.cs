// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>What leaves a weapon: a bow's streak, a staff's burst and an untraced swing's crescent.</summary>
internal static class WeaponReleasePainter
{
    /// <summary>The colour of the motes that gather before a volley.</summary>
    public static readonly ColorRgba VolleyMote = new(253, 224, 71);

    /// <summary>Paints the straight streak a released bowstring leaves, and the dust it shakes off the string.</summary>
    public static void Bow(ref PixelSurface surface, in CastFrame frame)
    {
        float progress = frame.Progress;
        ColorRgba middle = new(253, 224, 71);
        ColorRgba core = surface.IsLow ? middle : new ColorRgba(248, 250, 252);
        Span<ColorRgba> inks = [new ColorRgba(113, 63, 18), middle, core];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 origin = frame.Origin + new Vector2(0f, -13f);
        Vector2 side = new(-frame.Aim.Y, frame.Aim.X);
        Vector2 tip = origin + (frame.Aim * (28f + (progress * 22f)));
        PixelShapes shapes = new(grid, surface.Cell, tip - (frame.Aim * 9f), new Vector2(30f, 30f));
        float block = shapes.Block;
        shapes.Line(tip - (frame.Aim * 18f), tip - (frame.Aim * 6f), block, block, 2);
        shapes.Line(tip - (frame.Aim * 6f), tip, block, block, 3);
        shapes.Shade(1);

        // Three specks drift off where the string was, one to each side and one back.
        Vector2 nock = origin + (frame.Aim * 10f);
        float drift = 5f + (progress * 8f);
        shapes.Square(nock + (side * drift), block, 2);
        shapes.Square(nock - (side * drift) - (frame.Aim * 2f), block, 3);
        shapes.Square(nock - (frame.Aim * (drift * 0.6f)) + (side * 3f), block, 2);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }

    /// <summary>Paints the burst at the head of a staff as it casts; a crystal staff glows violet.</summary>
    public static void Staff(ref PixelSurface surface, in CastFrame frame, bool crystal)
    {
        float progress = frame.Progress;
        ColorRgba middle = crystal ? new ColorRgba(192, 132, 252) : new ColorRgba(56, 189, 248);
        ColorRgba rim = crystal ? new ColorRgba(88, 28, 135) : new ColorRgba(30, 58, 138);
        Span<ColorRgba> inks = [rim, middle, surface.IsLow ? middle : new ColorRgba(224, 242, 254)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 focus = frame.Origin + new Vector2(0f, -8f) + (frame.Aim * 16f);
        PixelShapes shapes = new(grid, surface.Cell, focus, new Vector2(30f, 30f));
        float block = shapes.Block;

        // A four-point star that opens and thins out.
        float reach = 7f + (progress * 13f);
        float thick = MathF.Max(block, 4.5f * (1f - progress));
        ReadOnlySpan<Vector2> ways = [Vector2.UnitX, Vector2.UnitY, -Vector2.UnitX, -Vector2.UnitY];
        foreach (Vector2 way in ways)
        {
            shapes.Line(focus + (way * (reach * 0.35f)), focus + (way * reach), thick, block, 2);
            Vector2 slant = new((way.X - way.Y) * 0.7f, (way.X + way.Y) * 0.7f);
            shapes.Square(focus + (slant * (reach * 0.7f)), block, 2);
        }

        float core = 8f * (1f - (progress * 0.7f));
        shapes.Square(focus, core, 2);
        shapes.Square(focus, core * 0.55f, 3);
        shapes.Shade(1);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }

    /// <summary>Paints a crescent for a swing no held weapon traces (<see cref="WeaponTrailRenderer"/> draws the others).</summary>
    public static void Slash(ref PixelSurface surface, in CastFrame frame, byte comboStep)
    {
        float progress = frame.Progress;
        ColorRgba middle = new(125, 211, 252);
        Span<ColorRgba> inks = [new ColorRgba(3, 105, 161), middle, surface.IsLow ? middle : new ColorRgba(248, 250, 252)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 centre = frame.Origin + new Vector2(0f, -6f);
        PixelShapes shapes = new(grid, surface.Cell, centre + (frame.Aim * 22f), new Vector2(42f, 42f));
        const float Span = 2.05f;
        float way = (comboStep & 1) == 0 ? 1f : -1f;
        float head = Math.Clamp(progress * 1.35f, 0.25f, 1f);
        float from = frame.Angle + (way * Span * (head - 0.5f));
        float sweep = -way * Span * MathF.Min(head, 0.62f);
        shapes.Arc(centre, 42f, from, sweep, 11f, shapes.Block, 1);
        shapes.Arc(centre, 42f, from, sweep * 0.8f, 8f, shapes.Block, 2);
        shapes.Arc(centre, 42f, from, sweep * 0.5f, 3f, shapes.Block, 3);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }
}
