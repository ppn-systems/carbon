// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Nalix.Abstractions;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Networking.Columns;

/// <summary>
/// Poolable structure-of-arrays columns for <c>EntityDeltaBatch</c>, managed by Nalix
/// <c>TypedObjectPool&lt;DeltaColumns&gt;</c> and exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
internal sealed class DeltaColumns : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Backing capacity ceiling kept across pool returns so an outlier burst does not pin oversized buffers.
    /// </summary>
    internal const int MaxRetainedCapacity = 512;

    private int _poolState;
    private ulong[] _ids = [];
    private float[] _positionsX = [];
    private float[] _positionsY = [];
    private float[] _velocitiesX = [];
    private float[] _velocitiesY = [];
    private float[] _healths = [];
    private float[] _jumpHeights = [];
    private ushort[] _visualEffects = [];
    private int _count;

    /// <summary>Initializes an empty <see cref="DeltaColumns"/> instance for object pooling.</summary>
    public DeltaColumns()
    {
    }

    /// <summary>Shared immutable empty column set used when a batch has zero entities.</summary>
    public static DeltaColumns Empty { get; } = new();

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Number of active rows in the current batch slice.</summary>
    public int Count => _count;

    /// <summary>Allocated row capacity of the backing column arrays.</summary>
    public int Capacity => _ids.Length;

    /// <summary>Active slice of network IDs.</summary>
    public ReadOnlyMemory<ulong> Ids => _ids.AsMemory(0, _count);

    /// <summary>Active slice of X positions.</summary>
    public ReadOnlyMemory<float> PositionsX => _positionsX.AsMemory(0, _count);

    /// <summary>Active slice of Y positions.</summary>
    public ReadOnlyMemory<float> PositionsY => _positionsY.AsMemory(0, _count);

    /// <summary>Active slice of X velocities.</summary>
    public ReadOnlyMemory<float> VelocitiesX => _velocitiesX.AsMemory(0, _count);

    /// <summary>Active slice of Y velocities.</summary>
    public ReadOnlyMemory<float> VelocitiesY => _velocitiesY.AsMemory(0, _count);

    /// <summary>Active slice of current health values.</summary>
    public ReadOnlyMemory<float> Healths => _healths.AsMemory(0, _count);

    /// <summary>Active slice of visual jump height offsets.</summary>
    public ReadOnlyMemory<float> JumpHeights => _jumpHeights.AsMemory(0, _count);

    /// <summary>Active slice of packed <c>ActorVisualEffectMask</c> bitmasks.</summary>
    public ReadOnlyMemory<ushort> VisualEffects => _visualEffects.AsMemory(0, _count);

    /// <summary>Copies <paramref name="entries"/> into grow-only backing arrays and updates <see cref="Count"/>.</summary>
    /// <param name="entries">Delta entries to copy.</param>
    internal void CopyFrom(ReadOnlySpan<EntityDeltaEntry> entries)
    {
        int count = entries.Length;
        if (count == 0)
        {
            _count = 0;
            return;
        }

        if (_ids.Length < count)
        {
            int nextCap = count <= MaxRetainedCapacity
                ? Math.Min(MaxRetainedCapacity, Math.Max(16, (int)BitOperations.RoundUpToPowerOf2((uint)count)))
                : count;
            _ids = new ulong[nextCap];
            _positionsX = new float[nextCap];
            _positionsY = new float[nextCap];
            _velocitiesX = new float[nextCap];
            _velocitiesY = new float[nextCap];
            _healths = new float[nextCap];
            _jumpHeights = new float[nextCap];
            _visualEffects = new ushort[nextCap];
        }

        for (int i = 0; i < count; i++)
        {
            ref readonly EntityDeltaEntry e = ref entries[i];
            _ids[i] = e.NetworkId;
            _positionsX[i] = e.PositionX;
            _positionsY[i] = e.PositionY;
            _velocitiesX[i] = e.VelocityX;
            _velocitiesY[i] = e.VelocityY;
            _healths[i] = e.CurrentHealth;
            _jumpHeights[i] = e.JumpHeight;
            _visualEffects[i] = e.VisualEffects;
        }

        _count = count;
    }

    /// <inheritdoc/>
#pragma warning disable NALIX120 // IPoolStateTracked._poolState is owned exclusively by TypedObjectPool<DeltaColumns>.
    public void ResetForPool()
    {
        _count = 0;
        if (_ids.Length > MaxRetainedCapacity)
        {
            _ids = [];
            _positionsX = [];
            _positionsY = [];
            _velocitiesX = [];
            _velocitiesY = [];
            _healths = [];
            _jumpHeights = [];
            _visualEffects = [];
        }
    }
#pragma warning restore NALIX120
}
