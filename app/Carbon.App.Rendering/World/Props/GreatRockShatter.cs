// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Props;

/// <summary>
/// A great rock coming apart (ADR-228 D1): it stands a moment, six slabs of its own colours tip over and drop outwards from
/// all over the body it had, chips fly between them, and a low puff of dust swells over the spot where its rubble then
/// lies. A pure picture of the age of the break: it keeps no state and allocates nothing.
/// </summary>
internal static class GreatRockShatter
{
    /// <summary>Seconds the whole break takes.</summary>
    public const float Seconds = 0.72f;

    /// <summary>Seconds after which the rubble lies under the dust.</summary>
    public const float RubbleSeconds = 0.4f;

    private const float StandSeconds = 0.066f;
    private const float FallSeconds = 0.34f;
    private const float FadeFrom = 0.52f;
    private const float DustFrom = 0.24f;
    private const float Ground = 12f;
    private const int Chips = 22;
    private const int Puffs = 9;

    // World units from the prop's point, at the art's design radius: where a slab sat, where it lands, how far it tips.
    private static readonly Slab[] s_slabs =
    [
        new(0, new(-13f, -29f), new(-38f, 10f), -1.35f, 0.000f, true),
        new(1, new(11f, -31f), new(35f, 7f), 1.15f, 0.015f, true),
        new(2, new(-18f, -6f), new(-27f, 17f), -0.70f, 0.035f, false),
        new(3, new(18f, -8f), new(28f, 18f), 0.85f, 0.025f, false),
        new(4, new(1f, -36f), new(9f, 4f), 1.60f, 0.000f, true),
        new(5, new(-2f, 1f), new(-8f, 14f), -0.35f, 0.045f, false),
    ];

    // Five corners each, every outline convex.
    private static readonly Vector2[] s_corners =
    [
        new(-12f, -5f), new(-3f, -12f), new(11f, -7f), new(9f, 8f), new(-8f, 10f),
        new(-10f, -9f), new(6f, -11f), new(13f, 1f), new(4f, 10f), new(-11f, 5f),
        new(-11f, -8f), new(5f, -10f), new(10f, -1f), new(6f, 9f), new(-9f, 8f),
        new(-8f, -10f), new(8f, -8f), new(11f, 6f), new(-1f, 11f), new(-10f, 1f),
        new(-9f, -6f), new(1f, -10f), new(10f, -4f), new(6f, 7f), new(-7f, 8f),
        new(-14f, -5f), new(0f, -11f), new(14f, -4f), new(9f, 9f), new(-11f, 8f),
    ];

    private static readonly Stone[] s_stones =
    [
        new(new(0x52, 0x5B, 0x6B, 255), new(0x73, 0x7E, 0x8F, 255), new(0xA9, 0xB4, 0xC4, 255), new(0x55, 0x7F, 0x52, 255), new(0x7F, 0xA6, 0x6B, 255)),
        new(new(0x61, 0x78, 0x8F, 255), new(0x8C, 0xA3, 0xB8, 255), new(0xC3, 0xD6, 0xE6, 255), new(0xE8, 0xF4, 0xFF, 255), new(0xFF, 0xFF, 0xFF, 255)),
        new(new(0x8C, 0x65, 0x40, 255), new(0xB5, 0x88, 0x5A, 255), new(0xDD, 0xB8, 0x87, 255), new(0x9A, 0x5B, 0x35, 255), new(0xC9, 0x7F, 0x48, 255)),
        new(new(0x4A, 0x4A, 0x36, 255), new(0x69, 0x69, 0x4C, 255), new(0x96, 0x95, 0x6C, 255), new(0x4E, 0x7A, 0x2C, 255), new(0x86, 0xB8, 0x4A, 255)),
        new(new(0x2C, 0x29, 0x30, 255), new(0x45, 0x41, 0x4A, 255), new(0x6E, 0x68, 0x74, 255), new(0xB4, 0x46, 0x1C, 255), new(0xF2, 0x8A, 0x2E, 255)),
    ];

    private static readonly ColorRgba s_ink = new(16, 18, 28, 255);

    /// <summary>Draws the break <paramref name="age"/> seconds after the last blow; negative while the blade is on its way.</summary>
    public static void Draw(GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, MineKind mine, float age)
    {
        if (age < StandSeconds)
        {
            GreatRockPainter.Draw(batch, in prop, art, mine);
            return;
        }

        if (age >= Seconds)
        {
            return;
        }

        float size = prop.Radius / 21f;
        Vector2 origin = prop.WorldPosition;
        Stone stone = s_stones[(int)mine % s_stones.Length];
        float t = age - StandSeconds;
        byte alpha = age < FadeFrom ? (byte)255 : age < FadeFrom + 0.1f ? (byte)170 : (byte)90;
        foreach (Slab slab in s_slabs)
        {
            DrawSlab(batch, in slab, in stone, origin, size, t, alpha);
        }

        DrawChips(batch, in stone, origin, size, t, alpha);
        DrawDust(batch, in stone, origin, size, age);
    }

