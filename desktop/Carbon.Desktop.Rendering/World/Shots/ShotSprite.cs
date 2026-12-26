// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// A drawing turned the eight ways and ready to paint: the dark outline all round, the red leading edge of a monster's shot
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
    public ShotSprite(ShotDrawing drawing, bool monsters, bool heavy)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        Dictionary<(int X, int Y), ShotInk> east = Read(drawing.East);
        Dictionary<(int X, int Y), ShotInk> southEast = Read(drawing.SouthEast);
        for (int way = 0; way < Ways; way++)
        {
            Dictionary<(int X, int Y), ShotInk> cells = Turn((way & 1) == 0 ? east : southEast, way / 2);
            Finish(cells, s_ways[way], monsters, heavy);
            _cells[way] = Cover(cells);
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

        int centreX = (painted.Min(static c => c.X) + painted.Max(static c => c.X)) / 2;
        int centreY = (painted.Min(static c => c.Y) + painted.Max(static c => c.Y)) / 2;
        return painted.ToDictionary(c => (c.X - centreX, c.Y - centreY), static c => c.Ink);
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
        _ => null,
    };

    private static Dictionary<(int X, int Y), ShotInk> Turn(Dictionary<(int X, int Y), ShotInk> cells, int quarters)
    {
        Dictionary<(int X, int Y), ShotInk> turned = new(cells);
        for (int i = 0; i < quarters; i++)
        {
            turned = turned.ToDictionary(static c => (-c.Key.Y, c.Key.X), static c => c.Value);
        }

        return turned;
    }

    private static void Finish(Dictionary<(int X, int Y), ShotInk> cells, (int X, int Y) way, bool monsters, bool heavy)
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

        if (!monsters)
        {
            return;
        }

        float length = MathF.Sqrt((way.X * way.X) + (way.Y * way.Y));
        float Forward((int X, int Y) at) => ((at.X * way.X) + (at.Y * way.Y)) / length;
        float from = body.Max(Forward) - (heavy ? 3f : 2.2f);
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

    // Lays the inks in order. A rectangle of one ink may run over cells that a later ink paints again, which takes far fewer
    // rectangles than meeting every edge.
    private static ShotCell[] Cover(Dictionary<(int X, int Y), ShotInk> cells)
    {
        List<ShotCell> cover = [];
        foreach (ShotInk ink in Enum.GetValues<ShotInk>())
        {
            HashSet<(int X, int Y)> wanted = [.. cells.Where(c => c.Value == ink).Select(static c => c.Key)];
            while (wanted.Count > 0)
            {
                (int left, int top, int width, int height) = Largest(cells, wanted, ink);
                cover.Add(new ShotCell((sbyte)left, (sbyte)top, (byte)width, (byte)height, ink));
                for (int y = top; y < top + height; y++)
                {
                    for (int x = left; x < left + width; x++)
                    {
                        _ = wanted.Remove((x, y));
                    }
                }
            }
        }

        return [.. cover];
    }

    // The rectangle over cells of this ink or a later one that holds the most cells still wanted.
    private static (int Left, int Top, int Width, int Height) Largest(
        Dictionary<(int X, int Y), ShotInk> cells, HashSet<(int X, int Y)> wanted, ShotInk ink)
    {
        bool Allowed(int x, int y) => cells.TryGetValue((x, y), out ShotInk there) && there >= ink;

        (int Left, int Top, int Width, int Height) best = default;
        int most = 0;
        int area = 0;
        foreach ((int x, int y) in wanted.OrderBy(static c => c.Y).ThenBy(static c => c.X))
        {
            for (int top = y; Allowed(x, top); top--)
            {
                int left = int.MinValue;
                int right = int.MaxValue;
                for (int bottom = top; Allowed(x, bottom); bottom++)
                {
                    int from = x;
                    while (Allowed(from - 1, bottom))
                    {
                        from--;
                    }

                    int to = x;
                    while (Allowed(to + 1, bottom))
                    {
                        to++;
                    }

                    left = Math.Max(left, from);
                    right = Math.Min(right, to);
                    if (bottom < y)
                    {
                        continue;
                    }

                    int holds = 0;
                    for (int row = top; row <= bottom; row++)
                    {
                        for (int column = left; column <= right; column++)
                        {
                            holds += wanted.Contains((column, row)) ? 1 : 0;
                        }
                    }

                    int size = (right - left + 1) * (bottom - top + 1);
                    if (holds > most || (holds == most && size > area))
                    {
                        (best, most, area) = ((left, top, right - left + 1, bottom - top + 1), holds, size);
                    }
                }
            }
        }

        return best;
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
