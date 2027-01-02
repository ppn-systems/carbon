// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Effects;

/// <summary>
/// The ground the keeper of the Root Fire breaks when it slams (ADR-227 D10): a broken ring that runs outwards in single
/// art pixels, cracks with embers in them and stones thrown up, in the keeper's own fire. Free of allocations.
/// </summary>
internal static class KeeperSlamBurst
{
    private const int Pieces = 11;
    private const int Cracks = 13;
    private const int BandRows = 6;
    private const int Stones = 22;
    private const float StoneRise = 16f;

    private static readonly ColorRgba s_char = new(52, 20, 18, 255);
    private static readonly ColorRgba s_stone = new(112, 58, 50, 255);
    private static readonly ColorRgba s_fire = new(236, 92, 30, 255);
    private static readonly ColorRgba s_ember = new(255, 200, 88, 255);

    /// <summary>Draws the burst round <paramref name="feet"/>.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="feet">Where the keeper stands.</param>
    /// <param name="reach">How far the blow reaches.</param>
    /// <param name="progress">How much of the burst has passed, from 0 to 1.</param>
    /// <param name="reduceMotion">Whether effects hold one pose.</param>
    public static void Draw(GeometryBatch batch, Vector2 feet, float reach, float progress, bool reduceMotion)
    {
        if (progress >= 1f)
        {
            return;
        }

        float run = reduceMotion ? 1f : Math.Clamp(progress * 1.6f, 0f, 1f);
        float fade = Math.Clamp((1f - progress) * 2.5f, 0f, 1f);
        float px = PixelGround.Pixel(batch);
        float front = reach * (0.5f + (0.5f * run));

        // Cracks first, so that the broken edge and the stones lie over them.
        for (int c = 0; c < Cracks; c++)
        {
            Crack(batch, px, feet, (c * MathF.Tau / Cracks) + (Jitter(c) * 0.3f), reach * 0.22f, front * (0.78f + (0.2f * Jitter(c + 31))), c, fade);
        }

        // The ring is in pieces of unlike length, with gaps between and no two quite at the same distance.
        float piece = MathF.Tau / Pieces;
        for (int p = 0; p < Pieces; p++)
        {
            float from = (p * piece) + (Jitter(p + 7) * 0.2f);
            float sweep = piece * (0.5f + (0.28f * Jitter(p + 13)));
            float radius = front * (0.93f + (0.07f * Jitter(p + 19)));
            for (int row = 0; row < BandRows; row++)
            {
                // Ember on the running edge, fire under it, then broken stone down to the char.
                ColorRgba color = row == 0 ? s_ember : row < 3 ? s_fire : row < 5 ? s_stone : s_char;
                float inwards = radius - (row * px);
                PixelGround.Arc(batch, feet, inwards, inwards, from + (row * 0.008f), sweep * (1f - (row * 0.04f)), Faded(color, fade));
            }
        }

        float lift = reduceMotion ? 0.5f : MathF.Sin(run * MathF.PI);
        for (int s = 0; s < Stones; s++)
        {
            float angle = (s * MathF.Tau / Stones) + (Jitter(s + 3) * 0.4f);
            float out01 = 0.62f + (0.42f * Jitter(s + 41));
            Vector2 ground = feet + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (front * out01));
            Vector2 at = ground - new Vector2(0f, lift * StoneRise * (0.4f + (0.6f * Jitter(s + 53))));
            int wide = 3 + (s % 3);
            Square(batch, px, ground, wide, 1, Faded(s_char, fade * 0.6f));
            Square(batch, px, at - new Vector2(px, 0f), wide + 2, wide - 1, Faded(s_char, fade));
            Square(batch, px, at, wide, wide - 1, Faded(s_stone, fade));
            Square(batch, px, at - new Vector2(0f, px), wide - 1, 2, Faded(s % 3 == 0 ? s_ember : s_fire, fade));
        }
    }

    // A jagged line of charred pixels from near the keeper outwards, with an ember here and there in it.
    private static void Crack(GeometryBatch batch, float px, Vector2 feet, float angle, float from, float to, int seed, float fade)
    {
        Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
        Vector2 side = new(-way.Y, way.X);
        int steps = Math.Max(1, (int)((to - from) / px));
        for (int i = 0; i <= steps; i++)
        {
            float along = from + (i * px);
            float bend = (Jitter(seed + (i / 5)) - 0.5f) * px * 5f;
            Vector2 at = feet + (way * along) + (side * bend);
            Square(batch, px, at, 2, 1, Faded(s_char, fade));
            if ((i + seed) % 6 < 2)
            {
                Square(batch, px, at, 1, 1, Faded((i + seed) % 12 < 2 ? s_ember : s_fire, fade));
            }
        }
    }

    private static void Square(GeometryBatch batch, float px, Vector2 at, int columns, int rows, ColorRgba color) =>
        PixelGround.Block(batch, px, (int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px), columns, rows, color);

    // A fixed number from 0 to 1 for a whole one: the same burst every time.
    private static float Jitter(int n) => n * 0.618034f % 1f;

    private static ColorRgba Faded(ColorRgba color, float strength) => color.WithAlpha((byte)(color.A * strength));
}
