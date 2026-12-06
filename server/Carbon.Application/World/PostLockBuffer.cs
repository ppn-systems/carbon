// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Carbon.Application.World;

/// <summary>
/// A copy of one of the world's scratch lists, taken under the world lock and read after it is released, so a direct
/// (non-tick) mutation dispatches without holding <c>_gate</c>. Fills a caller's stack buffer and rents from
/// <see cref="ArrayPool{T}"/> only when the list outgrows it (zero steady-state allocation). Declare it as a plain local
/// (a <see langword="using"/> local is read-only, so a fill would land on a copy) and call <see cref="Dispose"/> in a
/// <see langword="finally"/>.
/// </summary>
/// <typeparam name="T">Element type.</typeparam>
internal ref struct PostLockBuffer<T>
{
    private readonly Span<T> _stack;
    private T[]? _rented;
    private int _count;

    /// <summary>Initializes a new instance of the <see cref="PostLockBuffer{T}"/> struct over a stack buffer.</summary>
    /// <param name="stack">Caller-owned buffer used while the copy fits.</param>
    public PostLockBuffer(Span<T> stack) => _stack = stack;

    /// <summary>Gets the number of copied items.</summary>
    public readonly int Count => _count;

    /// <summary>Gets the copied items.</summary>
    public readonly ReadOnlySpan<T> Items => _rented is not null ? _rented.AsSpan(0, _count) : _stack[.._count];

    /// <summary>Replaces the contents with a copy of <paramref name="source"/>.</summary>
    /// <param name="source">A scratch list filled under the world lock.</param>
    public void CopyFrom(List<T> source)
    {
        this.Dispose();
        _count = source.Count;
        if (_count == 0)
        {
            return;
        }

        if (_count <= _stack.Length)
        {
            CollectionsMarshal.AsSpan(source).CopyTo(_stack);
            return;
        }

        _rented = ArrayPool<T>.Shared.Rent(_count);
        CollectionsMarshal.AsSpan(source).CopyTo(_rented);
    }

    /// <summary>Returns a rented array to the pool and empties the buffer.</summary>
    public void Dispose()
    {
        if (_rented is not null)
        {
            ArrayPool<T>.Shared.Return(_rented);
            _rented = null;
        }

        _count = 0;
    }
}
