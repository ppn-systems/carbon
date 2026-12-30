// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The strikes, casts and slams of monsters.</summary>
internal static class MonsterAttackPainter
{
    private const int Claws = 3;
    private const int Debris = 6;

    private static readonly ElementInks s_spell = new(new(88, 28, 135), new(168, 85, 247), new(250, 232, 255));
    private static readonly ElementInks s_slam = new(new(124, 45, 18), new(249, 115, 22), new(254, 240, 138));
    private static readonly ColorRgba s_spellRing = new(244, 63, 94);

    /// <summary>Paints the three claw marks of a monster's strike.</summary>
    public static void Strike(ref PixelSurface surface, in CastFrame frame)
    {
        float progress = frame.Progress;
        ColorRgba middle = new(248, 113, 113);
        Span<ColorRgba> inks = [new ColorRgba(127, 29, 29), middle, surface.IsLow ? middle : new ColorRgba(254, 226, 226)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 centre = frame.Origin + new Vector2(0f, -4f);
        PixelShapes shapes = new(grid, surface.Cell, centre + (frame.Aim * 18f), new Vector2(30f, 30f));
        const float Span = 1.4f;
        float start = frame.Angle - (Span * 0.5f);
        float sweep = Span * Math.Clamp(progress * 1.5f, 0.25f, 1f);
        for (int claw = 0; claw < Claws; claw++)
        {
            float radius = 20f + (claw * 6f);
            shapes.Arc(centre, radius, start + sweep, -sweep, 3.5f, shapes.Block, 2);
            shapes.Arc(centre, radius, start + sweep, -sweep * 0.45f, shapes.Block, shapes.Block, 3);
        }

        shapes.Shade(1);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }

    /// <summary>
    /// Paints a monster's spell leaving its hands, which are at the frame's origin, in the three values of
    /// <paramref name="element"/> or, without one, in the purple of spells.
    /// </summary>
    public static void SpellCast(ref PixelSurface surface, in CastFrame frame, Element? element)
    {
        float progress = frame.Progress;
        ElementInks values = element is { } its ? ElementInks.Of(its) : s_spell;
        ColorRgba ring = element is null ? s_spellRing : values.Core;
        Span<ColorRgba> inks = [values.Rim, values.Middle, surface.IsLow ? values.Middle : values.Core, ring];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 focus = frame.Origin;
        PixelShapes shapes = new(grid, surface.Cell, focus, new Vector2(30f, 30f));
        shapes.Ring(focus, 6f + (progress * 17f), shapes.Block, 4);
        float core = 9f * (1f - (progress * 0.55f));
        shapes.Square(focus, core + (shapes.Block * 2f), 2);
        shapes.Square(focus, core * 0.6f, 3);
        for (int i = 0; i < Debris; i++)
        {
            float angle = (i * MathF.Tau / Debris) + (frame.Step * 0.45f);
            shapes.Square(focus + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (8f + (progress * 18f))), 3f, 2);
        }

        shapes.Shade(1);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }

    /// <summary>
    /// Paints the ring and debris of a slam round the feet at the frame's origin; it runs out to the frame's
    /// <see cref="CastFrame.ImpactDistance"/>, the reach of the slam. It takes the three values of <paramref name="element"/>
    /// or, without one, the orange of slams.
    /// </summary>
    public static void Slam(ref PixelSurface surface, in CastFrame frame, Element? element)
    {
        float progress = frame.Progress;
        ElementInks values = element is { } its ? ElementInks.Of(its) : s_slam;
        Span<ColorRgba> inks = [values.Rim, values.Middle, surface.IsLow ? values.Middle : values.Core];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        float reach = frame.ImpactDistance;
        PixelShapes shapes = new(grid, surface.Cell, frame.Origin, new Vector2(reach + 10f, reach + 14f));
        float radius = reach * (0.45f + (progress * 0.55f));
        shapes.Ring(frame.Origin, radius, 4.5f, 2);
        shapes.Ring(frame.Origin, radius - 3f, shapes.Block, 3);
        for (int i = 0; i < Debris * 2; i++)
        {
            float angle = (i * MathF.Tau / (Debris * 2)) + 0.3f;
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
            shapes.Square(frame.Origin + (way * radius) - new Vector2(0f, MathF.Sin(progress * MathF.PI) * 9f), 3f, 2);
        }

        shapes.Shade(1);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }
}
