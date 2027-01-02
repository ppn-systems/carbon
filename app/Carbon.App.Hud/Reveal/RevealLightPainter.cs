// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// The light of a reveal, in square cells of flat colour kept inside the stage: the burst of the picture that is opened,
/// and around a thing what its rarity earns: nothing for a common one, a few cells, a ring of cells, and for the highest
/// also a burst that falls and goes out. A frame allocates nothing.
/// </summary>
internal static class RevealLightPainter
{
    private const float Grid = 6f;
    private const int BurstCells = 54;
    private const int FallCells = 40;
    private const int FewCells = 10;
    private const int RingCells = 36;
    private const float BurstSeconds = 0.6f;
    private const float FallSeconds = 1.1f;

    /// <summary>The burst of the picture that is opened, <paramref name="age"/> seconds old.</summary>
    public static void Burst(GeometryBatch batch, in RectangleF stage, Vector2 center, float age, bool reduceFlashes)
    {
        if (age < 0f || age >= BurstSeconds)
        {
            return;
        }

        float rest = 1f - (age / BurstSeconds);
        float far = 1f - (rest * rest * rest);
        for (int i = 0; i < BurstCells; i++)
        {
            float angle = i * 2.399963f;
            float reach = 60f + (i * 37 % 13 * 16f);
            float size = (6f + (i * 7 % 4 * 3f)) * MathF.Min(1f, rest * 2.5f) * (reduceFlashes ? 0.7f : 1f);
            Vector2 at = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.75f) * (24f + (reach * far * 1.25f)));
            at.Y += 150f * age * age;
            ColorRgba tone = (i % 3) switch { 0 => UiPalette.TextPrimary, 1 => UiPalette.TextWarm, _ => UiPalette.Ember };
            Cell(batch, in stage, at, size, tone);
        }
    }

    /// <summary>
    /// The cells around a thing of <paramref name="rarity"/>, come as far as <paramref name="light"/> says. Drawn before
    /// the thing.
    /// </summary>
    public static void Around(
        GeometryBatch batch, in RectangleF stage, Vector2 center, byte rarity, ColorRgba tint, float light, float time)
    {
        if (light <= 0f || rarity == (byte)ItemRarity.Common)
        {
            return;
        }

        float out3 = 1f - ((1f - light) * (1f - light) * (1f - light));
        ColorRgba pale = Mix(tint, UiPalette.TextPrimary, 0.55f);
        if (rarity == (byte)ItemRarity.Uncommon)
        {
            for (int i = 0; i < FewCells; i++)
            {
                float angle = (i * 2.399963f) + 0.6f;
                float far = 84f + (i * 5 % 4 * 14f);
                Vector2 at = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.72f) * far * out3);
                bool high = (int)((time * 2.5f) + i) % 3 == 0;
                Cell(batch, in stage, at, i % 3 == 0 ? Grid * 2f : Grid, (high ? pale : tint).WithAlphaFactor(light));
            }

            return;
        }

        int turn = (int)(time * 8f);
        for (int i = 0; i < RingCells; i++)
        {
            float angle = i * (MathF.Tau / RingCells);
            Vector2 at = center + (new Vector2(MathF.Cos(angle) * 112f, MathF.Sin(angle) * 92f) * (0.5f + (0.5f * out3)));
            bool high = (i + turn) % 6 == 0;
            Cell(batch, in stage, at, high ? Grid * 2f : Grid, (high ? pale : tint).WithAlphaFactor(light));
        }
    }

    /// <summary>The burst of the highest rarity, <paramref name="age"/> seconds old: it flies out, falls and goes out.</summary>
    public static void Fall(
        GeometryBatch batch, in RectangleF stage, Vector2 center, byte rarity, ColorRgba tint, float age)
    {
        if (age < 0f || age >= FallSeconds || rarity < (byte)ItemRarity.Legendary)
        {
            return;
        }

        float t = age / FallSeconds;
        ColorRgba pale = Mix(tint, UiPalette.TextPrimary, 0.55f);
        for (int i = 0; i < FallCells; i++)
        {
            float angle = (i * 2.399963f) + 1.1f;
            float speed = 190f + (i * 29 % 11 * 24f);
            Vector2 at = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed * age * (1f - (0.4f * t)));
            at.Y += (190f * age * age) - (60f * age);
            float size = (i % 4 == 0 ? Grid * 2f : Grid) * MathF.Min(1f, (1f - t) * 2f);
            Cell(batch, in stage, at, size, i % 3 == 0 ? pale : tint);
        }
    }

    // One square on the even pixels, left out when any of it would leave the stage.
    private static void Cell(GeometryBatch batch, in RectangleF stage, Vector2 at, float size, ColorRgba color)
    {
        float side = MathF.Round(size * 0.5f) * 2f;
        float x = MathF.Floor((at.X - (side * 0.5f)) * 0.5f) * 2f;
        float y = MathF.Floor((at.Y - (side * 0.5f)) * 0.5f) * 2f;
        if (side >= 2f && color.A > 0 && x >= stage.X && y >= stage.Y && x + side <= stage.Right && y + side <= stage.Bottom)
        {
            batch.FillRectangle(new RectangleF(x, y, side, side), color);
        }
    }

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) =>
        new((byte)(a.R + ((b.R - a.R) * t)), (byte)(a.G + ((b.G - a.G) * t)), (byte)(a.B + ((b.B - a.B) * t)), a.A);
}
