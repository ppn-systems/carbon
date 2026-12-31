// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>
/// Two shingled slopes under a ridge cap. The ridge runs along the long side; the slope facing north or west is lit, the
/// other in shade. Shingle rows run across the screen on every roof: vertical rows read as stripes.
/// </summary>
internal static class GableRoofPainter
{
    public static void Draw(
        GeometryBatch batch, RoofStyle style, in RoofPalette p, RectangleF roof, int budget, float alpha, bool joints, in RoofSky sky)
    {
        float left = roof.X;
        float top = roof.Y;
        float w = roof.Width;
        float h = roof.Height;
        bool ridgeX = w >= h;
        float half = MathF.Floor((ridgeX ? h : w) * 0.5f);
        if (sky.Snowed)
        {
            budget -= (int)(w / 4f) + 24; // the snow that goes over the shingles
        }

        if (ridgeX)
        {
            batch.Fill(left, top, w, half, p.Light);
            batch.Fill(left, top + half, w, h - half, p.Dark);
        }
        else
        {
            batch.Fill(left, top, half, h, p.Light);
            batch.Fill(left + half, top, w - half, h, p.Dark);
        }

        bool thatch = style == RoofStyle.Thatch;
        ShingleSize size = ShingleSize.Fit(w * h, h, budget, joints, p.LinesPerRow);
        if (ridgeX)
        {
            ShinglePainter.Draw(batch, new RectangleF(left, top, w, h - 2f), size, joints, thatch, in p, ref budget);
        }
        else
        {
            ShinglePainter.Draw(batch, new RectangleF(left, top, half, h - 2f), size, joints, thatch, in p, ref budget);
            ShinglePainter.Draw(batch, new RectangleF(left + half, top, w - half, h - 2f), size, joints, thatch, in p, ref budget);
        }

        if (sky.Snowed)
        {
            _ = RoofSnowPainter.Cover(batch, roof, new SnowSlopes(ridgeX, (ridgeX ? top : left) + half), SnowEdge.All, alpha, sky.Fresh);
            return;
        }

        // Ridge cap: a lit side and a dark one.
        if (ridgeX)
        {
            batch.Fill(left, top + half - 2f, w, 2f, p.Ridge);
            batch.Fill(left, top + half, w, 2f, p.Fascia);
        }
        else
        {
            batch.Fill(left + half - 2f, top, 2f, h, p.Ridge);
            batch.Fill(left + half, top, 2f, h, p.Fascia);
        }
    }
}
