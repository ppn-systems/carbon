// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>Where things stand on the stage, in cells: the anvil is fixed, the item lies on it.</summary>
/// <param name="ItemColumn">Stage column of the item picture's column 0.</param>
/// <param name="ItemRow">Stage row of the item picture's row 0.</param>
/// <param name="ContactRow">The item's top under the hammer.</param>
/// <param name="CentreRow">The item's middle.</param>
internal readonly record struct SmithAnchors(int ItemColumn, int ItemRow, int ContactRow, int CentreRow)
{
    /// <summary>The anvil's face.</summary>
    public const int AnvilTop = 43;

    /// <summary>The floor under the stump.</summary>
    public const int Floor = 66;

    /// <summary>The middle of the anvil's face.</summary>
    public const int CentreColumn = 46;

    /// <summary>Where the hammer lands: right of the item's middle.</summary>
    public const int ImpactColumn = CentreColumn + 4;

    public static SmithAnchors For(ItemCells cells)
    {
        if (cells.IsEmpty)
        {
            return new SmithAnchors(0, 0, AnvilTop, AnvilTop - 1);
        }

        int column = CentreColumn - ((cells.Left + cells.Right) / 2);
        int row = AnvilTop + 1 - cells.Bottom;
        int contact = cells.Bottom;
        for (int x = ImpactColumn - 2; x <= ImpactColumn + 2; x++)
        {
            for (int y = cells.Top; y < contact; y++)
            {
                if (cells.KindAt(x - column, y) is CellKind.Outline or CellKind.Body)
                {
                    contact = y;
                }
            }
        }

        contact = contact == cells.Bottom ? cells.Top : contact;
        return new SmithAnchors(column, row, row + contact, row + ((cells.Top + cells.Bottom) / 2));
    }
}
