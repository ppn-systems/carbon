// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// The light of a reveal, in square cells of flat colour kept inside the stage: the picture that is opened breaking apart,
/// and around a thing what its rarity earns: nothing for a common one, a few cells, clusters of cells, and for the highest
/// also a burst that falls and goes out. A frame allocates nothing.
/// </summary>
internal static class RevealLightPainter
{
    private const float Grid = 6f;
    private const int ShardCells = 120;
    private const int FallCells = 40;
    private const float GlintsPerSecond = 2.4f;
    // Item shapes span about [-10, 10] (VectorRigRenderer.DrawItemIcon).
    private const float DesignAcross = 20f;
    private const float BurstSeconds = 0.6f;
    private const float FallSeconds = 1.1f;

    // Cells that touch, so a cluster reads as one thing, and places far apart and unevenly, so the stage between is bare.
    private static readonly (float X, float Y, float Side)[] s_cluster =
        [(0f, 0f, 10f), (8f, -6f, 6f), (-8f, 4f, 6f), (2f, 10f, 4f), (14f, 2f, 4f), (-6f, -10f, 4f)];

    private static readonly (float Angle, float Far)[] s_places = [(3.55f, 1.02f), (5.75f, 0.9f), (0.75f, 1.06f)];

    /// <summary>
    /// The picture that is opened broken into cells of its own colours, <paramref name="age"/> seconds after the burst:
    /// each starts where its colour was, flies out, falls and goes out.
    /// </summary>
    public static void Shatter(GeometryBatch batch, in RectangleF stage, Vector2 center, CompiledItemVectorArt art, float size, float age)
    {
        ArgumentNullException.ThrowIfNull(art);
        CompiledVectorShape[] shapes = art.Shapes;
        if (age < 0f || age >= BurstSeconds || shapes.Length == 0)
        {
            return;
        }

        float unit = size / DesignAcross;
        float t = age / BurstSeconds;
        for (int i = 0; i < ShardCells; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i % shapes.Length];
            Vector2 from = PointIn(in shape, i) * unit;

            // Outward from where it was, and a little upward at first.
            Vector2 way = from + (new Vector2(MathF.Cos(i * 2.399963f), MathF.Sin(i * 2.399963f)) * 14f);
            way = Vector2.Normalize(way == Vector2.Zero ? Vector2.UnitY : way);
            float speed = 150f + (i * 37 % 13 * 20f);
            Vector2 at = center + from + (way * speed * age * (1f - (0.35f * t)));
            at.Y += (420f * age * age) - (90f * age);
            float side = (10f + (i * 7 % 3 * 2f)) * MathF.Min(1f, (1f - t) * 1.6f);
            Cell(batch, in stage, at, side, shape.Color);
        }
    }

    /// <summary>
    /// The cells around a thing of <paramref name="rarity"/>, come as far as <paramref name="light"/> says: a few small
    /// clusters with bare stage between them, which wander and glint one after another. Drawn before the thing.
    /// </summary>
    public static void Around(
        GeometryBatch batch, in RectangleF stage, Vector2 center, byte rarity, ColorRgba tint, float light, float time)
    {
        if (light <= 0f || rarity == (byte)ItemRarity.Common)
        {
            return;
        }

        int clusters = rarity == (byte)ItemRarity.Uncommon ? 1 : rarity == (byte)ItemRarity.Rare ? 2 : 3;
        bool high = rarity >= (byte)ItemRarity.Legendary;
        float come = 1f - ((1f - light) * (1f - light) * (1f - light));
        ColorRgba pale = Mix(tint, UiPalette.TextPrimary, 0.6f);
        for (int k = 0; k < clusters; k++)
        {
            (float angle, float far) = s_places[k];
            angle += MathF.Sin((time * 0.9f) + (k * 2.1f)) * 0.2f;
            far *= 1f + (MathF.Sin((time * 1.3f) + (k * 4.2f)) * 0.06f);
            Vector2 middle = center + (new Vector2(MathF.Cos(angle) * 108f, MathF.Sin(angle) * 84f) * far * (0.5f + (0.5f * come)));

            // Each glints in its turn and is quiet while the others do.
            float since = (time * GlintsPerSecond) - k;
            since -= MathF.Floor(since / 3f) * 3f;
            float glint = since < 1f ? MathF.Sin(since * MathF.PI) : 0f;

            float flip = k % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < s_cluster.Length; i++)
            {
                (float x, float y, float side) = s_cluster[i];
                ColorRgba tone = i < 2 ? Mix(tint, pale, glint) : tint;
                Cell(
                    batch, in stage, middle + new Vector2(x * flip, y), side * (high ? 1.35f : 1f) * (1f + (0.4f * glint)),
                    tone.WithAlphaFactor(light * (i < 2 ? 1f : 0.65f)));
            }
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
            // Specks too small to read as cells are left out.
            if (size >= 4f)
            {
                Cell(batch, in stage, at, size, i % 3 == 0 ? pale : tint);
            }
        }
    }

    // A point of the shape's own area, in design units, a different one for each index.
    private static Vector2 PointIn(in CompiledVectorShape shape, int index)
    {
        float a = index * 0.618034f;
        a -= MathF.Floor(a);
        float b = index * 0.754877f;
        b -= MathF.Floor(b);
        if (shape.Kind == VectorShapeKind.Polygon && shape.PolygonPoints is { Length: > 0 } points)
        {
            Vector2 middle = default;
            foreach (Vector2 point in points)
            {
                middle += point;
            }

            middle /= points.Length;
            return Vector2.Lerp(middle, points[index % points.Length], a);
        }

        return shape.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line
            ? Vector2.Lerp(shape.P0, shape.P1, a)
            : shape.P0 + (shape.P1 * new Vector2(a - 0.5f, b - 0.5f));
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
