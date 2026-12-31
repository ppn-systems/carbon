// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>The stone chimney over a stove, with its smoke.</summary>
internal static class ChimneyPainter
{
    /// <summary>The most quads a chimney costs.</summary>
    internal const int Quads = 8;

    private const float SmokeSeconds = 2.2f;
    private const float SmokeRise = 24f;

    /// <summary>Draws the chimney over tile (<paramref name="stoveX"/>, <paramref name="stoveY"/>).</summary>
    public static void Draw(GeometryBatch batch, int stoveX, int stoveY, float tileSize, in RoofPalette p, float time, float alpha, in WindField wind)
    {
        float cx = ((stoveX + 0.5f) * tileSize) - 6f;
        float cy = (stoveY * tileSize) - RoofGeometry.Lift - 6f;
        batch.Fill(cx - 1f, cy - 1f, 14f, 16f, p.Outline);
        batch.Fill(cx, cy + 3f, 8f, 11f, FacadeRenderer.Stone.WithAlphaFactor(alpha));
        batch.Fill(cx + 8f, cy + 3f, 4f, 11f, FacadeRenderer.StoneShade.WithAlphaFactor(alpha));
        batch.Fill(cx - 1f, cy - 1f, 14f, 4f, new ColorRgba(176, 180, 190, 255).WithAlphaFactor(alpha));
        batch.Fill(cx + 3f, cy, 6f, 2f, p.Outline);

        // Three square puffs of whole cells that grow as they rise and are carried east.
        float cell = WildPixels.Of(batch);
        Vector2 flue = new(cx + 6f, cy - 4f);
        for (int k = 0; k < 3; k++)
        {
            float phase = ((time / SmokeSeconds) + (k / 3f)) % 1f;
            float size = WildPixels.Length(4f + (4f * phase), cell);
            Vector2 at = WildPixels.Snap(
                flue + new Vector2(SmokeDrift.Of(in wind, flue, phase * SmokeSeconds) - (size * 0.5f), (-phase * SmokeRise) - (size * 0.5f)),
                cell);
            batch.Fill(at.X, at.Y, size, size, new ColorRgba(214, 216, 224, (byte)(150f * (1f - phase))).WithAlphaFactor(alpha));
        }
    }
}
