// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// A flat clay roof over a room of any shape: one deck, row by row, with a parapet wherever no roof lies beyond, no
/// ridge, and its <see cref="DeckThings"/> once its last rows are down.
/// </summary>
internal sealed class RunsDeckPainter(float tileSize, RoofArea area, HouseShelf shelf)
{
    private readonly CompiledHouseArt[] _things = new CompiledHouseArt[DeckThings.Most];

    /// <summary>Draws the rows of the deck that end on <paramref name="bottomRow"/>; <paramref name="one"/> leaves it one cluster.</summary>
    public void Draw(
        GeometryBatch batch,
        ReadOnlySpan<RoofRun> runs,
        IrregularRoof roof,
        int bottomRow,
        in RoofPalette p,
        float alpha,
        bool one,
        HouseUses use,
        in RoofSky sky)
    {
        int tiles = 0;
        RectangleF bounds = default;
        foreach (ref readonly RoofRun run in runs)
        {
            tiles += (run.X1 - run.X0) * run.Rows;
            bounds = bounds.Width > 0f ? Union(bounds, area.RectOf(in run)) : area.RectOf(in run);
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

        float inner = FlatRoofPainter.Parapet + FlatRoofPainter.InnerShade;
        RectangleF deck = new(bounds.X + inner, bounds.Y + inner, bounds.Width - (2f * inner), bounds.Height - (2f * inner));
        Span<DeckSpot> spots = stackalloc DeckSpot[DeckThings.Most];
        int picked = shelf.Pick(HouseThingPlace.Deck, use, HouseWalls.Clay, RoofHash.Of(bounds.X, bounds.Y), _things);
        int count = DeckThings.Place(deck, tiles, default, runs, tileSize, inner, spots[..(one ? Math.Min(picked, 1) : picked)]);
        for (int i = 0; i < count; i++)
        {
            _ = HouseThingPainter.Draw(batch, _things[i], spots[i].X, spots[i].Y, alpha);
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

    private static RectangleF Union(RectangleF a, RectangleF b)
    {
        float x = MathF.Min(a.X, b.X);
        float y = MathF.Min(a.Y, b.Y);
        return new RectangleF(x, y, MathF.Max(a.X + a.Width, b.X + b.Width) - x, MathF.Max(a.Y + a.Height, b.Y + b.Height) - y);
    }
}
