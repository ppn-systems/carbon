// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>
/// A drawing turned the eight ways and ready to paint: the dark outline all round, the red leading edge of a hostile shot
/// outside it, and the whole covered by as few rectangles as laying one ink over another allows. It is built once.
/// </summary>
internal sealed class ShotSprite
{
    /// <summary>The ways a sprite faces, clockwise from east.</summary>
    public const int Ways = 8;

    private static readonly (int X, int Y)[] s_ways = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
    private static readonly (int X, int Y)[] s_beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly ShotCell[][] _cells = new ShotCell[Ways][];
    private readonly int[] _tail = new int[Ways];

    /// <summary>Builds the sprite of <paramref name="drawing"/>.</summary>
    public ShotSprite(ShotDrawing drawing, bool hostile, bool heavy)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        Dictionary<(int X, int Y), ShotInk> east = Read(drawing.East);
        Dictionary<(int X, int Y), ShotInk> southEast = Read(drawing.SouthEast);
        for (int way = 0; way < Ways; way++)
        {
            Dictionary<(int X, int Y), ShotInk> cells = Turn((way & 1) == 0 ? east : southEast, way / 2);
            Glint(cells);
            Finish(cells, s_ways[way], hostile, heavy);
            _cells[way] = ShotCover.Of(cells);
            _tail[way] = Behind(cells, s_ways[way]);
        }
    }

    /// <summary>Gets the way, 0 (east) to 7 clockwise, that lies nearest <paramref name="x"/>, <paramref name="y"/>.</summary>
    public static int WayOf(float x, float y) => (int)MathF.Round(MathF.Atan2(y, x) / (MathF.PI / 4f)) & (Ways - 1);

    /// <summary>Gets one step of <paramref name="way"/>.</summary>
    public static (int X, int Y) Step(int way) => s_ways[way];

    /// <summary>Gets the rectangles of the sprite facing <paramref name="way"/>.</summary>
    public ReadOnlySpan<ShotCell> Cells(int way) => _cells[way];

    /// <summary>Gets how many steps behind the middle the sprite ends, facing <paramref name="way"/>: where a tail starts.</summary>
    public int TailStart(int way) => _tail[way];

    // The drawing about its middle. Both diagonal and level drawings turn by quarters, so two serve eight ways.
    private static Dictionary<(int X, int Y), ShotInk> Read(string[] rows)
    {
        List<(int X, int Y, ShotInk Ink)> painted = [];
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (InkOf(rows[y][x]) is { } ink)
                {
                    painted.Add((x, y, ink));
                }
            }
        }

        (int left, int right, int top, int bottom) = (int.MaxValue, int.MinValue, int.MaxValue, int.MinValue);
        foreach ((int x, int y, _) in painted)
        {
            (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
        }

        Dictionary<(int X, int Y), ShotInk> cells = [];
        foreach ((int x, int y, ShotInk ink) in painted)
        {
            cells.Add((x - ((left + right) / 2), y - ((top + bottom) / 2)), ink);
        }

        return cells;
    }

    private static ShotInk? InkOf(char mark) => mark switch
    {
        'r' => ShotInk.Rim,
        'm' => ShotInk.Middle,
        'c' => ShotInk.Core,
        'w' => ShotInk.Wood,
        's' => ShotInk.Head,
        'b' => ShotInk.Bone,
        'p' => ShotInk.Pale,
        'f' => ShotInk.Fletch,
        'o' => ShotInk.Outline,
        _ => null,
    };

    private static Dictionary<(int X, int Y), ShotInk> Turn(Dictionary<(int X, int Y), ShotInk> cells, int quarters)
    {
        Dictionary<(int X, int Y), ShotInk> turned = new(cells);
        for (int i = 0; i < quarters; i++)
        {
            Dictionary<(int X, int Y), ShotInk> next = [];
            foreach (((int x, int y), ShotInk ink) in turned)
            {
                next.Add((-y, x), ink);
            }

            turned = next;
        }

        return turned;
    }

    // The light comes from the upper left whichever way the shot flies, so it is laid after the turn: on the upper left
    // pixel of the head that has more of the head to its right and below, or on the outermost where there is none.
    private static void Glint(Dictionary<(int X, int Y), ShotInk> cells)
    {
        bool Head(int x, int y) => cells.TryGetValue((x, y), out ShotInk ink) && ink == ShotInk.Head;
        (int X, int Y)? lit = null;
        (bool Inner, int Depth, int Row) best = default;
        foreach (((int x, int y), ShotInk ink) in cells)
        {
            if (ink != ShotInk.Head)
            {
                continue;
            }

            (bool Inner, int Depth, int Row) here = (Head(x + 1, y) && Head(x, y + 1), -(x + y), -y);
            if (lit is null || here.CompareTo(best) > 0)
            {
                (lit, best) = ((x, y), here);
            }
        }

        if (lit is { } at)
        {
            cells[at] = ShotInk.Glint;
        }
    }

    private static void Finish(Dictionary<(int X, int Y), ShotInk> cells, (int X, int Y) way, bool hostile, bool heavy)
    {
        List<(int X, int Y)> body = [.. cells.Keys];
        List<(int X, int Y)> outline = [];
        foreach ((int x, int y) in body)
        {
            foreach ((int dx, int dy) in s_beside)
            {
                if (cells.TryAdd((x + dx, y + dy), ShotInk.Outline))
                {
                    outline.Add((x + dx, y + dy));
                }
            }
        }

        if (!hostile)
        {
            return;
        }

        float length = MathF.Sqrt((way.X * way.X) + (way.Y * way.Y));
        float Forward((int X, int Y) at) => ((at.X * way.X) + (at.Y * way.Y)) / length;
        float front = float.MinValue;
        foreach ((int X, int Y) at in body)
        {
            front = MathF.Max(front, Forward(at));
        }

        float from = front - (heavy ? 3f : 2.2f);
        foreach ((int x, int y) in outline)
        {
            foreach ((int dx, int dy) in s_beside)
            {
                (int X, int Y) beyond = (x + dx, y + dy);
                if (Forward(beyond) >= from)
                {
                    _ = cells.TryAdd(beyond, ShotInk.Edge);
                }
            }
        }
    }

    private static int Behind(Dictionary<(int X, int Y), ShotInk> cells, (int X, int Y) way)
    {
        int steps = 1;
        while (cells.ContainsKey((-way.X * steps, -way.Y * steps)))
        {
            steps++;
        }

        return steps;
    }
}
