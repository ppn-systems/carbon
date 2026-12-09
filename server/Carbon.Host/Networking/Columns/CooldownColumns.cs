// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Nalix.Abstractions;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Networking.Columns;

/// <summary>
/// Poolable structure-of-arrays columns for <c>PlayerStatsSync</c> cooldown arrays, managed by Nalix
/// <c>TypedObjectPool&lt;CooldownColumns&gt;</c> and exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
internal sealed class CooldownColumns : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Backing capacity ceiling kept across pool returns so an outlier burst does not pin oversized buffers.
    /// </summary>
    internal const int MaxRetainedCapacity = 64;

    private int _poolState;
    private ushort[] _skillIds = [];
    private float[] _remainingSeconds = [];
    private int _count;

    /// <summary>Initializes an empty <see cref="CooldownColumns"/> instance for object pooling.</summary>
    public CooldownColumns()
    {
    }

    /// <summary>Shared immutable empty column set used when no skills are on cooldown.</summary>
    public static CooldownColumns Empty { get; } = new();

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Number of active cooldown entries in the current slice.</summary>
    public int Count => _count;

    /// <summary>Allocated entry capacity of the backing column arrays.</summary>
    public int Capacity => _skillIds.Length;

    /// <summary>Active slice of cooldown skill IDs.</summary>
    public ReadOnlyMemory<ushort> SkillIds => _skillIds.AsMemory(0, _count);

    /// <summary>Active slice of remaining cooldown seconds.</summary>
    public ReadOnlyMemory<float> RemainingSeconds => _remainingSeconds.AsMemory(0, _count);

    /// <summary>Copies <paramref name="entries"/> into grow-only backing arrays and updates <see cref="Count"/>.</summary>
    /// <param name="entries">Active cooldown entries to copy.</param>
    internal void CopyFrom(ReadOnlySpan<CooldownEntry> entries)
    {
        int count = entries.Length;
        if (count == 0)
        {
            _count = 0;
            return;
        }

        if (_skillIds.Length < count)
        {
            int nextCap = count <= MaxRetainedCapacity
                ? Math.Min(MaxRetainedCapacity, Math.Max(8, (int)BitOperations.RoundUpToPowerOf2((uint)count)))
                : count;
            _skillIds = new ushort[nextCap];
            _remainingSeconds = new float[nextCap];
        }

        for (int i = 0; i < count; i++)
        {
            CooldownEntry entry = entries[i];
            _skillIds[i] = entry.SkillId;
            _remainingSeconds[i] = entry.RemainingSeconds;
        }

        _count = count;
    }

    /// <inheritdoc/>
#pragma warning disable NALIX120 // IPoolStateTracked._poolState is owned exclusively by TypedObjectPool<CooldownColumns>.
    public void ResetForPool()
    {
        _count = 0;
        if (_skillIds.Length > MaxRetainedCapacity)
        {
            _skillIds = [];
            _remainingSeconds = [];
        }
    }
#pragma warning restore NALIX120
}
