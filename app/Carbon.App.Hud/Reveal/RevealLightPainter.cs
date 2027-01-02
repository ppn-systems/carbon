// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.World.Loot;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// The light of a reveal: the dimmed edge and stage, the leak and burst of the picture in the middle, and behind each
/// thing what its rarity earns: nothing for a common one, a soft ring, rays, and rays with sparks for the highest.
/// Everything is triangles of the geometry batch, so a frame allocates nothing.
/// </summary>
internal static class RevealLightPainter
{
    private const int Segments = 48;
    private const int RayCount = 12;
    private const int SparkCount = 18;
    private const int ShardCount = 26;
    private const float BurstSeconds = 0.55f;

    private static readonly ColorRgba s_night = new(3, 5, 10, 255);
    private static readonly ColorRgba s_warm = new(255, 214, 138, 255);
    private static readonly ColorRgba s_leather = new(176, 122, 72, 255);
    private static readonly ColorRgba s_thread = new(242, 205, 120, 255);
    private static readonly ColorRgba s_white = new(255, 248, 232, 255);

    /// <summary>The colour a rarity glows in.</summary>
    public static ColorRgba Tint(byte rarity) => rarity == (byte)ItemRarity.Common ? s_warm : RarityPalette.Of((ItemRarity)rarity);

    /// <summary>Dims the world, darkest at the edges, and lays the stage the things stand on.</summary>
    public static void Backdrop(GeometryBatch batch, in RevealLayout layout, float opacity)
    {
        float w = layout.Width;
        float h = layout.Height;
        batch.FillRectangle(new RectangleF(0f, 0f, w, h), s_night.WithAlpha(Alpha(96f * opacity)));

        // The edge: four bands that fade inward.
        ColorRgba edge = s_night.WithAlpha(Alpha(190f * opacity));
        ColorRgba clear = s_night.WithAlpha(0);
        float deep = h * 0.3f;
        Quad(batch, new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w, deep), new Vector2(0f, deep), edge, edge, clear, clear);
        Quad(batch, new Vector2(0f, h - deep), new Vector2(w, h - deep), new Vector2(w, h), new Vector2(0f, h), clear, clear, edge, edge);
        Quad(batch, new Vector2(0f, 0f), new Vector2(deep, 0f), new Vector2(deep, h), new Vector2(0f, h), edge, clear, clear, edge);
        Quad(batch, new Vector2(w - deep, 0f), new Vector2(w, 0f), new Vector2(w, h), new Vector2(w - deep, h), clear, edge, edge, clear);

        RectangleF stage = layout.Stage;
        ColorRgba dark = s_night.WithAlpha(Alpha(192f * opacity));
        float soft = 46f;
        batch.FillRectangle(new RectangleF(0f, stage.Y + soft, w, stage.Height - (soft * 2f)), dark);
        Quad(batch, new Vector2(0f, stage.Y), new Vector2(w, stage.Y), new Vector2(w, stage.Y + soft), new Vector2(0f, stage.Y + soft), clear, clear, dark, dark);
        Quad(batch, new Vector2(0f, stage.Bottom - soft), new Vector2(w, stage.Bottom - soft), new Vector2(w, stage.Bottom), new Vector2(0f, stage.Bottom), dark, dark, clear, clear);

