// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Hidden;

/// <summary>
/// The shape of a hidden chamber before it has a place, told along the way in: <c>v</c> counts tiles from the wall into the
/// rock and <c>u</c> across it. Row 0 is the wall, row 1 the neck behind it, and the chamber opens from row 2.
/// </summary>
internal readonly record struct HiddenChamberPlan(int Mouth, int Left, int Right, int Depth)
{
    public const int ChamberRow = 2;

    /// <summary>Gets the tiles to open, the wall's row first; the four far corners are left as rock.</summary>
    public IEnumerable<(int U, int V)> Tiles()
    {
        for (int u = 0; u < this.Mouth; u++)
        {
            yield return (u, 0);
            yield return (u, 1);
        }

        for (int v = ChamberRow; v < ChamberRow + this.Depth; v++)
        {
            bool endRow = v == ChamberRow || v == ChamberRow + this.Depth - 1;
            for (int u = -this.Left; u < this.Mouth + this.Right; u++)
            {
                if (!endRow || (u != -this.Left && u != this.Mouth + this.Right - 1))
                {
                    yield return (u, v);
                }
            }
        }
    }
}
