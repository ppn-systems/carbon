// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// The square a plan is drawn on, its banner at (0, 0), in the signs <see cref="OutpostLayout"/> reads. All of it is
/// integer work, so a server and a client draw the same place.
/// </summary>
internal sealed class OutpostGrid
{
    private const int Width = (2 * OutpostLayouts.Reach) + 1;
    private readonly char[] _signs = new char[Width * Width];

    public OutpostGrid()
    {
        Array.Fill(_signs, '.');
        _signs[IndexOf(0, 0)] = 'X';
    }

    public static bool Contains(int x, int y) => Math.Abs(x) <= OutpostLayouts.Reach && Math.Abs(y) <= OutpostLayouts.Reach;

    /// <summary>Gets whether the tile lies on the circle of the radius about the banner.</summary>
    public static bool OnRing(int x, int y, int radius)
    {
        int four = 4 * ((x * x) + (y * y));
        int inner = (2 * radius) - 1;
        int outer = (2 * radius) + 1;
        return four > inner * inner && four <= outer * outer;
    }

    /// <summary>Gets which eighth of the turn the tile lies in, 0 to 7.</summary>
    public static int Octant(int x, int y) => (x >= 0 ? 0 : 4) + (y >= 0 ? 0 : 2) + (Math.Abs(x) >= Math.Abs(y) ? 0 : 1);

    public char this[int x, int y] => Contains(x, y) ? _signs[IndexOf(x, y)] : '.';

    /// <summary>Draws a sign where the ground is open; the banner and its eight neighbors stay clear.</summary>
    public bool TryPut(int x, int y, char sign)
    {
        if (!Contains(x, y) || _signs[IndexOf(x, y)] != '.' || (Math.Abs(x) <= 1 && Math.Abs(y) <= 1))
        {
            return false;
        }

        _signs[IndexOf(x, y)] = sign;
        return true;
    }

    /// <summary>
    /// Draws up to <paramref name="count"/> of a sign at places rolled between the two distances from the banner, none
    /// closer to another of its own than <paramref name="apart"/> tiles.
    /// </summary>
    public void Scatter(ref DeterministicRandom random, char sign, int count, int near, int far, int apart)
    {
        for (int tries = 0; count > 0 && tries < 200; tries++)
        {
            int x = random.NextInt(-far, far + 1);
            int y = random.NextInt(-far, far + 1);
            int squared = (x * x) + (y * y);
            if (squared >= near * near && squared <= far * far && !this.HasNear(x, y, sign, apart) && this.TryPut(x, y, sign))
            {
                count--;
            }
        }
    }

    /// <summary>Puts the leader to one side of the banner, far enough on both axes never to hide it.</summary>
    public void PlaceLeader(ref DeterministicRandom random)
    {
        int x = random.NextBool() ? 2 : -2;
        int y = random.NextBool() ? 2 : -2;
        _signs[IndexOf(x, y)] = 'L';
    }

    /// <summary>
    /// Finishes a drawn plan: opens a way where the plan closed every one, hides the chest and, where no fire is left,
    /// lights one. Every freed place has both (ADR-205 D9, D10). The fire goes down last, so clearing the way cannot
    /// wipe it, and never where it would close that way again.
    /// </summary>
    public void Finish(ref DeterministicRandom random)
    {
        this.OpenAWay();
        this.Scatter(ref random, 'H', 1, near: 3, far: 5, apart: 1);
        if (Array.IndexOf(_signs, 'H') < 0)
        {
            this.PutOnFirstFree('H');
        }

        if (Array.IndexOf(_signs, 'c') >= 0)
        {
            return;
        }

        for (int tries = 0; tries < 200; tries++)
        {
            int x = random.NextInt(-4, 5);
            int y = random.NextInt(-4, 5);
            int squared = (x * x) + (y * y);
            if (squared is >= 4 and <= 16 && this.TryPutBesideTheWay(x, y, 'c'))
            {
                return;
            }
        }

        this.PutOnFirstFree('c');
    }

    // The nearest free tile to the banner, ring by ring, where the sign leaves the way open.
    private void PutOnFirstFree(char sign)
    {
        for (int ring = 2; ring <= OutpostLayouts.Reach; ring++)
        {
            for (int y = -ring; y <= ring; y++)
            {
                for (int x = -ring; x <= ring; x++)
                {
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) == ring && this.TryPutBesideTheWay(x, y, sign))
                    {
                        return;
                    }
                }
            }
        }
    }

    private bool TryPutBesideTheWay(int x, int y, char sign)
    {
        if (!this.TryPut(x, y, sign))
        {
            return false;
        }

        if (this.IsBannerReached())
        {
            return true;
        }

        _signs[IndexOf(x, y)] = '.';
        return false;
    }

    private void OpenAWay()
    {
        if (this.IsBannerReached())
        {
            return;
        }

        for (int y = 1; y <= OutpostLayouts.Reach; y++)
        {
            if (_signs[IndexOf(0, y)] is not ('g' or 'L'))
            {
                _signs[IndexOf(0, y)] = '.';
            }
        }
    }

    public string[] Rows()
    {
        string[] rows = new string[Width];
        for (int y = 0; y < Width; y++)
        {
            rows[y] = new string(_signs, y * Width, Width);
        }

        return rows;
    }

    private static int IndexOf(int x, int y) => ((y + OutpostLayouts.Reach) * Width) + x + OutpostLayouts.Reach;

    private static bool IsOpen(char sign) => sign is '.' or 'g' or 'L' or 'H' or 'u' or 'X';

    private bool HasNear(int x, int y, char sign, int apart)
    {
        for (int dy = -apart + 1; dy < apart; dy++)
        {
            for (int dx = -apart + 1; dx < apart; dx++)
            {
                if (this[x + dx, y + dy] == sign)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsBannerReached()
    {
        bool[] seen = new bool[Width * Width];
        Stack<(int X, int Y)> open = new();
        open.Push((0, 0));
        seen[IndexOf(0, 0)] = true;
        while (open.TryPop(out (int X, int Y) at))
        {
            if (Math.Abs(at.X) == OutpostLayouts.Reach || Math.Abs(at.Y) == OutpostLayouts.Reach)
            {
                return true;
            }

            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(0, -1), (-1, 0), (1, 0), (0, 1)])
            {
                int x = at.X + dx;
                int y = at.Y + dy;
                if (Contains(x, y) && !seen[IndexOf(x, y)] && IsOpen(this[x, y]))
                {
                    seen[IndexOf(x, y)] = true;
                    open.Push((x, y));
                }
            }
        }

        return false;
    }
}