        // Two thin lines of gold, bright in the middle.
        Line(batch, w, stage.Y + soft - 12f, opacity);
        Line(batch, w, stage.Bottom - soft + 10f, opacity);
    }

    /// <summary>The light that leaks from the picture in the middle while it shakes.</summary>
    public static void Leak(GeometryBatch batch, Vector2 center, float leak, float time, float opacity)
    {
        if (leak <= 0f)
        {
            return;
        }

        batch.FillRadialGradient(center, 70f + (90f * leak), s_warm.WithAlpha(Alpha(150f * leak * opacity)), s_warm.WithAlpha(0), 32);
        Rays(batch, center, 190f * leak, time * 0.7f, s_white.WithAlpha(Alpha(90f * leak * leak * opacity)), 0.06f);
    }

    /// <summary>The burst, <paramref name="age"/> seconds old: a flash, a ring that runs out and pieces that fall.</summary>
    public static void Burst(GeometryBatch batch, Vector2 center, float age, float opacity, bool reduceFlashes)
    {
        if (age < 0f || age >= BurstSeconds)
        {
            return;
        }

        float t = age / BurstSeconds;
        float rest = 1f - t;
        float out3 = 1f - (rest * rest * rest);
        float flash = reduceFlashes ? 0.3f : 1f;
        batch.FillRadialGradient(center, 90f + (360f * out3), s_white.WithAlpha(Alpha(230f * rest * rest * flash * opacity)), s_warm.WithAlpha(0), 40);
        Ring(batch, center, 40f + (330f * out3), 26f * rest, s_thread.WithAlpha(Alpha(220f * rest * opacity)));

        for (int i = 0; i < ShardCount; i++)
        {
            float angle = (i * 2.399963f) + 0.4f;
            float speed = 330f + (i * 37 % 11 * 38f);
            float size = (5f + (i * 13 % 7)) * (0.4f + (0.6f * rest));
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 at = center + (way * speed * age * (1f - (0.45f * age))) + new Vector2(0f, 520f * age * age);
            float spin = (age * 11f) + i;
            Vector2 a = new(MathF.Cos(spin) * size, MathF.Sin(spin) * size);
            Vector2 b = new(-a.Y * 0.55f, a.X * 0.55f);
            ColorRgba color = (i % 3 == 0 ? s_thread : s_leather).WithAlpha(Alpha(255f * MathF.Min(1f, rest * 2f) * opacity));
            batch.FillTriangle(at + a, at + b, at - a, color);
            batch.FillTriangle(at + a, at - a, at - b, color);
        }
    }

    /// <summary>
    /// The light behind a thing of <paramref name="rarity"/>, come as far as <paramref name="light"/> says. Drawn before any
    /// card, so a neighbour's card stands over it.
    /// </summary>
    public static void Behind(GeometryBatch batch, Vector2 center, float side, byte rarity, float light, float time, float opacity)
    {
        if (light <= 0f || rarity == (byte)ItemRarity.Common)
        {
            return;
        }

        // It flares as it comes and settles to a calm glow.
        float rest = 1f - light;
        float grown = 1f - (rest * rest * rest);
        float flare = 1f + (0.7f * MathF.Sin(light * MathF.PI));
        ColorRgba tint = Tint(rarity);
        float seen = opacity * light;

        float pulse = 1f + (0.04f * MathF.Sin(time * 3.2f));
        batch.FillRadialGradient(center, side * 1.02f * grown * pulse, tint.WithAlpha(Alpha(135f * flare * seen)), tint.WithAlpha(0), 40);
        if (rarity < (byte)ItemRarity.Rare)
        {
            // The soft ring.
            Ring(batch, center, side * 0.74f * grown * pulse, side * 0.14f, tint.WithAlpha(Alpha(105f * flare * seen)));
            return;
        }

        bool highest = rarity >= (byte)ItemRarity.Legendary;
        float reach = side * (highest ? 1.75f : 1.3f) * grown;
        Rays(batch, center, reach, time * 0.45f, tint.WithAlpha(Alpha(210f * flare * seen)), highest ? 0.13f : 0.1f);
        Rays(batch, center, reach * 0.8f, (-time * 0.3f) + 0.26f, s_white.WithAlpha(Alpha((highest ? 110f : 60f) * flare * seen)), 0.05f);
    }

    /// <summary>The sparks of the highest rarity, over its card.</summary>
    public static void Sparks(GeometryBatch batch, Vector2 center, float side, byte rarity, float light, float time, float opacity)
    {
        if (light <= 0f || rarity < (byte)ItemRarity.Legendary)
        {
            return;
        }

        ColorRgba tint = Tint(rarity);
        for (int i = 0; i < SparkCount; i++)
        {
            float phase = (time * (0.45f + (i * 7 % 5 * 0.06f))) + (i * 0.381966f);
            phase -= MathF.Floor(phase);
            float angle = (i * 2.399963f) + (phase * 0.5f);
            float far = side * (0.4f + (0.75f * phase * light));
            Vector2 at = center + new Vector2(MathF.Cos(angle) * far, (MathF.Sin(angle) * far * 0.85f) - (side * 0.22f * phase));
            float glint = MathF.Sin(phase * MathF.PI);
            float size = (3f + (i * 5 % 4)) * glint;
            ColorRgba color = (i % 2 == 0 ? s_white : tint).WithAlpha(Alpha(255f * glint * light * opacity));
            Star(batch, at, size, color);
        }
    }

    /// <summary>A gold diamond with a rule that fades away from it, to the side <paramref name="way"/> points.</summary>
    public static void Flourish(GeometryBatch batch, Vector2 at, float way, float opacity)
    {
        ColorRgba gold = s_thread.WithAlpha(Alpha(220f * opacity));
        batch.FillTriangle(at + new Vector2(0f, -6f), at + new Vector2(6f, 0f), at + new Vector2(0f, 6f), gold);
        batch.FillTriangle(at + new Vector2(0f, -6f), at + new Vector2(0f, 6f), at + new Vector2(-6f, 0f), gold);
        ColorRgba end = s_thread.WithAlpha(0);
        float from = at.X + (way * 10f);
        float to = at.X + (way * 96f);
        Quad(batch, new Vector2(from, at.Y - 1f), new Vector2(to, at.Y - 1f), new Vector2(to, at.Y + 1f), new Vector2(from, at.Y + 1f), gold, end, end, gold);
    }

    // A four-pointed glint.
    private static void Star(GeometryBatch batch, Vector2 at, float size, ColorRgba color)
    {
        float thin = size * 0.28f;
        batch.FillTriangle(at + new Vector2(0f, -size * 2f), at + new Vector2(thin, 0f), at + new Vector2(-thin, 0f), color);
        batch.FillTriangle(at + new Vector2(0f, size * 2f), at + new Vector2(-thin, 0f), at + new Vector2(thin, 0f), color);
        batch.FillTriangle(at + new Vector2(-size * 2f, 0f), at + new Vector2(0f, -thin), at + new Vector2(0f, thin), color);
        batch.FillTriangle(at + new Vector2(size * 2f, 0f), at + new Vector2(0f, thin), at + new Vector2(0f, -thin), color);
    }

    private static void Rays(GeometryBatch batch, Vector2 center, float reach, float turn, ColorRgba color, float half)
    {
        if (reach <= 0f || color.A == 0)
        {
            return;
        }

        ColorRgba end = color.WithAlpha(0);
        for (int i = 0; i < RayCount; i++)
        {
            float angle = turn + (i * (MathF.Tau / RayCount));
            float length = reach * (i % 2 == 0 ? 1f : 0.74f);
            Vector2 left = center + (new Vector2(MathF.Cos(angle - half), MathF.Sin(angle - half)) * length);
            Vector2 right = center + (new Vector2(MathF.Cos(angle + half), MathF.Sin(angle + half)) * length);
            batch.FillTriangle(center, left, right, color, end, end);
        }
    }

    // A band bright along its middle that fades both ways.
    private static void Ring(GeometryBatch batch, Vector2 center, float radius, float width, ColorRgba color)
    {
        if (radius <= 0f || width <= 0f || color.A == 0)
        {
            return;
        }

        ColorRgba end = color.WithAlpha(0);
        float inner = MathF.Max(0f, radius - width);
        float outer = radius + width;
        Vector2 way = new(1f, 0f);
        for (int i = 1; i <= Segments; i++)
        {
            float angle = i * (MathF.Tau / Segments);
            Vector2 next = new(MathF.Cos(angle), MathF.Sin(angle));
            Quad(batch, center + (way * inner), center + (next * inner), center + (next * radius), center + (way * radius), end, end, color, color);
            Quad(batch, center + (way * radius), center + (next * radius), center + (next * outer), center + (way * outer), color, color, end, end);
            way = next;
        }
    }

    private static void Line(GeometryBatch batch, float width, float y, float opacity)
    {
        ColorRgba bright = s_thread.WithAlpha(Alpha(150f * opacity));
        ColorRgba end = s_thread.WithAlpha(0);
        float middle = width * 0.5f;
        float reach = MathF.Min(460f, width * 0.46f);
        Quad(batch, new Vector2(middle - reach, y), new Vector2(middle, y), new Vector2(middle, y + 2f), new Vector2(middle - reach, y + 2f), end, bright, bright, end);
        Quad(batch, new Vector2(middle, y), new Vector2(middle + reach, y), new Vector2(middle + reach, y + 2f), new Vector2(middle, y + 2f), bright, end, end, bright);
    }

    private static void Quad(
        GeometryBatch batch, Vector2 a, Vector2 b, Vector2 c, Vector2 d, ColorRgba ca, ColorRgba cb, ColorRgba cc, ColorRgba cd)
    {
        batch.FillTriangle(a, b, c, ca, cb, cc);
        batch.FillTriangle(a, c, d, ca, cc, cd);
    }

    private static byte Alpha(float value) => (byte)Math.Clamp(value, 0f, 255f);
}
