// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Marks;

/// <summary>
/// Draws the snow that lies on a roof: over most of both slopes of a sloped one, ending in broken steps with tongues over
/// the eave, and a drift along the rim of a flat one.
/// </summary>
internal static class RoofSnowPainter
{
    /// <summary>UI: the colour of lying snow on the slope facing the light.</summary>
    internal static readonly ColorRgba Snow = new(232, 238, 248, 255);

    /// <summary>UI: the colour of lying snow on the slope facing away.</summary>
    internal static readonly ColorRgba Shade = new(196, 206, 228, 255);

    /// <summary>UI: depth of the layer along the upper rim of a flat roof, in world pixels.</summary>
    internal const float RimDepth = 7f;

    private const float FreshCloses = 0.7f;

    // Room the ragged sides of a cover move in, in world units.
    private const float SideRoom = 6f;

    private const float Px = ArtPixels.Size;

    private static readonly ColorRgba s_hollow = new(154, 166, 200, 255);

    /// <summary>
    /// Snow on a piece of a sloped roof: columns of different lengths, lit on one slope and shaded on the other, a crest
    /// line along the ridge. At an edge named in <paramref name="open"/> the roof shows past the snow. Returns the quads.
    /// </summary>
    public static int Cover(GeometryBatch batch, RectangleF roof, in SnowSlopes slopes, SnowEdge open, float alpha, float fresh = 0f)
    {
        ColorRgba lit = Snow.WithAlphaFactor(alpha);
        ColorRgba shaded = Shade.WithAlphaFactor(alpha);
        ColorRgba hollow = s_hollow.WithAlphaFactor(alpha);
        // Fresh snow closes most of each bare run, not all of it: a roof closed to its rim reads as blank paper.
        float bare = 1f - (FreshCloses * fresh);
        float room = SnowLine.Snap(SideRoom * bare);
        float left = roof.X + ((open & SnowEdge.Left) != 0 ? room : 0f);
        float right = roof.X + roof.Width - ((open & SnowEdge.Right) != 0 ? room : 0f);
        uint seed = RoofHash.Of(roof.X, roof.Y);
        int quads = 0;

        float x = left;
        for (int i = 0; x < right; i++)
        {
            (_, float width, float from, float to) = SnowLine.ColumnAt(roof, open, x, right, i, bare);
            quads += Column(batch, x, width, from, to, in slopes, lit, shaded);
            if ((open & SnowEdge.Bottom) != 0)
            {
                // The thickness of the layer, in shade under its lip.
                batch.Fill(x, to, width, Px, hollow);
                quads++;
            }

            x += width;
        }

        quads += Sides(batch, roof, in slopes, open, seed, lit, shaded, room);
        quads += Crest(batch, left, right, roof, open, in slopes, lit, hollow);

        // Small hollows in the drifts keep a wide cap from reading as blank paper.
        for (int i = 0; i < 2 && right - left > 24f; i++)
        {
            float along = (seed >> (3 + (i * 7))) % 16u / 16f;
            float hx = left + SnowLine.Snap((right - left - 18f) * along);
            float hy = roof.Y + SnowLine.Snap(roof.Height * (i == 0 ? 0.28f : 0.62f));
            batch.Fill(hx, hy, 9f, Px, hollow);
            batch.Fill(hx + 6f, hy + Px, 9f, Px, hollow);
            quads += 2;
        }

        return quads;
    }

    /// <summary>About the quads <see cref="Cover"/> takes, for the budget of the shingles under it.</summary>
    public static int QuadsAbout(RectangleF roof, SnowEdge open)
    {
        int columns = (int)(roof.Width / (10.5f * Px)) + 1;
        int sides = (((open & SnowEdge.Left) != 0 ? 1 : 0) + ((open & SnowEdge.Right) != 0 ? 1 : 0)) * (int)(roof.Height / 16f);
        return (columns * 3) + sides + 6;
    }

