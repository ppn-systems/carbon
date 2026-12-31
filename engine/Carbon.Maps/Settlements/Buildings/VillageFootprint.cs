// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// The cell grid of a building as authored, entrance on the south side, and how it reads when turned. The cells are those of
/// <see cref="VillageBuildingTemplate"/>.
/// </summary>
internal sealed class VillageFootprint
{
    private readonly char[] _cells;

    /// <summary>Initializes a new instance of the <see cref="VillageFootprint"/> class.</summary>
    /// <exception cref="ArgumentException">The cell grid does not match the size.</exception>
    public VillageFootprint(int width, int height, char[] cells)
    {
        if (cells.Length != width * height)
        {
            throw new ArgumentException("The cell grid does not match the size.", nameof(cells));
        }

        this.Width = width;
        this.Height = height;
        _cells = cells;
    }

    /// <summary>Gets the authored width in tiles.</summary>
    public int Width { get; }

    /// <summary>Gets the authored height in tiles.</summary>
    public int Height { get; }

    /// <summary>Gets the cell at a position, or <see cref="VillageBuildingTemplate.EmptyCell"/> outside the grid.</summary>
    public char CellAt(int x, int y) =>
        (uint)x < (uint)this.Width && (uint)y < (uint)this.Height ? _cells[(y * this.Width) + x] : VillageBuildingTemplate.EmptyCell;

    /// <summary>Gets whether another footprint has the same size and every cell.</summary>
    public bool IsSameAs(VillageFootprint other) =>
        this.Width == other.Width && this.Height == other.Height && _cells.AsSpan().SequenceEqual(other._cells);

    /// <summary>Gets the rotated size for <paramref name="turns"/> clockwise quarter turns.</summary>
    public (int Width, int Height) RotatedSize(int turns) =>
        (turns & 1) == 0 ? (this.Width, this.Height) : (this.Height, this.Width);

    /// <summary>
    /// Maps an authored cell to the cell of the template rotated by <paramref name="turns"/> clockwise quarter turns.
    /// One turn moves the south-facing entrance to the west side, two to the north, three to the east.
    /// </summary>
    public (int X, int Y) Rotate(int x, int y, int turns)
    {
        int w = this.Width;
        int h = this.Height;
        return (turns & 3) switch
        {
            0 => (x, y),
            1 => (h - 1 - y, x),
            2 => (w - 1 - x, h - 1 - y),
            _ => (y, w - 1 - x),
        };
    }
}