    private static void DrawSlab(GeometryBatch batch, in Slab slab, in Stone stone, Vector2 origin, float size, float t, byte alpha)
    {
        float p = Math.Clamp((t - slab.Delay) / FallSeconds, 0f, 1f);
        float out_ = 1f - ((1f - p) * (1f - p));
        Vector2 at = new(
            float.Lerp(slab.From.X, slab.To.X, out_),
            float.Lerp(slab.From.Y, slab.To.Y, p * p) - (7f * MathF.Sin(MathF.PI * p) * (1f - p)));
        at = origin + (at * size);
        (float sin, float cos) = MathF.SinCos(slab.Spin * p);
        ReadOnlySpan<Vector2> shape = s_corners.AsSpan(slab.Shape * 5, 5);
        float pixel = WildPixels.Of(batch);

        Span<Vector2> points = stackalloc Vector2[5];
        Place(points, shape, at, size * 1.14f, sin, cos);
        batch.FillConvexPolygon(points, s_ink.WithAlpha(alpha));
        Place(points, shape, at, size, sin, cos);
        batch.FillConvexPolygon(points, stone.Shade.WithAlpha(alpha));

        // The face that catches the light, and under it the broken face.
        Vector2 middle = at;
        batch.FillTriangle(points[0], points[1], middle, stone.Light.WithAlpha(alpha));
        batch.FillTriangle(points[1], points[2], middle, stone.Body.WithAlpha(alpha));
        batch.FillTriangle(points[4], points[0], middle, stone.Body.WithAlpha(alpha));
        if (slab.Crowned)
        {
            Vector2 high = Vector2.Lerp(points[0], points[1], 0.5f);
            batch.FillTriangle(points[0], points[1], Vector2.Lerp(high, middle, 0.45f), stone.Accent.WithAlpha(alpha));
            WildPixels.Box(batch, Vector2.Lerp(high, middle, 0.2f), pixel * 3f, pixel * 2f, stone.AccentHigh.WithAlpha(alpha), pixel);
        }
    }

    private static void Place(Span<Vector2> points, ReadOnlySpan<Vector2> shape, Vector2 at, float size, float sin, float cos)
    {
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 corner = shape[i] * size;
            points[i] = at + new Vector2((corner.X * cos) - (corner.Y * sin), (corner.X * sin) + (corner.Y * cos));
        }
    }

    // Uneven flakes without an outline, thrown from all over the body.
    private static void DrawChips(GeometryBatch batch, in Stone stone, Vector2 origin, float size, float t, byte alpha)
    {
        for (int i = 0; i < Chips; i++)
        {
            float a = Share(i, 1);
            float b = Share(i, 2);
            float c = Share(i, 3);
            float p = Math.Clamp((t - (0.03f * c)) / (FallSeconds - (0.08f * b)), 0f, 1f);
            Vector2 from = new((a - 0.5f) * 52f, -40f + (b * 46f));
            Vector2 to = new((from.X * 1.5f) + ((c - 0.5f) * 26f), Ground - 4f + (c * 12f));
            Vector2 at = new(
                float.Lerp(from.X, to.X, p),
                float.Lerp(from.Y, to.Y, p * p) - (12f * c * MathF.Sin(MathF.PI * p)));
            at = origin + (at * size);
            float r = (2.4f + (3.2f * Share(i, 4))) * size;
            (float sin, float cos) = MathF.SinCos((a * 6f) + (p * 5f * (b - 0.5f)));
            Vector2 u = new(cos * r, sin * r);
            Vector2 v = new(-sin * r, cos * r);
            ColorRgba colour = (i % 3) switch { 0 => stone.Light, 1 => stone.Body, _ => stone.Shade };
            batch.FillTriangle(at - u, at + (v * (0.6f + b)), at + (u * (0.5f + c)), colour.WithAlpha(alpha));
        }
    }

    // A low puff that swells as the slabs land, thick enough to cover the change into rubble, then thins.
    private static void DrawDust(GeometryBatch batch, in Stone stone, Vector2 origin, float size, float age)
    {
        if (age < DustFrom)
        {
            return;
        }

        float grown = Math.Clamp((age - DustFrom) / (RubbleSeconds - DustFrom), 0f, 1f);
        float thinning = Math.Clamp((age - RubbleSeconds - 0.06f) / (Seconds - RubbleSeconds - 0.06f), 0f, 1f);
        byte alpha = thinning < 0.34f ? (byte)150 : thinning < 0.67f ? (byte)100 : (byte)50;
        for (int i = 0; i < Puffs; i++)
        {
            float side = (i / (float)(Puffs - 1) * 2f) - 1f;
            Vector2 at = new(side * (23f + (9f * grown) + (6f * thinning)), Ground + 4f - (11f * Share(i, 5)) - (6f * thinning));
            float radius = (3f + (7f * grown) + (4f * Share(i, 6))) * (1f - (0.3f * Math.Abs(side))) * (1f - (0.3f * thinning));
            ColorRgba dust = (i & 1) == 0 ? stone.Light : stone.Body;
            batch.FillCircle(origin + (at * size), radius * size, dust.WithAlpha(alpha), 9);
            batch.FillCircle(origin + ((at - new Vector2(radius * 0.25f, radius * 0.45f)) * size), radius * 0.55f * size, stone.Light.WithAlpha(alpha), 8);
        }
    }

    // A fixed number in [0, 1) for a piece, so that every break of a rock looks alike.
    private static float Share(int piece, int of) => (unchecked((uint)((piece + 1) * ((of * 7919) + 104729)) * 2654435761U) >> 16) / 65536f;

    private readonly record struct Slab(int Shape, Vector2 From, Vector2 To, float Spin, float Delay, bool Crowned);

    private readonly record struct Stone(ColorRgba Shade, ColorRgba Body, ColorRgba Light, ColorRgba Accent, ColorRgba AccentHigh);
}
