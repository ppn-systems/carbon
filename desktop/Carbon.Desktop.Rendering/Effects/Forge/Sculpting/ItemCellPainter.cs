// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>Paints an item's cells on the stage, joining neighbours of one colour into one block.</summary>
internal static class ItemCellPainter
{
    /// <param name="canvas">The stage.</param>
    /// <param name="cells">The picture.</param>
    /// <param name="column">Stage column of the picture's column 0.</param>
    /// <param name="row">Stage row of the picture's row 0.</param>
    /// <param name="rim">Colour of the ring around the outline; transparent for none.</param>
    /// <param name="shade">What the effect makes of each cell.</param>
    public static void Paint<TShade>(in StageCanvas canvas, ItemCells cells, int column, int row, ColorRgba rim, in TShade shade)
        where TShade : struct, ICellShade
    {
        if (cells.IsEmpty)
        {
            return;
        }

        for (int y = cells.Top - 1; y <= cells.Bottom; y++)
        {
            int start = cells.Left - 1;
            ColorRgba run = default;
            for (int x = cells.Left - 1; x <= cells.Right; x++)
            {
                ColorRgba color = default;
                CellKind kind = cells.KindAt(x, y);
                if (kind != CellKind.Empty)
                {
                    color = shade.Shade(cells, x, y, kind, kind == CellKind.Rim ? rim : cells.ColorAt(x, y));
                }

                if (color.PackedValue != run.PackedValue)
                {
                    canvas.Fill(column + start, row + y, x - start, 1, run);
                    start = x;
                    run = color;
                }
            }

            canvas.Fill(column + start, row + y, cells.Right + 1 - start, 1, run);
        }
    }
}
