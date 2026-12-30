// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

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

    private const int CoarsestScale = 64;

    /// <summary>Writes the grid to <paramref name="surface"/> as merged rectangles, at <paramref name="opacity"/>, and empties it.</summary>
    public readonly void Flush(ref PixelSurface surface, ReadOnlySpan<ColorRgba> palette, float opacity = 1f, int limit = PixelSurface.MaxQuads)
    {
        Span<byte> scratch = stackalloc byte[GridBytes];
        Grid grid = new(_grid, _left, _top, _width, _height, _cells);

        // A shape that would not fit what is left of the surface's limit is painted on a grid twice as coarse, not cut off.
        int budget = Math.Min(limit, PixelSurface.MaxQuads - surface.Quads);
        if (budget <= 0)
        {
            _grid.Clear();
            return;
        }

        // Blocks off the coarse grid can keep two of them however coarse, so the coarsening stops at CoarsestScale.
        while (grid.Scale < CoarsestScale)
        {
            _grid[..(grid.Width * grid.Height)].CopyTo(scratch);
            PixelSurface none = default;
            if (Merge(scratch, in grid, ref none, palette, opacity, paint: false) <= budget)
            {
                break;
            }

            grid = Coarsen(in grid, scratch);
        }

        _ = Merge(grid.Cells, in grid, ref surface, palette, opacity, paint: true);
    }

    // Covers the set blocks with rectangles of one ink, clearing them, and gets how many it took.
    private static int Merge(
        Span<byte> cells,
        in Grid grid,
        ref PixelSurface surface,
        ReadOnlySpan<ColorRgba> palette,
        float opacity,
        bool paint)
    {
        int count = 0;
        for (int row = 0; row < grid.Height; row++)
        {
            for (int column = 0; column < grid.Width; column++)
            {
                byte ink = cells[(row * grid.Width) + column];
                if (ink == 0)
                {
                    continue;
                }

                (int width, int height) = Largest(cells, in grid, column, row, ink);

                for (int r = row; r < row + height; r++)
                {
                    cells.Slice((r * grid.Width) + column, width).Clear();
                }

                count++;
                if (paint)
                {
                    ColorRgba colour = palette[ink - 1];
                    surface.Fill(
                        (grid.Left + column) * grid.Scale,
                        (grid.Top + row) * grid.Scale,
                        width * grid.Scale,
                        height * grid.Scale,
                        colour.WithAlpha((byte)Math.Clamp(colour.A * opacity, 0f, 255f)));
                }
            }
        }

        return count;
    }

    // The largest rectangle of one ink with its upper left block here: fewer rectangles than growing width first.
    private static (int Width, int Height) Largest(ReadOnlySpan<byte> cells, in Grid grid, int column, int row, byte ink)
    {
        int reach = grid.Width - column;
        (int Width, int Height) best = (0, 0);
        for (int r = row; r < grid.Height && reach > 0; r++)
        {
            ReadOnlySpan<byte> line = cells.Slice((r * grid.Width) + column, reach);
            int end = line.IndexOfAnyExcept(ink);
            reach = end < 0 ? reach : end;
            if (reach * (r - row + 1) > best.Width * best.Height)
            {
                best = (reach, r - row + 1);
            }
        }

        return best;
    }

    // Halves the grid in place. A coarse block is set if any of its four was, so thin lines survive, with the ink most of them had.
    private static Grid Coarsen(scoped in Grid fine, scoped Span<byte> source)
    {
        fine.Cells[..(fine.Width * fine.Height)].CopyTo(source);
        int left = fine.Left >> 1;
        int top = fine.Top >> 1;
        int width = ((fine.Left + fine.Width + 1) >> 1) - left;
        int height = ((fine.Top + fine.Height + 1) >> 1) - top;
        fine.Cells.Clear();
        Span<byte> block = stackalloc byte[4];
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                for (int i = 0; i < 4; i++)
                {
                    int x = ((left + column) * 2) + (i & 1) - fine.Left;
                    int y = ((top + row) * 2) + (i >> 1) - fine.Top;
                    block[i] = x >= 0 && x < fine.Width && y >= 0 && y < fine.Height ? source[(y * fine.Width) + x] : (byte)0;
                }

                byte ink = 0;
                int most = 0;
                for (int i = 0; i < 4; i++)
                {
                    int count = block.Count(block[i]);
                    if (block[i] != 0 && (count > most || (count == most && block[i] > ink)))
                    {
                        (ink, most) = (block[i], count);
                    }
                }

                fine.Cells[(row * width) + column] = ink;
            }
        }

        return new Grid(fine.Cells, left, top, width, height, fine.Scale * 2);
    }

    // The blocks being flushed: where they lie on the world grid and how many art pixels one of them spans.
    private readonly ref struct Grid(Span<byte> cells, int left, int top, int width, int height, int scale)
    {
        public Span<byte> Cells { get; } = cells;

        public int Left { get; } = left;

        public int Top { get; } = top;

        public int Width { get; } = width;

        public int Height { get; } = height;

        public int Scale { get; } = scale;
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
