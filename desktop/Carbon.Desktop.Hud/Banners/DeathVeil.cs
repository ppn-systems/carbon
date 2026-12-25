// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The veil over the world of the dead: a blue-violet shade with a soft clear ellipse of
/// <see cref="ClearTilesWide"/> by <see cref="ClearTilesHigh"/> tiles around the body, so the fall is seen.
/// </summary>
internal static class DeathVeil
{
    public const byte Alpha = 110;
    public const float ClearTilesWide = 5f;
    public const float ClearTilesHigh = 3.5f;

    private const int Segments = 48;

    // Where the soft edge of the clearing ends, in clear radii.
    private const float Edge = 1.45f;

    private static readonly ColorRgba s_shade = new(18, 22, 40, Alpha);

    /// <summary>Draws the veil clear around <paramref name="body"/> for a tile of <paramref name="tile"/> canvas units.</summary>
    public static void Draw(GeometryBatch batch, int viewportWidth, int viewportHeight, Vector2 body, float tile, float opacity)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (opacity <= 0f)
        {
            return;
        }

        ColorRgba shade = s_shade.WithAlphaFactor(opacity);
        ColorRgba clear = shade.WithAlphaFactor(0f);
        Vector2 radius = new(ClearTilesWide * tile * 0.5f, ClearTilesHigh * tile * 0.5f);

        // Far enough to cover every corner of the screen from anywhere inside it.
        float reach = (viewportWidth + viewportHeight) * 1.5f;
        Vector2 way = Vector2.UnitX;
        for (int i = 1; i <= Segments; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / Segments);
            Vector2 next = new(cos, sin);
            Vector2 innerA = body + (way * radius);
            Vector2 innerB = body + (next * radius);
            Vector2 edgeA = body + (way * radius * Edge);
            Vector2 edgeB = body + (next * radius * Edge);
            batch.FillTriangle(innerA, edgeA, edgeB, clear, shade, shade);
            batch.FillTriangle(innerA, edgeB, innerB, clear, shade, clear);
            batch.FillTriangle(edgeA, body + (way * reach), body + (next * reach), shade, shade, shade);
            batch.FillTriangle(edgeA, body + (next * reach), edgeB, shade, shade, shade);
            way = next;
        }
    }
}
