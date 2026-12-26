// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Replication.Sending;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Grow-only, reusable flat buffer inside <see cref="OutboundBatch"/> that exposes exact-length
/// <see cref="ReadOnlyMemory{T}"/> and <see cref="ReadOnlySpan{T}"/> slices without per-tick array allocations.
/// </summary>
internal sealed class OutboundColumnBuffer<T>(int initialCapacity = 32) : IOutboundColumn
{
    private T[] _items = initialCapacity > 0 ? new T[initialCapacity] : [];
    private int _count;

    public int Count => _count;

    public void Add(T value)
    {
        if (_count == _items.Length)
        {
            Array.Resize(ref _items, _items.Length == 0 ? 16 : _items.Length * 2);
        }

        _items[_count++] = value;
    }

    public ReadOnlyMemory<T> Slice(int offset, int count) => _items.AsMemory(offset, count);

    public ReadOnlySpan<T> SpanSlice(int offset, int count) => _items.AsSpan(offset, count);

    public void Clear() => _count = 0;

    /// <inheritdoc/>
    public void Send(OutboundBatch batch, WorldSinks sinks)
    {
    }
}
