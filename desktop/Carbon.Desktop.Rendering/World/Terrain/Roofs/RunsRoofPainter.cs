// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>The roof of an irregular room, run by run of <see cref="IrregularRoofLayout"/>.</summary>
internal sealed class RunsRoofPainter(float tileSize, IrregularRoofLayout layout)
{
    /// <summary>
    /// Draws the runs of the roof that end on <paramref name="bottomRow"/>. The shingles are sized for the whole roof at
    /// <paramref name="budget"/> quads, and <paramref name="spent"/> adds up those of its rows drawn so far, so that the
    /// rows together stay within them.
    /// </summary>
    public void Draw(
        GeometryBatch batch, int room, int bottomRow, RoofStyle style, float alpha, int budget, ref int spent, bool joints, bool snowed)
    {
        RoofPalette p = RoofPalette.For(style).Faded(alpha);
        IrregularRoof roof = layout.RoofOf(room);
        ReadOnlySpan<RoofRun> runs = layout.RunsOf(room);
        if (runs.IsEmpty)
        {
            return; // every tile of the room is marked "no roof"
        }

        bool ridgeX = roof.RidgeX;
        float mid = roof.Mid;

        budget -= runs.Length * (snowed ? 8 : 4); // two halves and two ridge quads at most, and the snow over them
        float snowLine = snowed
            ? (runs[0].Row * tileSize) - RoofGeometry.Lift + 1f + this.SnowDepth(style, roof.BottomRow - runs[0].Row, ridgeX)
            : float.MinValue;
        ShingleSize size = ShingleSize.Fit(roof.Area, roof.Height, budget, joints, p.LinesPerRow);
        int left = budget - spent;
        for (int i = 0; i < runs.Length; i++)
        {
            RoofRun run = runs[i];
            if (run.Row + run.Rows - 1 != bottomRow)
            {
                continue;
            }

            float tall = layout.HeightOf(in run);
            float x = run.X0 * tileSize;
            float width = (run.X1 - run.X0) * tileSize;
            float y = (run.Row * tileSize) - RoofGeometry.Lift + 1f;
            float lit = Math.Clamp(ridgeX ? mid - y : mid - x, 0f, ridgeX ? tall : width);
            if (lit > 0f)
            {
                batch.Fill(x, y, ridgeX ? width : lit, ridgeX ? lit : tall, p.Light);
            }

            if (lit < (ridgeX ? tall : width))
            {
                batch.Fill(ridgeX ? x : x + lit, ridgeX ? y + lit : y, ridgeX ? width : width - lit, ridgeX ? tall - lit : tall, p.Dark);
            }

            ShinglePainter.Draw(batch, new RectangleF(x, y, width, tall), size, joints, style == RoofStyle.Thatch, in p, ref left);
            RoofSnowPainter.Run(batch, x, y, width, tall, snowLine, alpha);
            if (ridgeX ? mid >= y && mid < y + tall : mid > x && mid < x + width)
            {
                batch.Fill(ridgeX ? x : mid - 2f, ridgeX ? mid - 2f : y, ridgeX ? width : 2f, ridgeX ? 2f : tall, p.Ridge);
                batch.Fill(ridgeX ? x : mid, ridgeX ? mid : y, ridgeX ? width : 2f, ridgeX ? 2f : tall, p.Fascia);
            }
        }

        spent = budget - left;
    }

    // The snow from the top of the first row: a rim on a clay roof, a cap on any other.
    private float SnowDepth(RoofStyle style, int rows, bool ridgeX) =>
        style == RoofStyle.FlatClay ? RoofSnowPainter.RimDepth : MathF.Floor(rows * tileSize * RoofSnowPainter.DepthShare(ridgeX));
}
