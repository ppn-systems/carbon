// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// The cell grid of a compound village building: the body with its walls, floor and doors, and the apron in front of it. It is
/// the only writer of the cells.
/// </summary>
internal sealed class VillageBuildingShell
{
    private static readonly (int Dx, int Dy)[] s_neighbours = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly char[] _cells;
    private readonly bool[] _inside;

    /// <summary>Initializes a new instance of the <see cref="VillageBuildingShell"/> class: a full rectangle and its apron.</summary>
    /// <param name="width">Width in tiles.</param>
    /// <param name="bodyHeight">Rows of the walled body.</param>
    /// <param name="apronRows">Rows of the apron south of the body.</param>
    /// <param name="apronCell">Cell of the apron.</param>
    public VillageBuildingShell(int width, int bodyHeight, int apronRows, char apronCell)
    {
        this.Width = width;
        this.BodyHeight = bodyHeight;
        this.Height = bodyHeight + apronRows;
        _cells = new char[width * this.Height];
        _inside = new bool[width * this.Height];
        Array.Fill(_cells, VillageBuildingTemplate.EmptyCell);
        for (int y = 0; y < bodyHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                _inside[(y * width) + x] = true;
            }
        }

        for (int y = bodyHeight; y < this.Height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                _cells[(y * width) + x] = apronCell;
            }
        }
    }

    /// <summary>Gets the steps to the four cells beside a cell.</summary>
    public static ReadOnlySpan<(int Dx, int Dy)> Neighbours => s_neighbours;

    public int Width { get; }

    public int Height { get; }

    public int BodyHeight { get; }

    public int Area => _cells.Length;

    public bool IsLShaped { get; private set; }

    /// <summary>Gets the column of the entrance in the south wall.</summary>
    public int EntranceX { get; private set; }

    /// <summary>Gets the floor tile inside the entrance.</summary>
    public (int X, int Y) InsideEntrance => (this.EntranceX, this.BodyHeight - 2);

    public int FloorCount
    {
        get
        {
            int n = 0;
            foreach (char c in _cells)
            {
                n += c == VillageBuildingTemplate.FloorCell ? 1 : 0;
            }

            return n;
        }
    }

    public int Index(int x, int y) => (y * this.Width) + x;

    /// <summary>Gets the cell at an index of the grid.</summary>
    public char CellAt(int index) => _cells[index];

    /// <summary>Gets the cell at (x, y), or <see cref="VillageBuildingTemplate.EmptyCell"/> outside the grid.</summary>
    public char At(int x, int y) =>
        x >= 0 && y >= 0 && x < this.Width && y < this.Height ? _cells[(y * this.Width) + x] : VillageBuildingTemplate.EmptyCell;

    // Roof pillars at the outer corners of the work yard (an open-sided shelter, e.g., a forge yard).
    public void SetPillars()
    {
        this.Set(0, this.Height - 1, VillageBuildingTemplate.PillarCell);
        this.Set(this.Width - 1, this.Height - 1, VillageBuildingTemplate.PillarCell);
    }

    public void CutNotch(int x0, int y0, int w, int h)
    {
        for (int y = y0; y < y0 + h; y++)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                _inside[(y * this.Width) + x] = false;
            }
        }

        this.IsLShaped = true;
    }

    public void BuildWalls()
    {
        for (int y = 0; y < this.BodyHeight; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                if (!this.Inside(x, y))
                {
                    continue;
                }

                bool edge = false;
                for (int dy = -1; dy <= 1 && !edge; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!this.Inside(x + dx, y + dy))
                        {
                            edge = true;
                            break;
                        }
                    }
                }

                this.Set(x, y, edge ? VillageBuildingTemplate.WallCell : VillageBuildingTemplate.FloorCell);
            }
        }
    }

    public void PlaceEntrance(ref DeterministicRandom rng)
    {
        int y = this.BodyHeight - 1;
        List<int> options = [];
        for (int x = 1; x < this.Width - 1; x++)
        {
            if (this.At(x, y - 1) == VillageBuildingTemplate.FloorCell)
            {
                options.Add(x);
            }
        }

        this.EntranceX = options[rng.NextInt(0, options.Count)];
        this.Set(this.EntranceX, y, VillageBuildingTemplate.DoorCell);
    }

    /// <summary>Draws a straight interior wall from (x, y), stepping (dx, dy).</summary>
    public void DrawWall(int x, int y, int dx, int dy, int length) => this.Fill(x, y, dx, dy, length, VillageBuildingTemplate.WallCell);

    /// <summary>Turns a wall drawn by <see cref="DrawWall"/> back into floor.</summary>
    public void RemoveWall(int x, int y, int dx, int dy, int length) => this.Fill(x, y, dx, dy, length, VillageBuildingTemplate.FloorCell);

    /// <summary>Cuts a door into the wall at (x, y).</summary>
    public void CutDoor(int x, int y) => this.Set(x, y, VillageBuildingTemplate.DoorCell);

    /// <summary>Hands the finished grid to the template that is built from this shell.</summary>
    public char[] ToCells() => _cells;

    private void Fill(int x, int y, int dx, int dy, int length, char c)
    {
        for (int i = 0; i < length; i++)
        {
            this.Set(x + (dx * i), y + (dy * i), c);
        }
    }

    private bool Inside(int x, int y) => x >= 0 && y >= 0 && x < this.Width && y < this.BodyHeight && _inside[(y * this.Width) + x];

    private void Set(int x, int y, char c) => _cells[(y * this.Width) + x] = c;
}
