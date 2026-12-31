// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// Where the names of drops stand. Drops that lie close together are one heap: its names stack upwards from above the
/// highest of its icons, the rarest nearest to it, at most <see cref="MostNames"/> and then one line that counts the rest.
/// Each heap is one block (<see cref="LootHeap"/>), which <see cref="NameplatePlacement"/> places among the plates.
/// Fixed arrays; nothing allocates.
/// </summary>
internal sealed class LootLabelStack
{
    /// <summary>Most drops named in one frame.</summary>
    public const int Capacity = 64;

    /// <summary>Most names one heap shows.</summary>
    public const int MostNames = 4;

    /// <summary>Units from one name of a heap to the next.</summary>
    public const float LineStep = 15f;

    /// <summary>Units between the top of an icon and the name over it.</summary>
    public const float IconGap = 6f;

    // World units within which a drop belongs to the heap of another.
    private const float HeapSpan = 22f;

    // Units from the top of an icon to the foot of the drop.
    private const float IconHeight = 16f;

    private readonly Drop[] _drops = new Drop[Capacity];
    private readonly LootHeap[] _heaps = new LootHeap[Capacity];
    private readonly int[] _order = new int[Capacity];
    private readonly bool[] _heaped = new bool[Capacity];
    private readonly RectangleF[] _settled = new RectangleF[Capacity];
    private readonly int[] _heapOf = new int[Capacity];
    private readonly LootLine[] _lines = new LootLine[Capacity];
    private int _drop;
    private int _line;
    private int _heap;
    private float _step = LineStep;
    private float _gap = IconGap;
    private float _lineHeight = LineStep;
    private float _iconHeight = IconHeight;

    /// <summary>Gets the lines of the last <see cref="Solve"/>; those of a heap without a place are not shown.</summary>
    public ReadOnlySpan<LootLine> Lines => _lines.AsSpan(0, _line);

    /// <summary>Starts a new frame.</summary>
    public void Clear(OverlayScale scale, float lineHeight = LineStep)
    {
        _drop = _line = _heap = 0;
        _step = scale.Round(LineStep);
        _gap = scale.Round(IconGap);
        _iconHeight = scale.Round(IconHeight);
        _lineHeight = lineHeight;
    }

    /// <summary>Gets the heaps of the last <see cref="Solve"/>.</summary>
    public ReadOnlySpan<LootHeap> Heaps => _heaps.AsSpan(0, _heap);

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

    /// <summary>
    /// Gets the room the names of the heap holding the drop asked as number <paramref name="index"/> take, after
    /// <see cref="Settle"/>; empty for a heap without a place.
    /// </summary>
    public RectangleF BlockOf(int index) => _settled[index];

    /// <summary>Gathers the drops of the frame into heaps and writes the lines of each.</summary>
    public void Solve()
    {
        // South first, so that the order of the heaps does not depend on the order of the drops.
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

        Span<int> members = stackalloc int[Capacity];
        for (int n = 0; n < _drop; n++)
        {
            int seed = _order[n];
            if (_heaped[seed])
            {
                continue;
            }

            int count = this.Gather(seed, n, members);
            _heaps[_heap] = this.Stack(members[..count]);
            _heap++;
        }
    }

    /// <summary>
    /// Takes the lines of heap <paramref name="heap"/> <paramref name="offset"/> from where they were written, or takes
    /// them off when it has no place.
    /// </summary>
    public void Settle(int heap, Vector2 offset, bool shown)
    {
        LootHeap settled = _heaps[heap];
        for (int k = settled.FirstLine; k < settled.FirstLine + settled.Lines; k++)
        {
            LootLine line = _lines[k];
            _lines[k] = line with { CentreX = line.CentreX + offset.X, Bottom = line.Bottom + offset.Y, Shown = shown };
        }

        RectangleF block = settled.Block;
        for (int i = 0; i < _drop; i++)
        {
            if (_heapOf[i] == heap)
            {
                _settled[i] = shown ? block with { X = block.X + offset.X, Y = block.Y + offset.Y } : default;
            }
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
            if (_heaped[other] || Vector2.DistanceSquared(centre, _drops[other].World) > HeapSpan * HeapSpan)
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

    // Writes the lines of a heap over its icons.
    private LootHeap Stack(ReadOnlySpan<int> members)
    {
        float centre = 0f;
        float top = float.MaxValue;
        float low = float.MinValue;
        float width = 0f;
        foreach (int i in members)
        {
            centre += _drops[i].Icon.X;
            top = MathF.Min(top, _drops[i].Icon.Y);
            low = MathF.Max(low, _drops[i].Icon.Y);
            _heapOf[i] = _heap;
        }

        int names = Math.Min(members.Length, MostNames);
        for (int k = 0; k < names; k++)
        {
            width = MathF.Max(width, _drops[members[k]].Width);
        }

        int first = _line;
        centre = MathF.Floor(centre / members.Length);
        float floor = MathF.Floor(top - _gap);
        for (int k = 0; k < names; k++)
        {
            _lines[_line++] = new LootLine(_drops[members[k]].Source, 0, centre, floor - (k * _step));
        }

        if (members.Length > names && _line < Capacity)
        {
            _lines[_line++] = new LootLine(-1, members.Length - names, centre, floor - (names * _step));
        }

        float height = ((_line - first - 1) * _step) + _lineHeight;
        RectangleF block = new(MathF.Floor(centre - (width * 0.5f)), floor - height, width, height);
        return new LootHeap(_drops[members[0]].Source, block, low + _iconHeight, first, _line - first);
    }

    private readonly record struct Drop(int Source, Vector2 World, Vector2 Icon, float Width, int Rank);
}
