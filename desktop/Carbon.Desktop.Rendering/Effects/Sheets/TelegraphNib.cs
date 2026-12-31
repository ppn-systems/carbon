// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>
/// What the line of a zone is drawn with (ADR-158). Every line is drawn twice: first dark and one art pixel wider and
/// taller, then in its colour, so a dark pixel lies under and beside it and it reads on snow and dry grass.
/// </summary>
/// <param name="Color">The colour of this pass.</param>
/// <param name="Spread">How many art pixels a block grows right and down.</param>
internal readonly record struct TelegraphNib(ColorRgba Color, int Spread)
{
    private const int ShadeAlpha = 190;

    /// <summary>The dark pass under a line of <paramref name="color"/>, as faint as that line is.</summary>
    public static TelegraphNib Shade(ColorRgba color) => new(new ColorRgba(10, 14, 23, (byte)(ShadeAlpha * color.A / 255)), 1);

    public static TelegraphNib Ink(ColorRgba color) => new(color, 0);

    public void Block(GeometryBatch batch, float px, int column, int row, int columns = 1, int rows = 1) =>
        PixelGround.Block(batch, px, column, row, columns + this.Spread, rows + this.Spread, this.Color);
}
