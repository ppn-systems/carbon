// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>
/// The ground under a tree: shade in three steps with a leafy edge (<see cref="CrownShadeShape"/>) and three holes of
/// light, a few fallen leaves or needles and, under some trees, two small ferns at the root. All of it is a function of
/// where the tree stands. The Low preset draws one step of shade and nothing else.
/// </summary>
internal static class CanopyShade
{
    // The shade steps darker inward: alpha 20, 40 and 60 of #121628, each step laid over the one before.
    private static readonly (float Scale, byte Alpha)[] s_steps = [(1f, 20), (0.74f, 22), (0.46f, 24)];
    private static readonly ColorRgba s_shade = new(0x12, 0x16, 0x28);
    private static readonly ColorRgba s_light = new(255, 244, 196, 34);

    // A snow pine stands on bright ground, which shows shade more.
    private const float SnowShade = 0.65f;

    // Low has one step: between the outer and the inner tone.
    private const byte LowAlpha = 44;

    // A fern as blocks of art pixels around its root: column, row, width and height.
    private static readonly (sbyte Column, sbyte Row, sbyte Columns, sbyte Rows)[] s_litFronds = [(0, -7, 1, 7), (-5, -5, 5, 2)];
    private static readonly (sbyte Column, sbyte Row, sbyte Columns, sbyte Rows)[] s_darkFronds = [(1, -4, 4, 2), (5, -3, 1, 2)];

    /// <summary>Gets how wide the shade is, half across: 1.1 times the drawn crown.</summary>
    public static float Radius(in MapProp tree) => tree.CanopyRadius * PropStance.CanopyScaleOf(in tree) * 1.1f;

    /// <summary>Gets whether any of the shade can be seen in the view.</summary>
    public static bool Touches(in MapProp tree, Vector2 min, Vector2 max)
    {
        float across = Radius(in tree) * 1.15f;
        float down = across * 0.5f;
        Vector2 at = tree.WorldPosition;
        return at.X + across >= min.X && at.X - across <= max.X && at.Y + down + tree.Radius >= min.Y && at.Y - down <= max.Y;
    }

    /// <summary>Gets how many leaves lie under the tree: 3 to 6.</summary>
    public static int LeafCount(uint seed) => 3 + (int)(seed % 4u);

    /// <summary>Gets whether two ferns grow at the root: three trees in ten.</summary>
    public static bool HasFerns(uint seed) => AmbientAnimator.Hash01(seed, 51) < 0.3f;

    /// <summary>Draws the ground under one tree.</summary>
    /// <param name="batch">The world batch.</param>
    /// <param name="tree">The tree.</param>
    /// <param name="rich">Medium and up: three steps, holes of light, litter and ferns.</param>
    public static void Draw(GeometryBatch batch, in MapProp tree, bool rich = true)
    {
        float pixel = WildPixels.Of(batch);
        uint seed = WildGrid.Seed(tree.WorldPosition, 0x534844u);
        float rx = Radius(in tree);
        float ry = rx * 0.38f;
        Vector2 centre = tree.WorldPosition + new Vector2(0f, tree.Radius * 0.6f);
        float depth = tree.Type == MapPropKind.SnowPine ? SnowShade : 1f;
        if (!rich)
        {
            DrawStep(batch, centre, rx, ry, seed, 0.9f, Toned(LowAlpha, depth), pixel);
            return;
        }

        foreach ((float scale, byte alpha) in s_steps)
        {
            DrawStep(batch, centre, rx, ry, seed, scale, Toned(alpha, depth), pixel);
        }

        DrawHoles(batch, centre, rx, ry, seed, pixel);
        DrawLitter(batch, in tree, seed, centre, rx, ry, pixel);
        if (HasFerns(seed) && tree.Type != MapPropKind.SnowPine)
        {
            float reach = tree.Radius * 0.55f;
            DrawFern(batch, centre + new Vector2(-reach - 3f, 1f), pixel);
            DrawFern(batch, centre + new Vector2(reach + 5f, 4f), pixel);
        }
    }

    private static ColorRgba Toned(byte alpha, float depth) => s_shade with { A = (byte)(alpha * depth) };

