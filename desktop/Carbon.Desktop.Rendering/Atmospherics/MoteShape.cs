// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The cells of art a mote covers: never more than three.</summary>
internal enum MoteShape : byte
{
    /// <summary>One art pixel.</summary>
    Dot,

    /// <summary>Two art pixels side by side.</summary>
    Wide,

    /// <summary>Two art pixels, one over the other.</summary>
    Tall,

    /// <summary>A cluster of three.</summary>
    Cluster,
}

/// <summary>Picks a mote's shape and lists its cells.</summary>
internal static class MoteShapes
{
    /// <summary>The most cells a shape covers.</summary>
    public const int MaxCells = 3;

    /// <summary>Gets a shape for a draw in [0, 1): one cell for 70 %, two for 25 %, a cluster for 5 %.</summary>
    public static MoteShape Of(float draw) => draw switch
    {
        < 0.70f => MoteShape.Dot,
        < 0.825f => MoteShape.Wide,
        < 0.95f => MoteShape.Tall,
        _ => MoteShape.Cluster,
    };

    /// <summary>Gets the rectangles of cells a shape is made of; the second is empty when the first is all.</summary>
    public static ((int Columns, int Rows) First, (int Column, int Row, int Columns, int Rows) Second) Blocks(MoteShape shape) => shape switch
    {
        MoteShape.Wide => ((2, 1), default),
        MoteShape.Tall => ((1, 2), default),
        MoteShape.Cluster => ((2, 1), (0, 1, 1, 1)),
        MoteShape.Dot or _ => ((1, 1), default),
    };

    /// <summary>Gets how many cells a shape covers.</summary>
    public static int Cells(MoteShape shape)
    {
        ((int columns, int rows), (int _, int _, int moreColumns, int moreRows)) = Blocks(shape);
        return (columns * rows) + Math.Max(0, moreColumns * moreRows);
    }
}
