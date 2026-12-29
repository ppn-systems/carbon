// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// A picture in cells being made: polygons, lines and ellipses of inks, in parts that each get an outline, so a sunken
/// thing reads as built of beams and stones. Used once for each picture, never in a frame.
/// </summary>
internal sealed class SeaSketch
{
    private readonly SeaInk[] _cells;
    private readonly SeaInk[] _part;

    // The box of what was drawn since the last lay, so that a small part on a wide picture is cheap.
    private int _left = int.MaxValue;
    private int _top = int.MaxValue;
    private int _right = -1;
    private int _bottom = -1;

    public SeaSketch(int width, int height)
    {
        this.Width = width;
        this.Height = height;
        _cells = new SeaInk[width * height];
        _part = new SeaInk[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Gets or sets how many rows everything drawn is moved down.</summary>
    public int Down { get; set; }

    /// <summary>Lays what was drawn since the last call over the picture, with a dark edge around it.</summary>
    public void Seal(SeaInk edge = SeaInk.Edge)
    {
        for (int y = Math.Max(0, _top - 1); y <= Math.Min(this.Height - 1, _bottom + 1); y++)
        {
            for (int x = Math.Max(0, _left - 1); x <= Math.Min(this.Width - 1, _right + 1); x++)
            {
                if (_part[(y * this.Width) + x] == SeaInk.None && (this.InPart(x - 1, y) || this.InPart(x + 1, y) ||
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
                if (_part[i] != SeaInk.None)
                {
                    _cells[i] = _part[i];
                    _part[i] = SeaInk.None;
                }
            }
        }

        _left = _top = int.MaxValue;
        _right = _bottom = -1;
    }

    public void Dot(int x, int y, SeaInk ink)
    {
        y += this.Down;
        if ((uint)x < (uint)this.Width && (uint)y < (uint)this.Height)
        {
            this.Put(x, y, ink);
        }
    }

    public void Rect(int x, int y, int width, int height, SeaInk ink)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                this.Dot(column, row, ink);
            }
        }
    }

    public void Ellipse(int cx, int cy, int rx, int ry, SeaInk ink)
    {
        for (int dy = -ry; dy <= ry; dy++)
        {
            int half = CellCanvasShapes.HalfWidth(dy, rx, ry);
            this.Rect(cx - half, cy + dy, (2 * half) + 1, 1, ink);
        }
    }

    /// <summary>Fills a polygon by the middles of its cells.</summary>
    public void Poly(SeaInk ink, params ReadOnlySpan<Vector2> points)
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
            for (int x = Math.Max(0, (int)least.X - 1); x <= Math.Min(this.Width - 1, (int)most.X + 1); x++)
            {
                if (Inside(x + 0.5f, y - this.Down + 0.5f, points))
                {
                    this.Put(x, y, ink);
                }
            }
        }
    }

    public void Line(SeaInk ink, Vector2 from, Vector2 to, int thick = 1)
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
    public void Mottle(SeaInk from, SeaInk to, float share, int salt, int width = 2)
    {
        for (int y = 0; y < this.Height; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                if (_cells[(y * this.Width) + x] == from && CellHash.Value((x / width) + (salt * 977), y) < share)
                {
                    _cells[(y * this.Width) + x] = to;
                }
            }
        }
    }

    /// <summary>Gets the picture as it stands, turned left to right when <paramref name="mirrored"/>.</summary>
    public SeaInk[] Cells(bool mirrored)
    {
        SeaInk[] result = new SeaInk[_cells.Length];
        for (int y = 0; y < this.Height; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                result[(y * this.Width) + x] = _cells[(y * this.Width) + (mirrored ? this.Width - 1 - x : x)];
            }
        }

        return result;
    }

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

    private void Put(int x, int y, SeaInk ink)
    {
        _part[(y * this.Width) + x] = ink;
        _left = Math.Min(_left, x);
        _top = Math.Min(_top, y);
        _right = Math.Max(_right, x);
        _bottom = Math.Max(_bottom, y);
    }

    private bool InPart(int x, int y) => (uint)x < (uint)this.Width && (uint)y < (uint)this.Height && _part[(y * this.Width) + x] != SeaInk.None;
}
