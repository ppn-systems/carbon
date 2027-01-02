// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>The last wisps a figure left, in a ring of fixed length: a new one takes the place of the oldest.</summary>
internal struct WispTrail
{
    public const int Length = 12;

    private Ring _ring;
    private int _next;

    /// <summary>Gets how many slots hold a wisp, faded ones included.</summary>
    public int Count { get; private set; }

    public readonly Wisp this[int index] => _ring[index];

    public void Add(Wisp wisp)
    {
        _ring[_next] = wisp;
        _next = (_next + 1) % Length;
        if (this.Count < Length)
        {
            this.Count++;
        }
    }

    [InlineArray(Length)]
    private struct Ring
    {
        private Wisp _first;
    }
}
