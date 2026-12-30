// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// The sign of a journey being prepared (ADR-187 D5): a ring of runes in the colour of what carries the traveller, lit one
/// after another as the time passes, and light that rises in the last second. All in art pixels; allocation-free.
/// </summary>
internal static class JourneyRunes
{
    private const int Runes = 8;
    private const int Motes = 16;
    private const float Radius = 27f;
    private const float RiseSeconds = 1f;
    private const float RiseHeight = 46f;

    private static readonly ColorRgba s_waystone = new(0x3F, 0xE0, 0xF5);
    private static readonly ColorRgba s_recall = new(0xC0, 0x7C, 0xFF);
    private static readonly ColorRgba s_balloon = new(0xFF, 0xB4, 0x54);
    private static readonly ColorRgba s_dark = new(8, 10, 18, 170);

    // Eight signs of three by three cells, a bit a cell from the upper left.
    private static readonly ushort[] s_signs = [0b010_111_010, 0b101_010_101, 0b111_101_111, 0b110_011_110, 0b010_101_111, 0b111_010_010, 0b101_111_101, 0b011_110_011];

    /// <summary>Gets the colour of the ring of a journey of the kind.</summary>
    public static ColorRgba Hue(JourneyKind kind) => kind switch
    {
        JourneyKind.Balloon => s_balloon,
        JourneyKind.Recall => s_recall,
        JourneyKind.Waystone or _ => s_waystone,
    };

    /// <summary>Draws the ring at the traveller's feet.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="foot">Where the traveller stands.</param>
    /// <param name="kind">What carries them.</param>
    /// <param name="elapsed">Seconds since the preparation began.</param>
    /// <param name="seconds">How long it takes.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="reduceMotion">Whether nothing may rise or turn.</param>
    /// <param name="reduceFlashes">Whether nothing may flicker.</param>
    public static void Draw(
        GeometryBatch batch, Vector2 foot, JourneyKind kind, float elapsed, float seconds, float time, bool reduceMotion, bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float px = PixelGround.Pixel(batch);
        ColorRgba hue = Hue(kind);
        float progress = Math.Clamp(elapsed / MathF.Max(0.1f, seconds), 0f, 1f);
        float rising = Math.Clamp((elapsed - (seconds - RiseSeconds)) / RiseSeconds, 0f, 1f);
        float ry = Radius * PixelGround.Flatten * 1.25f;

        PixelGround.SteppedDisk(batch, foot, Radius, ry, hue.WithAlphaFactor(0.10f + (0.16f * progress)), hue.WithAlphaFactor(0.18f + (0.24f * progress)));
        PixelGround.Ring(batch, foot, Radius + (px * 3f), ry + (px * 2f), s_dark.WithAlphaFactor(0.7f));
        PixelGround.Ring(batch, foot, Radius + (px * 2f), ry + px, hue.WithAlphaFactor(0.55f + (0.45f * progress)));
        PixelGround.Ring(batch, foot, Radius - (px * 4f), ry - (px * 3f), hue.WithAlphaFactor(0.3f + (0.4f * progress)));

        for (int i = 0; i < Runes; i++)
        {
            (float sin, float cos) = MathF.SinCos((-MathF.PI / 2f) + ((i + 0.5f) * (MathF.Tau / Runes)));
            Vector2 at = foot + new Vector2(cos * Radius, sin * ry);
            float share = (progress * Runes) - i;
            bool lit = share >= 1f;
            bool filling = share > 0f && !lit;
            float pulse = filling && !reduceFlashes ? 0.75f + (0.25f * MathF.Sin(time * 14f)) : 1f;
            Sign(batch, at, px, s_signs[i], lit ? hue : filling ? hue.WithAlphaFactor((0.55f + (0.45f * share)) * pulse) : hue.WithAlphaFactor(0.45f), lit);
        }

        if (rising > 0f)
        {
            Rise(batch, foot, px, ry, hue, rising, reduceMotion ? 0f : time, reduceMotion);
        }
    }

    private static void Sign(GeometryBatch batch, Vector2 centre, float px, ushort sign, ColorRgba color, bool lit)
    {
        float left = MathF.Round((centre.X / px) - 1.5f) * px;
        float top = MathF.Round((centre.Y / px) - 1.5f) * px;
        batch.FillRectangle(new RectangleF(left - px, top - px, px * 5f, px * 5f), s_dark.WithAlphaFactor(lit ? 1f : 0.55f));
        for (int cell = 0; cell < 9; cell++)
        {
            if ((sign & (1 << (8 - cell))) != 0)
            {
                batch.FillRectangle(new RectangleF(left + (cell % 3 * px), top + (cell / 3 * px), px, px), color);
            }
        }

        if (lit)
        {
            batch.FillRectangle(new RectangleF(left + px, top + px, px, px), ColorRgba.White);
        }
    }

    // Motes of light leave the ring and climb beside the traveller; held still, they stand as short strokes.
    private static void Rise(GeometryBatch batch, Vector2 foot, float px, float ry, ColorRgba hue, float strength, float time, bool still)
    {
        for (int i = 0; i < Motes; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * (MathF.Tau / Motes));
            float phase = still ? 0.25f : ((time * 1.3f) + (i * 0.381f)) % 1f;
            Vector2 at = foot + new Vector2(cos * Radius * 0.85f, (sin * ry * 0.85f) - (phase * RiseHeight));
            float x = MathF.Round(at.X / px) * px;
            float y = MathF.Round(at.Y / px) * px;
            float alpha = strength * (1f - phase);
            batch.FillRectangle(new RectangleF(x, y, px, px * 2f), hue.WithAlphaFactor(alpha));
            batch.FillRectangle(new RectangleF(x, y - px, px, px), ColorRgba.White.WithAlphaFactor(alpha * 0.8f));
            batch.FillRectangle(new RectangleF(x, y + (px * 2f), px, px * 2f), hue.WithAlphaFactor(alpha * 0.4f));
        }
    }
}