    private static void DrawStep(
        GeometryBatch batch, Vector2 centre, float rx, float ry, uint seed, float scale, ColorRgba color, float pixel)
    {
        float strip = CrownShadeShape.StripCells * pixel;
        int count = CrownShadeShape.Strips(ry * scale / pixel);
        Span<ShadeStrip> strips = stackalloc ShadeStrip[CrownShadeShape.MaxStrips];
        strips = strips[..count];
        CrownShadeShape.Write(seed, (int)MathF.Round(rx / pixel), scale, strips);
        Vector2 middle = WildPixels.Snap(centre, pixel);
        float top = middle.Y - (count * 0.5f * strip);
        int from = 0;
        for (int i = 1; i <= count; i++)
        {
            // Rows of the same reach are one quad.
            if (i < count && strips[i] == strips[from])
            {
                continue;
            }

            float width = (strips[from].Left + strips[from].Right) * pixel;
            if (width > 0f)
            {
                batch.FillRectangle(new RectangleF(middle.X - (strips[from].Left * pixel), top + (from * strip), width, (i - from) * strip), color);
            }

            from = i;
        }
    }

    // Three small patches where light falls through, spread round the trunk and never on it.
    private static void DrawHoles(GeometryBatch batch, Vector2 centre, float rx, float ry, uint seed, float pixel)
    {
        for (int h = 0; h < 3; h++)
        {
            float side = h == 1 ? 1f : -1f;
            Vector2 at = centre + new Vector2(
                side * rx * (0.3f + (0.35f * AmbientAnimator.Hash01(seed, 170 + h))),
                (h == 2 ? 0.35f : AmbientAnimator.Hash01(seed, 180 + h) - 0.5f) * ry);
            WildPixels.Box(batch, at, (h == 1 ? 3f : 5f) * pixel, 2f * pixel, s_light, pixel);
            if (h == 1 && (seed & 1u) == 0u)
            {
                // Under half of the crowns the middle gap lets a second speck through beside it.
                WildPixels.Box(batch, at + new Vector2(3f * pixel, -2f * pixel), 2f * pixel, 2f * pixel, s_light, pixel);
            }
        }
    }

    // Fallen leaves in a loose cluster off the trunk; needles are short dashes, palms drop a few dry blades.
    private static void DrawLitter(GeometryBatch batch, in MapProp tree, uint seed, Vector2 centre, float rx, float ry, float pixel)
    {
        ColorRgba color = LitterColor(tree.Type);
        bool needles = tree.Type is MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree;
        float angle = AmbientAnimator.Hash01(seed, 52) * MathF.Tau;
        Vector2 cluster = centre + new Vector2(MathF.Cos(angle) * rx * 0.55f, MathF.Abs(MathF.Sin(angle)) * ry * 0.6f);
        int count = LeafCount(seed);
        for (int i = 0; i < count; i++)
        {
            Vector2 at = cluster + new Vector2(
                (AmbientAnimator.Hash01(seed, 60 + i) - 0.5f) * rx * 0.7f,
                (AmbientAnimator.Hash01(seed, 70 + i) - 0.5f) * ry * 0.9f);
            WildPixels.Box(batch, at, needles ? 3f * pixel : 3f, needles ? pixel : 2f, color, pixel);
        }
    }

    private static ColorRgba LitterColor(MapPropKind type)
    {
        if (type == MapPropKind.SnowPine)
        {
            return new ColorRgba(52, 104, 96, 220);
        }

        if (type == MapPropKind.PineTree)
        {
            return new ColorRgba(120, 98, 50, 230);
        }

        if (type == MapPropKind.PalmTree)
        {
            return new ColorRgba(168, 138, 70, 230);
        }

        if (type == MapPropKind.CherryBlossomTree)
        {
            return new ColorRgba(244, 168, 204, 230);
        }

        if (type == MapPropKind.BirchTree)
        {
            return new ColorRgba(206, 176, 66, 230);
        }

        return type == MapPropKind.WillowTree ? new ColorRgba(110, 148, 72, 230) : new ColorRgba(150, 120, 52, 230);
    }

    // Three fronds from one crown: they arch out and droop at their tips, lit from the upper left, on a soft root shadow.
    private static void DrawFern(GeometryBatch batch, Vector2 root, float pixel)
    {
        ColorRgba ground = new(18, 22, 40, 120);
        ColorRgba dark = new(46, 98, 66);
        ColorRgba lit = new(116, 170, 88);
        Vector2 origin = WildPixels.Snap(root, pixel);

        WildPixels.Block(batch, origin, -3, 0, 7, 1, ground, pixel);
        foreach ((sbyte column, sbyte row, sbyte columns, sbyte rows) in s_litFronds)
        {
            WildPixels.Block(batch, origin, column, row, columns, rows, lit, pixel);
        }

        foreach ((sbyte column, sbyte row, sbyte columns, sbyte rows) in s_darkFronds)
        {
            WildPixels.Block(batch, origin, column, row, columns, rows, dark, pixel);
        }
    }
}
