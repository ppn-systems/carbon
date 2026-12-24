// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// The ground under a tree: a stepped ellipse of shade, a few fallen leaves or needles and, under some trees, two small
/// ferns at the root. All of it is a function of where the tree stands.
/// </summary>
internal static class CanopyShade
{
    private static readonly ColorRgba s_shade = new(10, 20, 28, 46);

    /// <summary>Gets how wide the shade is, half across: 1.1 times the drawn crown.</summary>
    public static float Radius(in MapProp tree) => tree.CanopyRadius * VectorPropRenderer.CanopyScale(in tree) * 1.1f;

    /// <summary>Gets how many leaves lie under the tree: 3 to 6.</summary>
    public static int LeafCount(uint seed) => 3 + (int)(seed % 4u);

    /// <summary>Gets whether two ferns grow at the root: three trees in ten.</summary>
    public static bool HasFerns(uint seed) => AmbientAnimator.Hash01(seed, 51) < 0.3f;

    /// <summary>Draws the ground under one tree.</summary>
    public static void Draw(GeometryBatch batch, in MapProp tree)
    {
        float pixel = WildPixels.Of(batch);
        uint seed = WildGrid.Seed(tree.WorldPosition, 0x534844u);
        float rx = Radius(in tree);
        float ry = rx * 0.42f;
        Vector2 centre = tree.WorldPosition + new Vector2(0f, tree.Radius * 0.6f);

        float step = 2f * pixel;
        int rows = (int)MathF.Ceiling(ry / step);
        float top = MathF.Round(centre.Y / pixel) * pixel;
        for (int row = -rows; row < rows; row++)
        {
            float mid = (row + 0.5f) / rows;
            float half = MathF.Round(rx * MathF.Sqrt(MathF.Max(0f, 1f - (mid * mid))) / step) * step;
            float left = MathF.Round((centre.X - half) / pixel) * pixel;
            batch.FillRectangle(new RectangleF(left, top + (row * step), half * 2f, step), s_shade);
        }

        DrawLitter(batch, in tree, seed, centre, rx, ry, pixel);
        if (HasFerns(seed) && tree.Type != MapPropKind.SnowPine)
        {
            float reach = tree.Radius * 0.55f;
            DrawFern(batch, centre + new Vector2(-reach - 3f, 1f), pixel);
            DrawFern(batch, centre + new Vector2(reach + 5f, 4f), pixel);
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

    private static void DrawFern(GeometryBatch batch, Vector2 root, float pixel)
    {
        ColorRgba outline = new(15, 23, 42, 220);
        ColorRgba dark = new(42, 92, 70);
        ColorRgba lit = new(108, 160, 86);
        for (int side = -1; side <= 1; side++)
        {
            for (int k = 1; k <= 3; k++)
            {
                // Three fronds: each climbs and then droops at its tip.
                Vector2 at = root + new Vector2(side * k * 2f, side == 0 ? -k * 2.4f : -(k == 3 ? 3.4f : k * 2f));
                WildPixels.Box(batch, at + new Vector2(0f, pixel), 3f, 2f, outline, pixel);
                WildPixels.Box(batch, at, 3f, 2f, side < 0 || k == 3 ? lit : dark, pixel);
            }
        }

        WildPixels.Box(batch, root, 4f, 2f, dark, pixel);
    }
}
