// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>Makes the picture of one look of a tall piece, in cells of a twentieth of a tile.</summary>
internal static class RuinPiecePainter
{
    /// <summary>How many cells of a picture make a tile.</summary>
    public const int CellsPerTile = 20;

    /// <summary>How many looks each piece has.</summary>
    public const int Looks = 2;

    // One row to a piece, in the order of the kinds: its canvas, where that stands on its tiles, and who paints it.
    private static readonly Piece[] s_pieces =
    [
        new(HearthPainter.Width, HearthPainter.Height, HearthPainter.AnchorX, HearthPainter.Foot, HearthPainter.Paint),
        new(ColumnPainter.Width, ColumnPainter.Height, ColumnPainter.AnchorX, ColumnPainter.Foot, ColumnPainter.Paint),
        new(BowlPainter.Width, BowlPainter.Height, BowlPainter.AnchorX, BowlPainter.Foot, BowlPainter.Paint),
        new(GatePillarPainter.Width, GatePillarPainter.Height, GatePillarPainter.AnchorX, GatePillarPainter.Foot, GatePillarPainter.Paint),
        new(ShelterPainter.Width, ShelterPainter.Height, ShelterPainter.AnchorX, ShelterPainter.Foot, ShelterPainter.Paint),
        new(LeftThingPainter.Width, LeftThingPainter.Height, LeftThingPainter.AnchorX, LeftThingPainter.Foot, LeftThingPainter.Paint),
        new(KneelingPainter.Width, KneelingPainter.Height, KneelingPainter.AnchorX, KneelingPainter.Foot, KneelingPainter.Paint),
    ];

    public static RuinPicture Compose(RuinPieceKind kind, int look)
    {
        Piece piece = s_pieces[(int)kind];
        CellSketch<RuinInk> sketch = new(piece.Width, piece.Height, RuinInk.Edge);
        piece.Paint(sketch, look);
        return RuinPicture.Of(sketch.Cells(mirrored: false), piece.Width, piece.AnchorX, piece.Foot);
    }

    private sealed record Piece(int Width, int Height, int AnchorX, int Foot, Action<CellSketch<RuinInk>, int> Paint);
}
