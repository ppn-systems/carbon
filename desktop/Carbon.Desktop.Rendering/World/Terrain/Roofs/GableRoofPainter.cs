// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Two shingled slopes under a ridge cap. The ridge runs along the long side; the slope facing north or west is lit, the
/// other in shade. Shingle rows run across the screen on every roof: vertical rows read as stripes.
/// </summary>
internal static class GableRoofPainter
{
    public static void Draw(
        GeometryBatch batch, RoofStyle style, in RoofPalette p, RectangleF roof, int budget, float alpha, bool joints, bool snowed)
    {
        float left = roof.X;
        float top = roof.Y;
        float w = roof.Width;
        float h = roof.Height;
        bool ridgeX = w >= h;
        float half = MathF.Floor((ridgeX ? h : w) * 0.5f);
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

        // Snow lies on the lit slope of a long roof; a tall one holds it across the top, deeper on the lit side.
        float depth = snowed ? MathF.Floor(h * RoofSnowPainter.DepthShare(ridgeX)) : 0f;
        float shadeDepth = ridgeX ? depth : MathF.Floor(depth * 0.6f);
        if (snowed)
        {
            budget -= RoofSnowPainter.Cap(batch, left, top, w, ridgeX ? w : MathF.Floor(w * 0.5f), depth, shadeDepth, alpha);
        }

        bool thatch = style == RoofStyle.Thatch;
        ShingleSize size = ShingleSize.Fit(w * (h - depth), h - depth, budget, joints, p.LinesPerRow);
        if (ridgeX)
        {
            ShinglePainter.Draw(batch, new RectangleF(left, top + depth, w, h - depth - 2f), size, joints, thatch, in p, ref budget);
        }
        else
        {
            ShinglePainter.Draw(batch, new RectangleF(left, top + depth, half, h - depth - 2f), size, joints, thatch, in p, ref budget);
            ShinglePainter.Draw(
                batch, new RectangleF(left + half, top + shadeDepth, w - half, h - shadeDepth - 2f), size, joints, thatch, in p, ref budget);
        }

        // Ridge cap: a lit side and a dark one.
        ColorRgba litSide = snowed ? RoofSnowPainter.Snow.WithAlphaFactor(alpha) : p.Ridge;
        if (ridgeX)
        {
            batch.Fill(left, top + half - 2f, w, 2f, litSide);
            batch.Fill(left, top + half, w, 2f, p.Fascia);
        }
        else
        {
            batch.Fill(left + half - 2f, top, 2f, h, litSide);
            batch.Fill(left + half, top, 2f, h, p.Fascia);
        }
    }
}
