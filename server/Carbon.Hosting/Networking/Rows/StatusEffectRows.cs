// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Entities.Vitals;
using Nalix.Abstractions;

namespace Carbon.Hosting.Networking.Rows;

/// <summary>
/// Poolable row buffer of a <c>StatusEffectsChangedEvent</c>, managed by Nalix <c>TypedObjectPool&lt;StatusEffectRows&gt;</c> and exposed as an exact-length
/// <see cref="ReadOnlyMemory{T}"/> slice.
/// </summary>
internal sealed class StatusEffectRows : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Backing capacity ceiling kept across pool returns so an outlier burst does not pin oversized buffers.
    /// </summary>
    internal const int MaxRetainedCapacity = 32;

    private int _poolState;
    private StatusEffectWire[] _rows = [];
    private int _count;

    /// <summary>Initializes an empty <see cref="StatusEffectRows"/> instance for object pooling.</summary>
    public StatusEffectRows()
    {
    }

    /// <summary>Shared never-written rows of an empty list.</summary>
    public static StatusEffectRows Empty { get; } = new();

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Number of rows in the current slice.</summary>
    public int Count => _count;

    /// <summary>Allocated capacity of the backing buffer.</summary>
    public int Capacity => _rows.Length;

    /// <summary>The active rows.</summary>
    public ReadOnlyMemory<StatusEffectWire> Rows => _rows.AsMemory(0, _count);

    /// <summary>Copies <paramref name="entries"/> into the grow-only backing buffer.</summary>
    /// <param name="entries">Entries to copy.</param>
    internal void CopyFrom(ReadOnlySpan<StatusEffectEntry> entries)
    {
        _count = entries.Length;
        if (_rows.Length < _count)
        {
            _rows = new StatusEffectWire[_count <= MaxRetainedCapacity
                ? Math.Min(MaxRetainedCapacity, Math.Max(8, (int)BitOperations.RoundUpToPowerOf2((uint)_count)))
                : _count];
        }

        for (int i = 0; i < _count; i++)
        {
            StatusEffectEntry entry = entries[i];
            _rows[i] = new StatusEffectWire
            {
                EffectId = entry.EffectId,
                Stacks = entry.Stacks,
                RemainingMs = entry.RemainingMs,
                DurationMs = entry.DurationMs,
                Magnitude = entry.Magnitude,
                SourceKind = entry.SourceKind,
                SourceId = entry.SourceId,
                Level = entry.Level,
            };
        }
    }

    /// <inheritdoc/>
    public void ResetForPool()
    {
        _count = 0;
        if (_rows.Length > MaxRetainedCapacity)
        {
            _rows = [];
        }
    }
}
