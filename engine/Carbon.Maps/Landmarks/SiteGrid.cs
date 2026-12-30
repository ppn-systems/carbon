// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// The cells one kind of lone thing is placed by: each cell holds at most one, <see cref="CellMargin"/> tiles or more
/// from its borders. Server and client place by the same arithmetic from the public seed.
/// </summary>
/// <param name="CellTiles">Edge of a cell in tiles.</param>
/// <param name="CellMargin">Tiles from every border of its cell that nothing is placed within.</param>
public readonly record struct SiteGrid(int CellTiles, int CellMargin)
{
    // The tiles of a cell's edge something may be placed on.
    private int Span => this.CellTiles - (2 * this.CellMargin);

    /// <summary>Gets the cell of a world tile.</summary>
    public (int CellX, int CellY) CellOfTile(int tileX, int tileY) =>
        (DeterministicMath.FloorDiv(tileX, this.CellTiles), DeterministicMath.FloorDiv(tileY, this.CellTiles));

    /// <summary>Gets the cells the rectangle of tiles lies in.</summary>
    public GridRect CellsOver(GridRect tiles)
    {
        (int firstX, int firstY) = this.CellOfTile(tiles.X0, tiles.Y0);
        (int lastX, int lastY) = this.CellOfTile(tiles.X1, tiles.Y1);
        return new GridRect(firstX, firstY, lastX, lastY);
    }

    /// <summary>
    /// Gets whether what the cell holds could stand within <paramref name="reach"/> tiles of the rectangle. Asked before a
    /// cell is resolved, so ground far from where something may be costs nothing.
    /// </summary>
    public bool CouldStandNear(int cellX, int cellY, GridRect tiles, int reach)
    {
        long lowX = ((long)cellX * this.CellTiles) + this.CellMargin;
        long lowY = ((long)cellY * this.CellTiles) + this.CellMargin;
        return tiles.X1 >= lowX - reach && tiles.X0 <= lowX + this.Span - 1 + reach &&
            tiles.Y1 >= lowY - reach && tiles.Y0 <= lowY + this.Span - 1 + reach;
    }

    /// <summary>Draws a tile of the cell something may be placed on, X first.</summary>
    internal (int X, int Y) Draw(int cellX, int cellY, ref DeterministicRandom rng) => (
        (cellX * this.CellTiles) + this.CellMargin + rng.NextInt(0, this.Span),
        (cellY * this.CellTiles) + this.CellMargin + rng.NextInt(0, this.Span));
}
