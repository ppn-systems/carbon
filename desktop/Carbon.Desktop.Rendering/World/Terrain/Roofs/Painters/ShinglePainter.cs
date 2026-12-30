// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>
/// Shingles as a shade line per row and staggered joints in clusters. Rows and joints lie on a grid of the world, so the
/// runs of one roof line up. Every second row is shifted by half a shingle. About six joint clusters in ten are drawn,
/// and no column of clusters stays bare for more than three rows.
/// </summary>
internal static class ShinglePainter
{
    private const int Cluster = 3; // joints are drawn or left out in clusters of this many

    /// <summary>Draws the shingles of <paramref name="area"/> and takes their quads from <paramref name="budget"/>.</summary>
    public static void Draw(
        GeometryBatch batch, RectangleF area, ShingleSize size, bool joints, bool thatch, in RoofPalette p, ref int budget)
    {
        (float row, float shingle) = size;
        float right = area.X + area.Width;
        float bottom = area.Y + area.Height;
        ColorRgba highlight = p.Ridge.WithAlphaFactor(0.4f);
        for (int r = (int)MathF.Floor(area.Y / row); r * row < bottom && budget > 0; r++)
        {
            float y = MathF.Max(r * row, area.Y);
            if (r * row > area.Y)
            {
                batch.Fill(area.X, y - 1f, area.Width, 1f, p.Line);
                budget--;
                if (p.Sheen.A > 0)
                {
                    batch.Fill(area.X, y, area.Width, 1f, p.Sheen);
                    budget--;
                }
            }

            float depth = MathF.Min((r * row) + (thatch ? row + 3f : row - 1f), bottom) - y;
            if (!joints || depth < 2f)
            {
                continue;
            }

            float shift = (r & 1) * MathF.Floor(shingle * 0.5f);
            int first = (int)MathF.Ceiling((area.X + 2f - shift) / shingle);
            int last = (int)MathF.Floor((right - 3f - shift) / shingle);
            for (int c = first; c <= last && budget > 0; c++)
            {
                int cluster = (int)MathF.Floor(c / (float)Cluster);

                // A cluster cut down to one joint by the roof's edge would be a loose tick.
                int inRange = Math.Min(last, (cluster * Cluster) + Cluster - 1) - Math.Max(first, cluster * Cluster) + 1;
                if (inRange < 2 || !Drawn(cluster, r))
                {
                    continue;
                }

                float x = (c * shingle) + shift;
                batch.Fill(x, y, 1f, depth, p.Line);
                budget--;

                // A lit shingle is a fleck; on a large roof's wide shingles it would read as a hatch.
                if (shingle <= 2f * ShingleSize.ShingleWidth && c == cluster * Cluster && Mix(cluster, r) % 11u == 0u && budget > 0)
                {
                    batch.Fill(x + 1f, y, shingle - 1f, depth, highlight);
                    budget--;
                }
            }
        }
    }

    private static bool Drawn(int cluster, int row) =>
        ((row + (int)(Mix(cluster, 0) % 4u)) & 3) == 0 || Mix(cluster, row) % 100u < 47u;

    private static uint Mix(int x, int y)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1u) ^ ((uint)y * 0x85EBCA77u);
            h = (h ^ (h >> 15)) * 0x2C1B3C6Du;
            return h ^ (h >> 13);
        }
    }
}
