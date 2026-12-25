// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The keys of one section in a pooled buffer, returned when disposed.</summary>
internal ref struct RentedKeys<TKey>
{
    private TKey[]? _buffer;
    private int _count;

    public RentedKeys(int capacity) => _buffer = capacity > 0 ? ArrayPool<TKey>.Shared.Rent(capacity) : null;

    public readonly ReadOnlySpan<TKey> Span => _buffer.AsSpan(0, _count);

    public void Add(TKey key) => _buffer![_count++] = key;

    public readonly void Sort() => _buffer.AsSpan(0, _count).Sort();

    public void Dispose()
    {
        if (_buffer is not null)
        {
            ArrayPool<TKey>.Shared.Return(_buffer);
            _buffer = null;
            _count = 0;
        }
    }
}
