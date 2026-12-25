// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Rendering.Effects.Moments;

/// <summary>
/// Paints a <see cref="BreakthroughMoment"/> in cells of the world grid: what lies on the ground under the figure, and
/// the motes that rise beside it. Nothing is painted on the body itself.
/// </summary>
internal static class BreakthroughPainter
{
    /// <summary>Gets how far below a player's position their feet stand.</summary>
    public const float FeetBelow = 9f;

    public const int Motes = 24;

    private const float Squash = 0.55f;
    private const int Streaks = 12;
    private const int RingDashes = 32;
    private const int EchoDashes = 16;

    // Motes keep this far to the side of the figure, so it is never painted over.
    private const float Clear = 11f;

    private static readonly ColorRgba s_shadow = new(18, 22, 40, 130);
    private static readonly ColorRgba s_white = new(255, 252, 240);

    /// <summary>Paints the ground: the pool of colour, the cells drawn in, and the ring.</summary>
    public static void Ground(ref PixelSurface surface, in BreakthroughMoment moment, Vector2 position, ColorRgba accent)
    {
        Vector2 feet = position + new Vector2(0f, FeetBelow);
        float tile = WorldGenerationConfig.DefaultTileSize;
        ColorRgba lit = Mix(accent, s_white, 0.6f);
        if (moment.Glow > 0f)
        {
            float reach = tile * float.Lerp(0.7f, 1.35f, Math.Clamp((moment.Age - BreakthroughMoment.GatherSeconds) * 4f, 0f, 1f));
            Disc(ref surface, feet, reach, accent.WithAlpha((byte)(84f * moment.Glow)));
            Disc(ref surface, feet, reach * 0.55f, lit.WithAlpha((byte)(110f * moment.Glow)));
        }

        float gather = moment.Gather;
        if (gather >= 0f)
        {
            float eased = gather * gather;
            for (int i = 0; i < Streaks; i++)
            {
                (float sin, float cos) = MathF.SinCos((i + 0.25f) * MathF.Tau / Streaks);
                float from = tile * (i % 2 == 0 ? 1.7f : 1.25f);
                float at = from * (1f - eased);
                Vector2 way = new(cos, sin * Squash);
                byte alpha = (byte)(255f * moment.FlashShare);
                Cell(ref surface, feet + (way * (at + 9f)), 1, accent.WithAlpha((byte)(alpha * 0.45f)));
                Cell(ref surface, feet + (way * (at + 5f)), 1, accent.WithAlpha(alpha));
                Cell(ref surface, feet + (way * at), 2, lit.WithAlpha(alpha));
            }
        }

        float radius = moment.RingRadius * tile;
        if (radius > 0f)
        {
            byte alpha = (byte)(255f * moment.RingOpacity);
            for (int i = 0; i < RingDashes; i++)
            {
                (float sin, float cos) = MathF.SinCos(i * MathF.Tau / RingDashes);
                Vector2 at = feet + new Vector2(cos * radius, sin * radius * Squash);
                // A dash lies along the ring: wide at its near and far sides, tall at the left and right.
                bool across = MathF.Abs(sin) > 0.7f;
                int width = across ? 4 : 2;
                int height = across ? 2 : 3;
                Dash(ref surface, at + new Vector2(0f, surface.Cell * 2f), width, 1, s_shadow.WithAlpha((byte)(alpha * 0.45f)));
                Dash(ref surface, at, width, height, (i % 4 == 0 ? lit : accent).WithAlpha(alpha));
            }

            for (int i = 0; i < EchoDashes; i++)
            {
                (float sin, float cos) = MathF.SinCos((i + 0.5f) * MathF.Tau / EchoDashes);
                Cell(ref surface, feet + new Vector2(cos * radius * 0.78f, sin * radius * 0.78f * Squash), 2, lit.WithAlpha((byte)(alpha * 0.55f)));
            }
        }
    }

    /// <summary>Paints the motes that rise around the figure.</summary>
    public static void Air(ref PixelSurface surface, in BreakthroughMoment moment, Vector2 position, ColorRgba accent)
    {
        if (!moment.HasMotes)
        {
            return;
        }

        ColorRgba lit = Mix(accent, s_white, 0.65f);
        Vector2 feet = position + new Vector2(0f, FeetBelow);
        for (int i = 0; i < Motes; i++)
        {
            (Vector2 offset, float alpha, int size) = Mote(i, moment.Age);
            if (alpha <= 0f)
            {
                continue;
            }

            byte a = (byte)(255f * alpha);
            Vector2 at = feet + offset;
            // A shadow a cell down and right, so a mote reads on pale stone as well as on grass.
            Cell(ref surface, at + new Vector2(surface.Cell, surface.Cell), size, s_shadow.WithAlpha((byte)(a * 0.55f)));
            Cell(ref surface, at, size, (i % 3 == 0 ? lit : accent).WithAlpha(a));
            Cell(ref surface, at + new Vector2(0f, (size + 0.5f) * surface.Cell), size - 1, accent.WithAlpha((byte)(a * 0.6f)));
        }
    }

    /// <summary>
    /// Gets mote <paramref name="index"/> at <paramref name="age"/>, from the feet. Each has its own column beside the
    /// figure, start and height, spread by the golden ratio, so nothing is kept between frames.
    /// </summary>
    internal static (Vector2 Offset, float Opacity, int Size) Mote(int index, float age)
    {
        float spread = index * 0.618034f % 1f;
        float delay = index * 0.381966f * 5f % 1f * 0.55f;
        float born = BreakthroughMoment.GatherSeconds + delay;
        float life = (age - born) / (BreakthroughMoment.Seconds - born);
        if (life is < 0f or >= 1f)
        {
            return (default, 0f, 0);
        }

        float side = (index & 1) == 0 ? 1f : -1f;
        float x = side * (Clear + (spread * 24f));
        float rise = (38f + (index * 7 % 11 * 4f)) * (1f - ((1f - life) * (1f - life)));
        float sway = MathF.Sin((life * 6f) + index) * 1.5f;
        float y = ((index * 3 % 7) - 3f) * 2.5f;
        float opacity = life < 0.6f ? 1f : 1f - ((life - 0.6f) / 0.4f);
        return (new Vector2(x + sway, y - rise), opacity, index % 3 == 0 ? 3 : 2);
    }

    // A filled ellipse on the ground, built from rows two cells high.
    private static void Disc(ref PixelSurface surface, Vector2 centre, float radius, ColorRgba colour)
    {
        float cell = surface.Cell;
        float row = cell * 3f;
        float tall = radius * Squash;
        for (float y = -tall; y < tall; y += row)
        {
            float middle = (y + (row * 0.5f)) / tall;
            float half = radius * MathF.Sqrt(MathF.Max(0f, 1f - (middle * middle)));
            int left = (int)MathF.Round((centre.X - half) / cell);
            int top = (int)MathF.Round((centre.Y + y) / cell);
            surface.Fill(left, top, (int)MathF.Round(half * 2f / cell), 3, colour);
        }
    }

    private static void Cell(ref PixelSurface surface, Vector2 at, int size, ColorRgba colour) => Dash(ref surface, at, size, size, colour);

    private static void Dash(ref PixelSurface surface, Vector2 at, int width, int height, ColorRgba colour) =>
        surface.Fill((int)MathF.Round((at.X / surface.Cell) - (width * 0.5f)), (int)MathF.Round((at.Y / surface.Cell) - (height * 0.5f)), width, height, colour);

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) =>
        new((byte)float.Lerp(a.R, b.R, t), (byte)float.Lerp(a.G, b.G, t), (byte)float.Lerp(a.B, b.B, t));
}
