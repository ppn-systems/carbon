// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>Draws the snow that lies on a roof: a cap across a sloped one, a thin layer along the rim of a flat one.</summary>
internal static class RoofSnowPainter
{
    /// <summary>UI: the colour of lying snow.</summary>
    internal static readonly ColorRgba Snow = new(232, 238, 248, 255);

    /// <summary>UI: depth of the layer along the upper rim of a flat roof, in world pixels.</summary>
    internal const float RimDepth = 7f;

    private static readonly ColorRgba s_drift = new(184, 196, 226, 255);

    /// <summary>UI: share of a sloped roof, from its top, that snow covers.</summary>
    internal static float DepthShare(bool ridgeAlongX) => ridgeAlongX ? 0.4f : 0.3f;

    /// <summary>
    /// Snow across the top of a sloped roof: <paramref name="depth"/> deep over the first <paramref name="lit"/> pixels of
    /// the width, <paramref name="shadeDepth"/> over the rest. Returns the quads it took.
    /// </summary>
    public static int Cap(GeometryBatch batch, float left, float top, float width, float lit, float depth, float shadeDepth, float alpha)
    {
        ColorRgba snow = Snow.WithAlphaFactor(alpha);
        batch.Fill(left, top, lit, depth, snow);
        if (lit < width)
        {
            batch.Fill(left + lit, top, width - lit, shadeDepth, snow);
        }

        int lumps = Math.Min((int)(width / 20f), 8);
        for (int i = 0; i < lumps; i++)
        {
            float at = (i * width / lumps) + (i * 7 % 9);
            batch.Fill(left + at, top + (at < lit - 12f ? depth : shadeDepth), 8f + (i * 5 % 7), 2f + (i % 3), snow);
        }

        // Blue shade in the drifts keeps a wide cap from reading as blank paper.
        ColorRgba drift = s_drift.WithAlphaFactor(alpha);
        for (int i = 0; i < 3; i++)
        {
            float x = left + (width * (0.1f + (0.3f * i)));
            float y = top + (depth * (i == 1 ? 0.45f : 0.2f));
            batch.Fill(x, y, 16f, 2f, drift);
            batch.Fill(x + 6f, y + 2f, 16f, 2f, drift);
        }

        return lumps + 8;
    }

    /// <summary>Snow on one run of an irregular roof, above <paramref name="snowLine"/>, with a ragged lower edge.</summary>
    public static void Run(GeometryBatch batch, float x, float y, float width, float height, float snowLine, float alpha)
    {
        float depth = MathF.Min(height, snowLine - y);
        if (depth <= 0f)
        {
            return;
        }

        ColorRgba snow = Snow.WithAlphaFactor(alpha);
        batch.Fill(x, y, width, depth, snow);
        if (depth < height)
        {
            batch.Fill(x + (width * 0.14f), y + depth, width * 0.22f, 3f, snow);
            batch.Fill(x + (width * 0.6f), y + depth, width * 0.16f, 2f, snow);
        }

        batch.Fill(x + (width * 0.3f), y + (depth * 0.35f), MathF.Min(16f, width * 0.4f), 2f, s_drift.WithAlphaFactor(alpha));
    }

    /// <summary>A thin layer along the rim of a flat roof, with its drifts in the corners.</summary>
    public static void Rim(GeometryBatch batch, float left, float top, float width, float height, float alpha)
    {
        ColorRgba snow = Snow.WithAlphaFactor(alpha);
        ColorRgba drift = s_drift.WithAlphaFactor(alpha);
        batch.Fill(left, top, width, RimDepth, snow);
        batch.Fill(left, top + RimDepth, 5f, height - RimDepth, snow);
        batch.Fill(left + width - 5f, top + RimDepth, 5f, height - RimDepth, drift);
        batch.Fill(left + 5f, top + height - 6f, width - 10f, 4f, snow);
        batch.Fill(left + 5f, top + RimDepth, 14f, 4f, snow);
        batch.Fill(left + 5f, top + RimDepth + 4f, 6f, 5f, snow);
        batch.Fill(left + width - 20f, top + RimDepth, 15f, 3f, snow);
    }
}
