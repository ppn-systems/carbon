// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>The roof of an irregular room, run by run of <see cref="IrregularRoofLayout"/>.</summary>
internal sealed class RunsRoofPainter(float tileSize, IrregularRoofLayout layout, RoofArea area)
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

        budget -= runs.Length * 4; // two halves and two ridge quads at most
        if (snowed && style != RoofStyle.FlatClay)
        {
            foreach (ref readonly RoofRun run in runs)
            {
                budget -= ((run.X1 - run.X0) * 10) + 8; // the snow over them
            }
        }

        ShingleSize size = ShingleSize.Fit(roof.Area, roof.Height, budget, joints, p.LinesPerRow);
        int left = budget - spent;
        for (int i = 0; i < runs.Length; i++)
        {
            RoofRun run = runs[i];
            if (run.Row + run.Rows - 1 != bottomRow)
            {
                continue;
            }

            RectangleF rect = area.RectOf(in run);
            (float x, float y, float width, float tall) = rect;
            float lit = Math.Clamp(ridgeX ? mid - y : mid - x, 0f, ridgeX ? tall : width);
            if (lit > 0f)
            {
                batch.Fill(x, y, ridgeX ? width : lit, ridgeX ? lit : tall, p.Light);
            }

            if (lit < (ridgeX ? tall : width))
            {
                batch.Fill(ridgeX ? x : x + lit, ridgeX ? y + lit : y, ridgeX ? width : width - lit, ridgeX ? tall - lit : tall, p.Dark);
            }

            ShinglePainter.Draw(batch, rect, size, joints, style == RoofStyle.Thatch, in p, ref left);
            if (snowed)
            {
                this.Snow(batch, runs, in run, style, new SnowSlopes(ridgeX, mid), alpha);
            }

            // Snow has its own crest along the ridge; a clay roof takes none there.
            if ((!snowed || style == RoofStyle.FlatClay) && (ridgeX ? mid >= y && mid < y + tall : mid > x && mid < x + width))
            {
                batch.Fill(ridgeX ? x : mid - 2f, ridgeX ? mid - 2f : y, ridgeX ? width : 2f, ridgeX ? 2f : tall, p.Ridge);
                batch.Fill(ridgeX ? x : mid, ridgeX ? mid : y, ridgeX ? width : 2f, ridgeX ? 2f : tall, p.Fascia);
            }
        }

        spent = budget - left;
    }

    // Snow on one run, tile column by tile column: the roof shows only where the column has no roof beyond it.
    private void Snow(GeometryBatch batch, ReadOnlySpan<RoofRun> runs, in RoofRun run, RoofStyle style, in SnowSlopes slopes, float alpha)
    {
        (float x, float y, float width, float tall) = area.RectOf(in run);
        if (style == RoofStyle.FlatClay)
        {
            if (!Roofed(runs, run.X0, run.Row - 1))
            {
                batch.Fill(x, y, width, RoofSnowPainter.RimDepth, RoofSnowPainter.Snow.WithAlphaFactor(alpha));
            }

            return;
        }

        for (int column = run.X0; column < run.X1; column++)
        {
            SnowEdge open = SnowEdge.None;
            open |= Roofed(runs, column, run.Row - 1) ? SnowEdge.None : SnowEdge.Top;
            open |= Roofed(runs, column, run.Row + run.Rows) ? SnowEdge.None : SnowEdge.Bottom;
            open |= column == run.X0 && !Roofed(runs, column - 1, run.Row) ? SnowEdge.Left : SnowEdge.None;
            open |= column == run.X1 - 1 && !Roofed(runs, column + 1, run.Row) ? SnowEdge.Right : SnowEdge.None;

            float from = x + ((column - run.X0) * tileSize);
            float to = column == run.X1 - 1 ? x + width : from + tileSize;
            _ = RoofSnowPainter.Cover(batch, new RectangleF(from, y, to - from, tall), in slopes, open, alpha);
        }
    }

    private static bool Roofed(ReadOnlySpan<RoofRun> runs, int column, int row)
    {
        foreach (ref readonly RoofRun run in runs)
        {
            if (column >= run.X0 && column < run.X1 && row >= run.Row && row < run.Row + run.Rows)
            {
                return true;
            }
        }

        return false;
    }
}
