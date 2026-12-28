// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Networking.Columns;
using Carbon.Maps.Streaming;
using Nalix.Abstractions;

namespace Carbon.Maps.Networking;

/// <summary>
/// Poolable structure-of-arrays staging columns for <see cref="FetchMapChunkReply"/>, one group per kind of change, managed
/// by Nalix <c>TypedObjectPool&lt;ChunkDeltaColumns&gt;</c> and exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
public sealed class ChunkDeltaColumns : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Per-group capacity ceiling retained across pool returns so one unusually dense chunk does not pin large arrays.
    /// </summary>
    public const int MaxRetainedCapacity = 1024;

    private readonly PropColumns _props = new();
    private readonly PlantedColumns _planted = new();
    private readonly StructureColumns _structures = new();
    private readonly SiteColumns _sites = new();
    private readonly RecordColumns _records = new();
    private readonly NoRoofColumns _noRoof = new();
    private readonly FallenColumns _fallen = new();
    private int _poolState;
    private int _chunkX;
    private int _chunkY;
    private uint _revision;

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Copies every group of <paramref name="delta"/> that is sent into grow-only backing arrays.</summary>
    /// <param name="delta">Source domain chunk delta.</param>
    public void PopulateFrom(ChunkDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);

        _chunkX = delta.ChunkX;
        _chunkY = delta.ChunkY;
        _revision = delta.Revision;
        _props.Fill(delta.Props);
        _planted.Fill(delta.Props);
        _structures.Fill(delta.Buildings);
        _sites.Fill(delta.Buildings);
        _records.Fill(delta.Buildings);
        _noRoof.Fill(delta.Buildings);
        _fallen.Fill(delta.Buildings);
    }

    /// <summary>Assigns exact-length slices from these columns onto <paramref name="target"/>.</summary>
    /// <param name="target">Destination <see cref="FetchMapChunkReply"/> packet.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    public void ApplyTo(FetchMapChunkReply target, bool isEndOfStream = true)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.IsEndOfStream = isEndOfStream;
        target.IsTerminator = false;
        target.ChunkX = _chunkX;
        target.ChunkY = _chunkY;
        target.Revision = _revision;
        _props.ApplyTo(target);
        _planted.ApplyTo(target);
        _structures.ApplyTo(target);
        _sites.ApplyTo(target);
        _records.ApplyTo(target);
        _noRoof.ApplyTo(target);
        _fallen.ApplyTo(target);
    }

    /// <summary>Detaches all slice references from <paramref name="target"/> before returning columns to the pool.</summary>
    public static void ClearPacket(FetchMapChunkReply target)
    {
        ArgumentNullException.ThrowIfNull(target);

        PropColumns.Clear(target);
        PlantedColumns.Clear(target);
        StructureColumns.Clear(target);
        SiteColumns.Clear(target);
        RecordColumns.Clear(target);
        NoRoofColumns.Clear(target);
        FallenColumns.Clear(target);
    }

    /// <inheritdoc/>
    public void ResetForPool()
    {
        _chunkX = 0;
        _chunkY = 0;
        _revision = 0;
        _props.ResetForPool();
        _planted.ResetForPool();
        _structures.ResetForPool();
        _sites.ResetForPool();
        _records.ResetForPool();
        _noRoof.ResetForPool();
        _fallen.ResetForPool();
    }
}
