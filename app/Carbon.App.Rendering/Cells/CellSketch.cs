// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Collections.Generic;

namespace Carbon.App.Rendering.Cells;

/// <summary>
/// A picture in cells being made: polygons, lines and ellipses of inks, in parts that each get an outline, so a built
/// thing reads as put together of beams and stones. Used once for each picture, never in a frame. The ink whose value
/// is 0 is no ink.
/// </summary>
internal sealed class CellSketch<TInk>
    where TInk : struct, Enum
{
    private readonly TInk[] _cells;
    private readonly TInk[] _part;
    private readonly TInk _edge;

    // The box of what was drawn since the last lay, so that a small part on a wide picture is cheap.
    private int _left = int.MaxValue;
    private int _top = int.MaxValue;
    private int _right = -1;
    private int _bottom = -1;

    public CellSketch(int width, int height, TInk edge)
    {
        _edge = edge;
        this.Width = width;
        this.Height = height;
        _cells = new TInk[width * height];
        _part = new TInk[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Gets or sets how many rows everything drawn is moved down.</summary>
    public int Down { get; set; }

    /// <summary>Gets or sets how many columns everything drawn is moved to the right.</summary>
    public int Across { get; set; }

    /// <summary>Lays what was drawn since the last call over the picture, with a dark edge around it.</summary>
    public void Seal() => this.Seal(_edge);

    /// <summary>The same with an edge of another ink.</summary>
    public void Seal(TInk edge)
    {
        for (int y = Math.Max(0, _top - 1); y <= Math.Min(this.Height - 1, _bottom + 1); y++)
        {
            for (int x = Math.Max(0, _left - 1); x <= Math.Min(this.Width - 1, _right + 1); x++)
            {
                if (Empty(_part[(y * this.Width) + x]) && (this.InPart(x - 1, y) || this.InPart(x + 1, y) ||
                    this.InPart(x, y - 1) || this.InPart(x, y + 1)))
                {
                    _cells[(y * this.Width) + x] = edge;
                }
            }
        }

        this.Settle();
    }

    /// <summary>Lays what was drawn since the last call over the picture as it is: marks on a part, and drift.</summary>
    public void Settle()
    {
        for (int y = _top; y <= _bottom; y++)
        {
            for (int x = _left; x <= _right; x++)
            {
                int i = (y * this.Width) + x;
                if (!Empty(_part[i]))
                {
                    _cells[i] = _part[i];
                    _part[i] = default;
                }
            }
        }

        _left = _top = int.MaxValue;
        _right = _bottom = -1;
    }

    /// <summary>Lays what was drawn since the last call only where the picture already has a thing.</summary>
    public void SettleOver()
    {
        for (int y = _top; y <= _bottom; y++)
        {
            for (int x = _left; x <= _right; x++)
            {
                int i = (y * this.Width) + x;
                if (Empty(_cells[i]))
                {
                    _part[i] = default;
                }
            }
        }

        this.Settle();
    }

    public void Dot(int x, int y, TInk ink)
    {
        x += this.Across;
        y += this.Down;
        if ((uint)x < (uint)this.Width && (uint)y < (uint)this.Height)
        {
            this.Put(x, y, ink);
        }
    }

    public void Rect(int x, int y, int width, int height, TInk ink)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                this.Dot(column, row, ink);
            }
        }
    }

    public void Ellipse(int cx, int cy, int rx, int ry, TInk ink)
    {
        for (int dy = -ry; dy <= ry; dy++)
        {
            int half = CellCanvasShapes.HalfWidth(dy, rx, ry);
            this.Rect(cx - half, cy + dy, (2 * half) + 1, 1, ink);
        }
    }

    /// <summary>Fills a polygon by the middles of its cells.</summary>
    public void Poly(TInk ink, params ReadOnlySpan<Vector2> points)
    {
        Vector2 least = points[0];
        Vector2 most = points[0];
        foreach (Vector2 point in points)
        {
            least = Vector2.Min(least, point);
            most = Vector2.Max(most, point);
        }

        for (int y = Math.Max(0, (int)least.Y + this.Down - 1); y <= Math.Min(this.Height - 1, (int)most.Y + this.Down + 1); y++)
        {
            for (int x = Math.Max(0, (int)least.X + this.Across - 1); x <= Math.Min(this.Width - 1, (int)most.X + this.Across + 1); x++)
            {
                if (Inside(x - this.Across + 0.5f, y - this.Down + 0.5f, points))
                {
                    this.Put(x, y, ink);
                }
            }
        }
    }

    public void Line(TInk ink, Vector2 from, Vector2 to, int thick = 1)
    {
        Vector2 along = to - from;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(along.X), MathF.Abs(along.Y))));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 at = from + (along * (i / (float)steps));
            int x = (int)MathF.Round(at.X - (thick * 0.5f));
            int y = (int)MathF.Round(at.Y - (thick * 0.5f));
            this.Rect(x, y, thick, thick, ink);
        }
    }

    /// <summary>Gives a share of the cells of one ink another, always the same ones.</summary>
    public void Mottle(TInk from, TInk to, float share, int salt, int width = 2)
    {
        for (int y = 0; y < this.Height; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                if (Same(_cells[(y * this.Width) + x], from) && CellHash.Value((x / width) + (salt * 977), y) < share)
                {
                    _cells[(y * this.Width) + x] = to;
                }
            }
        }
    }

    /// <summary>Gives a cell of the part in hand another ink; where the part has none, nothing is drawn.</summary>
    public void Mark(int x, int y, TInk ink)
    {
        x += this.Across;
        y += this.Down;
        if (this.InPart(x, y))
        {
            _part[(y * this.Width) + x] = ink;
        }
    }

    /// <summary>
    /// Lights the part in hand from the upper left: a cell of <paramref name="body"/> with nothing of the part within
    /// <paramref name="deep"/> cells above or to its left takes <paramref name="lit"/>, one with nothing below or to its
    /// right <paramref name="shade"/>.
    /// </summary>
    public void Bevel(TInk body, TInk lit, TInk shade, int deep = 2)
    {
        for (int y = Math.Max(0, _top); y <= _bottom; y++)
        {
            for (int x = Math.Max(0, _left); x <= _right; x++)
            {
                if (!Same(_part[(y * this.Width) + x], body))
                {
                    continue;
                }

                if (!this.InPart(x + deep, y) || !this.InPart(x, y + 1))
                {
                    _part[(y * this.Width) + x] = shade;
                }
                else if (!this.InPart(x - deep, y) || !this.InPart(x, y - deep))
                {
                    _part[(y * this.Width) + x] = lit;
                }
            }
        }
    }

    /// <summary>Gets the picture as it stands, turned left to right when <paramref name="mirrored"/>.</summary>
    public TInk[] Cells(bool mirrored)
    {
        TInk[] result = new TInk[_cells.Length];
        for (int y = 0; y < this.Height; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                result[(y * this.Width) + x] = _cells[(y * this.Width) + (mirrored ? this.Width - 1 - x : x)];
            }
        }

        return result;
    }

    private static bool Empty(TInk ink) => EqualityComparer<TInk>.Default.Equals(ink, default);

    private static bool Same(TInk ink, TInk other) => EqualityComparer<TInk>.Default.Equals(ink, other);

    private static bool Inside(float x, float y, ReadOnlySpan<Vector2> points)
    {
        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[j];
            if ((a.Y > y) != (b.Y > y) && x < ((b.X - a.X) * (y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private void Put(int x, int y, TInk ink)
    {
        _part[(y * this.Width) + x] = ink;
        _left = Math.Min(_left, x);
        _top = Math.Min(_top, y);
        _right = Math.Max(_right, x);
        _bottom = Math.Max(_bottom, y);
    }

    private bool InPart(int x, int y) => (uint)x < (uint)this.Width && (uint)y < (uint)this.Height && !Empty(_part[(y * this.Width) + x]);
}
