// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>
/// A flat clay roof over a room of any shape: one deck, row by row, with a parapet wherever no roof lies beyond, no
/// ridge, and the things <see cref="DeckLayout"/> laid on it once its last rows are down.
/// </summary>
internal sealed class RunsDeckPainter(float tileSize, RoofArea area, DeckLayout decks)
{
    /// <summary>Draws the rows of the deck of room <paramref name="index"/> that end on <paramref name="bottomRow"/>; <paramref name="one"/>
    /// leaves it one cluster.</summary>
    public void Draw(
        GeometryBatch batch,
        int index,
        ReadOnlySpan<RoofRun> runs,
        IrregularRoof roof,
        int bottomRow,
        in RoofPalette p,
        float alpha,
        bool one,
        in RoofSky sky)
    {
        foreach (ref readonly RoofRun run in runs)
        {
            if (run.Row + run.Rows - 1 != bottomRow)
            {
                continue;
            }

            for (int row = run.Row; row < run.Row + run.Rows; row++)
            {
                this.DrawRow(batch, runs, in run, row, in p, alpha, sky.Snowed);
            }
        }

        if (bottomRow != roof.BottomRow - 1)
        {
            return;
        }

        ReadOnlySpan<DeckThing> things = decks.ThingsOf(index);
        for (int i = 0; i < (one ? Math.Min(things.Length, 1) : things.Length); i++)
        {
            _ = HouseThingPainter.Draw(batch, things[i].Art, things[i].X, things[i].Y, alpha);
        }
    }

    private void DrawRow(
        GeometryBatch batch, ReadOnlySpan<RoofRun> runs, in RoofRun run, int row, in RoofPalette p, float alpha, bool snowed)
    {
        RectangleF whole = area.RectOf(in run);
        float y = whole.Y + ((row - run.Row) * tileSize);
        float tall = run.Front ? whole.Height : tileSize;
        RoofRun line = run with { Row = row, Rows = 1 };
        for (int column = run.X0; column < run.X1;)
        {
            RoofSpan span = RoofSpans.At(runs, in line, column);
            RectangleF piece = new(span.From * tileSize, y, (span.To - span.From) * tileSize, tall);
            FlatRoofPainter.Piece(batch, in p, piece, span.Open);

            // Where the roof turns a corner inward, the two parapets meet in a square of their own.
            this.Corner(batch, runs, in p, span, row, y, tall);
            if (snowed && (span.Open & SnowEdge.Top) != 0)
            {
                batch.Fill(piece.X, piece.Y, piece.Width, MathF.Min(RoofSnowPainter.RimDepth, tall), RoofSnowPainter.Snow.WithAlphaFactor(alpha));
            }

            column = span.To;
        }
    }

    private void Corner(GeometryBatch batch, ReadOnlySpan<RoofRun> runs, in RoofPalette p, RoofSpan span, int row, float y, float tall)
    {
        const float Rim = FlatRoofPainter.Parapet;
        float height = MathF.Min(Rim, tall);
        for (int side = 0; side < 2; side++)
        {
            int column = side == 0 ? span.From : span.To - 1;
            int beyond = side == 0 ? column - 1 : column + 1;
            if (!RoofSpans.Roofed(runs, beyond, row))
            {
                continue;
            }

            float x = side == 0 ? span.From * tileSize : (span.To * tileSize) - Rim;
            if ((span.Open & SnowEdge.Top) == 0 && !RoofSpans.Roofed(runs, beyond, row - 1))
            {
                batch.Fill(x, y, Rim, height, p.Crest);
            }

            if ((span.Open & SnowEdge.Bottom) == 0 && !RoofSpans.Roofed(runs, beyond, row + 1))
            {
                batch.Fill(x, y + tall - height, Rim, height, p.Crest);
            }
        }
    }
}
