// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Shapes of the pixel effects: blocks, stepped arcs and rings, jagged bolts, lines and triangles, painted into a small grid
/// of blocks and then written out as merged rectangles. A block is one or more whole art pixels, aligned to the world grid,
/// so no shape is smooth or thinner than a pixel, and overlapping parts never blend twice. Inks are 1-based indices into the
/// palette given to <see cref="Flush"/>; a later shape paints over an earlier one.
/// </summary>
internal ref struct PixelShapes
{
    /// <summary>Size of the grid a painter allocates on its stack.</summary>
    public const int GridBytes = 8192;

    private readonly Span<byte> _grid;
    private readonly int _left;
    private readonly int _top;
    private readonly int _width;
    private readonly int _height;
    private readonly int _cells;
    private readonly float _block;

    /// <summary>
    /// Creates a grid over the box of <paramref name="halfSize"/> around <paramref name="centre"/>. A block is at least
    /// <paramref name="minCells"/> art pixels, more when the box would not fit the grid.
    /// </summary>
    public PixelShapes(Span<byte> grid, float artPixel, Vector2 centre, Vector2 halfSize, int minCells = 1)
    {
        _grid = grid;
        int cells = Math.Max(1, minCells);
        while (true)
        {
            float block = artPixel * cells;
            int left = (int)MathF.Floor((centre.X - halfSize.X) / block);
            int top = (int)MathF.Floor((centre.Y - halfSize.Y) / block);
            int width = (int)MathF.Ceiling((centre.X + halfSize.X) / block) - left;
            int height = (int)MathF.Ceiling((centre.Y + halfSize.Y) / block) - top;
            if (width * height <= grid.Length)
            {
                (_left, _top, _width, _height, _cells, _block) = (left, top, width, height, cells, block);
                grid.Clear();
                return;
            }

            cells++;
        }
    }

    /// <summary>Gets one block in world units.</summary>
    public readonly float Block => _block;

    /// <summary>Paints a square of about <paramref name="size"/> world units (at least one block).</summary>
    public readonly void Square(Vector2 centre, float size, byte ink) => this.Box(centre, size, size, ink);

    /// <summary>Paints a rectangle of about <paramref name="width"/> by <paramref name="height"/> world units.</summary>
    public readonly void Box(Vector2 centre, float width, float height, byte ink)
    {
        int columns = Math.Max(1, (int)MathF.Round(width / _block));
        int rows = Math.Max(1, (int)MathF.Round(height / _block));
        int x = (int)MathF.Round((centre.X / _block) - (columns * 0.5f)) - _left;
        int y = (int)MathF.Round((centre.Y / _block) - (rows * 0.5f)) - _top;
        for (int row = y; row < y + rows; row++)
        {
            for (int column = x; column < x + columns; column++)
            {
                this.Set(column, row, ink);
            }
        }
    }

    /// <summary>Paints a stepped line <paramref name="width"/> world units wide, tapering to <paramref name="endWidth"/>.</summary>
    public readonly void Line(Vector2 from, Vector2 to, float width, float endWidth, byte ink)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / (_block * 0.5f)));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            this.Square(Vector2.Lerp(from, to, t), float.Lerp(width, endWidth, t), ink);
        }
    }

    /// <summary>
    /// Paints a jagged bolt: a point every <paramref name="step"/> world units, pushed aside by up to
    /// <paramref name="jitter"/> according to <paramref name="seed"/>. The ends stay where they are.
    /// </summary>
    public readonly void Bolt(Vector2 from, Vector2 to, float step, float jitter, uint seed, float width, byte ink)
    {
        float length = Vector2.Distance(from, to);
        int segments = Math.Max(1, (int)MathF.Round(length / step));
        Vector2 along = length > 1e-3f ? (to - from) / length : Vector2.UnitX;
        Vector2 side = new(-along.Y, along.X);
        Vector2 previous = from;
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = Vector2.Lerp(from, to, i / (float)segments);
            if (i < segments)
            {
                // Alternate sides so every joint is a visible kink.
                float push = (0.45f + (0.55f * Noise(seed, i))) * jitter;
                next += side * ((i & 1) == 0 ? -push : push);
            }

            this.Line(previous, next, width, width, ink);
            previous = next;
        }
    }

    /// <summary>
    /// Paints a stepped arc from <paramref name="from"/> over <paramref name="sweep"/> radians (either sign). Its outer edge is
    /// <paramref name="radius"/>; it is <paramref name="width"/> thick at the start and <paramref name="endWidth"/> at the end.
    /// <paramref name="squash"/> below 1 lays it on the ground.
    /// </summary>
    public readonly void Arc(Vector2 centre, float radius, float from, float sweep, float width, float endWidth, byte ink, float squash = 1f)
    {
        float span = MathF.Abs(sweep);
        float sign = sweep < 0f ? -1f : 1f;
        for (int row = 0; row < _height; row++)
        {
            float dy = (((_top + row + 0.5f) * _block) - centre.Y) / squash;
            if (MathF.Abs(dy) > radius)
            {
                continue;
            }

            for (int column = 0; column < _width; column++)
            {
                float dx = ((_left + column + 0.5f) * _block) - centre.X;
                float distance = MathF.Sqrt((dx * dx) + (dy * dy));
                if (distance > radius)
                {
                    continue;
                }

                float turn = (MathF.Atan2(dy, dx) - from) * sign;
                turn -= MathF.Floor(turn / MathF.Tau) * MathF.Tau;
                if (turn <= span && distance >= radius - MathF.Max(_block, float.Lerp(width, endWidth, turn / span)))
                {
                    this.Set(column, row, ink);
                }
            }
        }
    }

    /// <summary>Paints a stepped ring whose outer edge is <paramref name="radius"/>.</summary>
    public readonly void Ring(Vector2 centre, float radius, float width, byte ink, float squash = 1f) =>
        this.Arc(centre, radius, 0f, MathF.Tau, width, width, ink, squash);

    /// <summary>Paints the blocks whose middle lies inside the triangle.</summary>
    public readonly void Triangle(Vector2 a, Vector2 b, Vector2 c, byte ink)
    {
        Vector2 low = Vector2.Min(a, Vector2.Min(b, c));
        Vector2 high = Vector2.Max(a, Vector2.Max(b, c));
        int firstRow = Math.Max(0, (int)MathF.Floor(low.Y / _block) - _top);
        int lastRow = Math.Min(_height - 1, (int)MathF.Ceiling(high.Y / _block) - _top);
        int firstColumn = Math.Max(0, (int)MathF.Floor(low.X / _block) - _left);
        int lastColumn = Math.Min(_width - 1, (int)MathF.Ceiling(high.X / _block) - _left);
        for (int row = firstRow; row <= lastRow; row++)
        {
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                Vector2 p = new((_left + column + 0.5f) * _block, (_top + row + 0.5f) * _block);
                float ab = Cross(b - a, p - a);
                float bc = Cross(c - b, p - b);
                float ca = Cross(a - c, p - c);
                if ((ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f))
                {
                    this.Set(column, row, ink);
                }
            }
        }
    }

    /// <summary>Gives every empty block below or right of a painted one the rim ink: the light comes from the upper left.</summary>
    public readonly void Shade(byte ink)
    {
        // Bottom right first, so a block just shaded does not shade its own neighbours.
        for (int row = _height - 1; row >= 0; row--)
        {
            for (int column = _width - 1; column >= 0; column--)
            {
                if (_grid[(row * _width) + column] == 0 && (this.Painted(column - 1, row, ink) || this.Painted(column, row - 1, ink)))
                {
                    _grid[(row * _width) + column] = ink;
                }
            }
        }
    }

    /// <summary>Gives every empty block beside a painted one the rim ink, on all four sides.</summary>
    public readonly void Outline(byte ink)
    {
        for (int row = 0; row < _height; row++)
        {
            for (int column = 0; column < _width; column++)
            {
                if (_grid[(row * _width) + column] == 0
                    && (this.Painted(column - 1, row, ink) || this.Painted(column + 1, row, ink)
                        || this.Painted(column, row - 1, ink) || this.Painted(column, row + 1, ink)))
                {
                    _grid[(row * _width) + column] = ink;
                }
            }
        }
    }

    /// <summary>Writes the grid to <paramref name="surface"/> as merged rectangles, at <paramref name="opacity"/>, and empties it.</summary>
    public readonly void Flush(ref PixelSurface surface, ReadOnlySpan<ColorRgba> palette, float opacity = 1f)
    {
        for (int row = 0; row < _height; row++)
        {
            for (int column = 0; column < _width; column++)
            {
                byte ink = _grid[(row * _width) + column];
                if (ink == 0)
                {
                    continue;
                }

                int width = 1;
                while (column + width < _width && _grid[(row * _width) + column + width] == ink)
                {
                    width++;
                }

                int height = 1;
                while (row + height < _height && this.Matches(column, row + height, width, ink))
                {
                    height++;
                }

                for (int r = row; r < row + height; r++)
                {
                    _grid.Slice((r * _width) + column, width).Clear();
                }

                ColorRgba colour = palette[ink - 1];
                surface.Fill(
                    (_left + column) * _cells,
                    (_top + row) * _cells,
                    width * _cells,
                    height * _cells,
                    colour.WithAlpha((byte)Math.Clamp(colour.A * opacity, 0f, 255f)));
            }
        }
    }

    /// <summary>Gets a repeatable value in 0..1 for <paramref name="index"/> under <paramref name="seed"/>.</summary>
    public static float Noise(uint seed, int index)
    {
        uint h = (seed * 2654435761u) ^ ((uint)index * 2246822519u);
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return (h & 1023u) / 1023f;
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    private readonly bool Matches(int column, int row, int width, byte ink)
    {
        for (int x = column; x < column + width; x++)
        {
            if (_grid[(row * _width) + x] != ink)
            {
                return false;
            }
        }

        return true;
    }

    private readonly bool Painted(int column, int row, byte rim) =>
        column >= 0 && column < _width && row >= 0 && row < _height && _grid[(row * _width) + column] is byte ink && ink != 0 && ink != rim;

    private readonly void Set(int column, int row, byte ink)
    {
        if (column >= 0 && column < _width && row >= 0 && row < _height)
        {
            _grid[(row * _width) + column] = ink;
        }
    }
}
