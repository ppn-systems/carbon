// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// Draws in art pixels of its own: square cells of whole window pixels from one corner, so that the contest stays crisp at
/// every UI scale.
/// </summary>
/// <param name="Batch">The batch drawn into.</param>
/// <param name="Origin">The window pixel of cell (0, 0).</param>
/// <param name="Cell">Window pixels per cell side.</param>
/// <param name="Alpha">The fade of everything drawn.</param>
internal readonly record struct FightPen(GeometryBatch Batch, Vector2 Origin, float Cell, float Alpha)
{
    /// <summary>Fills a box of cells.</summary>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        this.Batch.FillRectangle(
            new RectangleF(
                this.Origin.X + (x * this.Cell), this.Origin.Y + (y * this.Cell), width * this.Cell, height * this.Cell),
            color.WithAlphaFactor(this.Alpha));
    }

    /// <summary>Draws the one-cell rim of a box, its four corner cells left out when <paramref name="round"/>.</summary>
    public void Rim(int x, int y, int width, int height, ColorRgba color, bool round)
    {
        int cut = round ? 1 : 0;
        this.Fill(x + cut, y, width - (cut * 2), 1, color);
        this.Fill(x + cut, y + height - 1, width - (cut * 2), 1, color);
        this.Fill(x, y + 1, 1, height - 2, color);
        this.Fill(x + width - 1, y + 1, 1, height - 2, color);
    }
}
