// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Where the names of drops stand. Drops that lie close together are one heap: its names stack upwards from above the
/// highest of its icons, the rarest nearest to it, at most <see cref="MostNames"/> and then one line that counts the rest.
/// A heap whose names would cross those of a heap south of it moves up. Fixed arrays; nothing allocates.
/// </summary>
internal sealed class LootLabelStack
{
    /// <summary>Most drops named in one frame.</summary>
    public const int Capacity = 64;

    /// <summary>Most names one heap shows.</summary>
    public const int MostNames = 4;

    /// <summary>Screen pixels from one name of a heap to the next.</summary>
    public const float LineStep = 15f;

    /// <summary>Screen pixels between the top of an icon and the name over it.</summary>
    public const float IconGap = 6f;

    // World units within which a drop belongs to the heap of another.
    private const float HeapReach = 22f;

    // How often a heap may move up to clear another one.
    private const int MaxLifts = 10;

    private readonly Drop[] _drops = new Drop[Capacity];
    private readonly RectangleF[] _blocks = new RectangleF[Capacity];
    private readonly int[] _order = new int[Capacity];
    private readonly bool[] _heaped = new bool[Capacity];
    private readonly LootLine[] _lines = new LootLine[Capacity];
    private int _drop;
    private int _line;

    /// <summary>Gets the lines of the last <see cref="Solve"/>.</summary>
    public ReadOnlySpan<LootLine> Lines => _lines.AsSpan(0, _line);

    /// <summary>Starts a new frame.</summary>
    public void Clear() => _drop = _line = 0;

    /// <summary>
    /// Asks for a name: <paramref name="source"/> is handed back with its line, <paramref name="world"/> says which heap it
    /// lies in, <paramref name="icon"/> is the screen point at the top of its icon and <paramref name="width"/> that of
    /// its name. The higher <paramref name="rank"/> is, the nearer to the heap the name stands.
    /// </summary>
    public void Add(int source, Vector2 world, Vector2 icon, float width, int rank)
    {
        if (_drop < Capacity)
        {
            _drops[_drop++] = new Drop(source, world, icon, width, rank);
        }
    }

    /// <summary>Places every name of the frame.</summary>
    public void Solve()
    {
        // South first: a heap makes room only for those in front of it.
        for (int i = 0; i < _drop; i++)
        {
            _heaped[i] = false;
            int at = i;
            while (at > 0 && _drops[i].World.Y > _drops[_order[at - 1]].World.Y)
            {
                _order[at] = _order[at - 1];
                at--;
            }

            _order[at] = i;
        }

        int blocks = 0;
        Span<int> members = stackalloc int[Capacity];
        for (int n = 0; n < _drop; n++)
        {
            int seed = _order[n];
            if (_heaped[seed])
            {
                continue;
            }

            int count = this.Gather(seed, n, members);
            _blocks[blocks] = this.Stack(members[..count], blocks);
            blocks++;
        }
    }

    // The drops of one heap, the rarest first.
    private int Gather(int seed, int from, Span<int> members)
    {
        int count = 0;
        Vector2 centre = _drops[seed].World;
        for (int n = from; n < _drop; n++)
        {
            int other = _order[n];
            if (_heaped[other] || Vector2.DistanceSquared(centre, _drops[other].World) > HeapReach * HeapReach)
            {
                continue;
            }

            _heaped[other] = true;
            int at = count++;
            while (at > 0 && _drops[other].Rank > _drops[members[at - 1]].Rank)
            {
                members[at] = members[at - 1];
                at--;
            }

            members[at] = other;
        }

        return count;
    }

    // Writes the lines of a heap and returns the room they take.
    private RectangleF Stack(ReadOnlySpan<int> members, int placed)
    {
        float centre = 0f;
        float bottom = float.MaxValue;
        float width = 0f;
        foreach (int i in members)
        {
            centre += _drops[i].Icon.X;
            bottom = MathF.Min(bottom, _drops[i].Icon.Y - IconGap);
        }

        int names = Math.Min(members.Length, MostNames);
        for (int k = 0; k < names; k++)
        {
            width = MathF.Max(width, _drops[members[k]].Width);
        }

        int rows = names + (members.Length > names ? 1 : 0);
        centre = MathF.Floor(centre / members.Length);
        RectangleF block = new(centre - (width * 0.5f), MathF.Floor(bottom) - (rows * LineStep), width, rows * LineStep);
        for (int lift = 0; lift < MaxLifts && this.Crosses(in block, placed); lift++)
        {
            block = block with { Y = block.Y - LineStep };
        }

        float floor = block.Y + block.Height;
        for (int k = 0; k < names; k++)
        {
            _lines[_line++] = new LootLine(_drops[members[k]].Source, 0, centre, floor - (k * LineStep));
        }

        if (members.Length > names && _line < Capacity)
        {
            _lines[_line++] = new LootLine(-1, members.Length - names, centre, floor - (names * LineStep));
        }

        return block;
    }

    private bool Crosses(in RectangleF block, int placed)
    {
        for (int i = 0; i < placed; i++)
        {
            if (OverlayReserve.Overlap(in block, _blocks[i]))
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct Drop(int Source, Vector2 World, Vector2 Icon, float Width, int Rank);
}

/// <summary>One line over a heap: the name of a drop, or how many more lie there.</summary>
/// <param name="Source">What was handed to <see cref="LootLabelStack.Add"/>, or -1 for the count.</param>
/// <param name="More">How many drops have no name of their own, for the count.</param>
/// <param name="CentreX">Screen x the line is centred on.</param>
/// <param name="Bottom">Screen y the line ends at.</param>
internal readonly record struct LootLine(int Source, int More, float CentreX, float Bottom);