    /// <summary>A drift along the rim of a flat roof, deepest where it gathers in the upper left corner.</summary>
    public static void Rim(GeometryBatch batch, float left, float top, float width, float height, float alpha)
    {
        ColorRgba snow = Snow.WithAlphaFactor(alpha);
        ColorRgba shaded = Shade.WithAlphaFactor(alpha);
        ColorRgba hollow = s_hollow.WithAlphaFactor(alpha);
        uint seed = RoofHash.Of(left, top);

        // Along the top and down the left, in broken steps.
        float x = left;
        for (int i = 0; x < left + width; i++)
        {
            float run = MathF.Min(left + width - x, 9f + ((seed >> (i % 11)) % 3u * 3f));
            float depth = RimDepth - Px + ((i + (seed % 3u)) % 3u * Px);
            batch.Fill(x, top, run, depth, snow);
            batch.Fill(x, top + depth, run, Px, hollow);
            x += run;
        }

        float y = top + RimDepth;
        for (int i = 0; y < top + height; i++)
        {
            float run = MathF.Min(top + height - y, 9f + ((seed >> (i % 7)) % 3u * 3f));
            batch.Fill(left, y, 4.5f + ((i + (seed % 2u)) % 3u * Px), run, snow);
            y += run;
        }

        // Thinner and in shade on the two far sides.
        batch.Fill(left + width - 4.5f, top + RimDepth + Px, 4.5f, height - RimDepth - Px, shaded);
        batch.Fill(left + 6f, top + height - 4.5f, width - 10.5f, 4.5f, shaded);

        // The corner the wind leaves it in.
        batch.Fill(left, top + RimDepth, 18f, 4.5f, snow);
        batch.Fill(left, top + RimDepth + 4.5f, 12f, 4.5f, snow);
        batch.Fill(left, top + RimDepth + 9f, 7.5f, 4.5f, snow);
        batch.Fill(left + 6f, top + RimDepth + 9f, 6f, Px, hollow);
    }

    // A column of snow in the colour of the slope each part of it lies on.
    private static int Column(
        GeometryBatch batch, float x, float width, float from, float to, in SnowSlopes slopes, ColorRgba lit, ColorRgba shaded)
    {
        if (to <= from)
        {
            return 0;
        }

        if (!slopes.RidgeAlongX)
        {
            float onLit = Math.Clamp(slopes.Ridge - x, 0f, width);
            if (onLit > 0f)
            {
                batch.Fill(x, from, onLit, to - from, lit);
            }

            if (onLit < width)
            {
                batch.Fill(x + onLit, from, width - onLit, to - from, shaded);
            }

            return onLit > 0f && onLit < width ? 2 : 1;
        }

        float above = Math.Clamp(slopes.Ridge - from, 0f, to - from);
        if (above > 0f)
        {
            batch.Fill(x, from, width, above, lit);
        }

        if (above < to - from)
        {
            batch.Fill(x, from + above, width, to - from - above, shaded);
        }

        return above > 0f && above < to - from ? 2 : 1;
    }

    // Tabs of snow past the columns on the two sides, so no side of the cover is one straight line.
    private static int Sides(
        GeometryBatch batch, RectangleF roof, in SnowSlopes slopes, SnowEdge open, uint seed, ColorRgba lit, ColorRgba shaded, float room)
    {
        float top = roof.Y + SnowLine.Snap(roof.Height * 0.12f);
        float bottom = roof.Y + roof.Height - SnowLine.Snap(roof.Height * 0.3f);
        int quads = 0;
        for (int side = 0; side < 2; side++)
        {
            if ((open & (side == 0 ? SnowEdge.Left : SnowEdge.Right)) == 0)
            {
                continue;
            }

            float y = top;
            for (int i = 0; y < bottom; i++)
            {
                float run = MathF.Min(bottom - y, Px * (5 + (int)((seed >> ((i + (side * 5)) % 13)) % 4u)));
                float reach = Px * (int)((seed + (uint)((i * 3) + side)) % 4u);
                if (reach > 0f)
                {
                    float x = side == 0 ? roof.X + room - reach : roof.X + roof.Width - room;
                    bool onLit = slopes.RidgeAlongX ? y + (run * 0.5f) < slopes.Ridge : x < slopes.Ridge;
                    batch.Fill(x, y, reach, run, onLit ? lit : shaded);
                    quads++;
                }

                y += run;
            }
        }

        return quads;
    }

    // The snow piled on the ridge: a lit line with its own hollow on the far side.
    private static int Crest(
        GeometryBatch batch, float left, float right, RectangleF roof, SnowEdge open, in SnowSlopes slopes, ColorRgba lit, ColorRgba hollow)
    {
        if (slopes.RidgeAlongX)
        {
            if (slopes.Ridge < roof.Y || slopes.Ridge >= roof.Y + roof.Height)
            {
                return 0;
            }

            batch.Fill(left, slopes.Ridge - (2f * Px), right - left, 2f * Px, lit);
            batch.Fill(left, slopes.Ridge, right - left, Px, hollow);
            return 2;
        }

        if (slopes.Ridge <= roof.X || slopes.Ridge > roof.X + roof.Width)
        {
            return 0;
        }

        // Short of the eave and the upper rim only where the roof ends there: between two pieces of a roof it runs on.
        float top = roof.Y + ((open & SnowEdge.Top) != 0 ? Px : 0f);
        float bottom = roof.Y + ((open & SnowEdge.Bottom) != 0 ? Px + SnowLine.Snap(roof.Height * 0.7f) : roof.Height);
        batch.Fill(slopes.Ridge - (2f * Px), top, 2f * Px, bottom - top, lit);
        batch.Fill(slopes.Ridge, top, Px, bottom - top, hollow);
        return 2;
    }
}
