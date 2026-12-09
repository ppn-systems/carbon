// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Nalix.Abstractions;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Networking.Columns;

/// <summary>
/// Poolable structure-of-arrays columns for <c>StatusEffectSync</c>, managed by Nalix
/// <c>TypedObjectPool&lt;StatusEffectColumns&gt;</c> and exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
internal sealed class StatusEffectColumns : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Backing capacity ceiling kept across pool returns so an outlier burst does not pin oversized buffers.
    /// </summary>
    internal const int MaxRetainedCapacity = 32;

    private int _poolState;
    private ushort[] _effectIds = [];
    private byte[] _stacks = [];
    private uint[] _remainingMs = [];
    private uint[] _durationMs = [];
    private float[] _magnitudes = [];
    private byte[] _sourceKinds = [];
    private ushort[] _sourceIds = [];
    private byte[] _levels = [];
    private int _count;

    /// <summary>Initializes an empty <see cref="StatusEffectColumns"/> instance for object pooling.</summary>
    public StatusEffectColumns()
    {
    }

    /// <summary>The shared, never-written columns of an empty status-effect snapshot.</summary>
    public static StatusEffectColumns Empty { get; } = new();

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Number of active rows in the current snapshot slice.</summary>
    public int Count => _count;

    /// <summary>Allocated row capacity of the backing column arrays.</summary>
    public int Capacity => _effectIds.Length;

    /// <summary>Active slice of effect IDs.</summary>
    public ReadOnlyMemory<ushort> EffectIds => _effectIds.AsMemory(0, _count);

    /// <summary>Active slice of stack counts.</summary>
    public ReadOnlyMemory<byte> Stacks => _stacks.AsMemory(0, _count);

    /// <summary>Active slice of remaining durations in milliseconds.</summary>
    public ReadOnlyMemory<uint> RemainingMs => _remainingMs.AsMemory(0, _count);

    /// <summary>Active slice of total durations in milliseconds.</summary>
    public ReadOnlyMemory<uint> DurationMs => _durationMs.AsMemory(0, _count);

    /// <summary>Active slice of magnitudes.</summary>
    public ReadOnlyMemory<float> Magnitudes => _magnitudes.AsMemory(0, _count);

    /// <summary>Active slice of source kinds.</summary>
    public ReadOnlyMemory<byte> SourceKinds => _sourceKinds.AsMemory(0, _count);

    /// <summary>Active slice of source IDs.</summary>
    public ReadOnlyMemory<ushort> SourceIds => _sourceIds.AsMemory(0, _count);

    /// <summary>Active slice of effect levels.</summary>
    public ReadOnlyMemory<byte> Levels => _levels.AsMemory(0, _count);

    /// <summary>Copies <paramref name="entries"/> into grow-only backing arrays and updates <see cref="Count"/>.</summary>
    /// <param name="entries">Status effect entries to copy.</param>
    internal void CopyFrom(ReadOnlySpan<StatusEffectEntry> entries)
    {
        int count = entries.Length;
        if (count == 0)
        {
            _count = 0;
            return;
        }

        if (_effectIds.Length < count)
        {
            int nextCap = count <= MaxRetainedCapacity
                ? Math.Min(MaxRetainedCapacity, Math.Max(8, (int)BitOperations.RoundUpToPowerOf2((uint)count)))
                : count;
            _effectIds = new ushort[nextCap];
            _stacks = new byte[nextCap];
            _remainingMs = new uint[nextCap];
            _durationMs = new uint[nextCap];
            _magnitudes = new float[nextCap];
            _sourceKinds = new byte[nextCap];
            _sourceIds = new ushort[nextCap];
            _levels = new byte[nextCap];
        }

        for (int i = 0; i < count; i++)
        {
            StatusEffectEntry entry = entries[i];
            _effectIds[i] = entry.EffectId;
            _stacks[i] = entry.Stacks;
            _remainingMs[i] = entry.RemainingMs;
            _durationMs[i] = entry.DurationMs;
            _magnitudes[i] = entry.Magnitude;
            _sourceKinds[i] = entry.SourceKind;
            _sourceIds[i] = entry.SourceId;
            _levels[i] = entry.Level;
        }

        _count = count;
    }

    /// <inheritdoc/>
#pragma warning disable NALIX120 // IPoolStateTracked._poolState is owned exclusively by TypedObjectPool<StatusEffectColumns>.
    public void ResetForPool()
    {
        _count = 0;
        if (_effectIds.Length > MaxRetainedCapacity)
        {
            _effectIds = [];
            _stacks = [];
            _remainingMs = [];
            _durationMs = [];
            _magnitudes = [];
            _sourceKinds = [];
            _sourceIds = [];
            _levels = [];
        }
    }
#pragma warning restore NALIX120
}
