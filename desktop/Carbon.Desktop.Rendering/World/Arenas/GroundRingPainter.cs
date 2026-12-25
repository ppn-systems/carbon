// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>Paints a <see cref="GroundRingShape"/>: each segment as its glow says.</summary>
internal static class GroundRingPainter
{
    private static readonly ColorRgba s_soil = new(92, 68, 40, 200);
    private static readonly ColorRgba s_chalk = new(228, 218, 190, 235);
    private static readonly ColorRgba s_shade = new(18, 22, 40, 185);
    private static readonly ColorRgba s_nearSoil = new(182, 142, 66, 235);
    private static readonly ColorRgba s_nearChalk = new(255, 240, 196, 255);
    private static readonly ColorRgba s_burnSoil = new(206, 78, 24, 240);
    private static readonly ColorRgba s_burnShade = new(236, 112, 36, 240);
    private static readonly ColorRgba s_burnChalk = new(255, 154, 60, 255);

    /// <summary>Paints the ring.</summary>
    /// <param name="batch">World geometry.</param>
    /// <param name="shape">The circle.</param>
    /// <param name="glow">One entry per segment.</param>
    /// <param name="tint">Colour the chalk of a calm segment takes (a flag's holder), or white for plain chalk.</param>
    /// <param name="flare">How bright a burning segment flares now, 0 to 1.</param>
    /// <param name="alpha">Opacity of the whole ring.</param>
    public static void Draw(
        GeometryBatch batch, GroundRingShape shape, ReadOnlySpan<RingGlow> glow, ColorRgba tint, float flare, float alpha)
    {
        float px = shape.Pixel;
        ReadOnlySpan<RingRun> runs = shape.Runs;
        ColorRgba chalk = new(tint.R, tint.G, tint.B, s_chalk.A);
        ColorRgba burning = Mix(s_burnChalk, s_nearChalk, flare * 0.5f);
        for (int i = 0; i < runs.Length; i++)
        {
            RingRun run = runs[i];
            RingGlow state = glow[run.Segment];
            if (state == RingGlow.Gone)
            {
                continue;
            }

            ColorRgba color = run.Cell switch
            {
                RingCell.Chalk => state == RingGlow.Burning ? burning : state == RingGlow.Near ? s_nearChalk : chalk,
                RingCell.Shade => state == RingGlow.Burning ? s_burnShade : state == RingGlow.Near ? s_nearSoil : s_shade,
                RingCell.Soil or _ => state == RingGlow.Burning ? s_burnSoil : state == RingGlow.Near ? s_nearSoil : s_soil,
            };
            PixelGround.Block(batch, px, run.Column, run.Row, run.Length, 1, color.WithAlphaFactor(alpha));
        }
    }

    public static ColorRgba Tint(byte r, byte g, byte b) => new(r, g, b, 255);

    public static ColorRgba Plain => new(s_chalk.R, s_chalk.G, s_chalk.B, 255);

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float t) => new(
        (byte)(from.R + ((to.R - from.R) * t)),
        (byte)(from.G + ((to.G - from.G) * t)),
        (byte)(from.B + ((to.B - from.B) * t)),
        from.A);
}
