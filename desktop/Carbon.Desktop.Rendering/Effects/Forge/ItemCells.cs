// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>What a cell of an item's picture is.</summary>
internal enum CellKind : byte
{
    Empty = 0,
    Outline = 1,
    Body = 2,

    /// <summary>The ring outside the outline that carries the forge rim or the enchant aura.</summary>
    Rim = 3,
}

/// <summary>
/// One item's picture as art pixels (<see cref="ItemRasterizer"/> fills it): a colour and a kind per cell, how deep each
/// cell of the body lies inside the shape, and the box the picture takes. Its arrays are made once and reused.
/// </summary>
internal sealed class ItemCells
{
    /// <summary>Cells each way; a flat-lying long blade is about 32.</summary>
    public const int Size = 44;

    private readonly ColorRgba[] _colors = new ColorRgba[Size * Size];
    private readonly CellKind[] _kinds = new CellKind[Size * Size];
    private readonly byte[] _depth = new byte[Size * Size];

    public int Left { get; private set; }

    public int Top { get; private set; }

    /// <summary>Gets one past the rightmost column in use.</summary>
    public int Right { get; private set; }

    /// <summary>Gets one past the lowest row in use.</summary>
    public int Bottom { get; private set; }

    public int MaxDepth { get; private set; }

    public bool IsEmpty => this.Right <= this.Left;

    public ColorRgba ColorAt(int column, int row) => _colors[(row * Size) + column];

    public CellKind KindAt(int column, int row) => Inside(column, row) ? _kinds[(row * Size) + column] : CellKind.Empty;

    /// <summary>Gets how many cells a body cell is from the outline: 1 beside it.</summary>
    public int DepthAt(int column, int row) => Inside(column, row) ? _depth[(row * Size) + column] : 0;

    public static bool Inside(int column, int row) => (uint)column < Size && (uint)row < Size;

    public void Clear()
    {
        Array.Clear(_kinds);
        Array.Clear(_colors);
        Array.Clear(_depth);
        this.Left = this.Top = this.Right = this.Bottom = this.MaxDepth = 0;
    }

    public void Set(int column, int row, CellKind kind, ColorRgba color)
    {
        _kinds[(row * Size) + column] = kind;
        _colors[(row * Size) + column] = color;
    }

    /// <summary>Surrounds the picture with its rim ring and measures the box and the depths.</summary>
    public void Seal()
    {
        this.AddRim();
        this.Measure();
        this.MeasureDepth();
    }

    private void AddRim()
    {
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                if (this.KindAt(column, row) == CellKind.Empty &&
                    (Solid(column - 1, row) || Solid(column + 1, row) || Solid(column, row - 1) || Solid(column, row + 1)))
                {
                    _kinds[(row * Size) + column] = CellKind.Rim;
                }
            }
        }

        bool Solid(int column, int row) => this.KindAt(column, row) is CellKind.Outline or CellKind.Body;
    }

    private void Measure()
    {
        int left = Size;
        int top = Size;
        int right = 0;
        int bottom = 0;
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                if (this.KindAt(column, row) is CellKind.Outline or CellKind.Body)
                {
                    left = Math.Min(left, column);
                    right = Math.Max(right, column + 1);
                    top = Math.Min(top, row);
                    bottom = Math.Max(bottom, row + 1);
                }
            }
        }

        this.Left = right > left ? left : 0;
        this.Top = right > left ? top : 0;
        this.Right = right > left ? right : 0;
        this.Bottom = right > left ? bottom : 0;
    }

    // Two sweeps of a city-block distance from everything that is not body.
    private void MeasureDepth()
    {
        int deepest = 0;
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                if (this.KindAt(column, row) == CellKind.Body)
                {
                    int near = Math.Min(this.DepthAt(column - 1, row), this.DepthAt(column, row - 1));
                    _depth[(row * Size) + column] = (byte)Math.Min(near + 1, byte.MaxValue);
                }
            }
        }

        for (int row = Size - 1; row >= 0; row--)
        {
            for (int column = Size - 1; column >= 0; column--)
            {
                if (this.KindAt(column, row) == CellKind.Body)
                {
                    int near = Math.Min(this.DepthAt(column + 1, row), this.DepthAt(column, row + 1));
                    int depth = Math.Min(_depth[(row * Size) + column], near + 1);
                    _depth[(row * Size) + column] = (byte)depth;
                    deepest = Math.Max(deepest, depth);
                }
            }
        }

        this.MaxDepth = deepest;
    }
}
