// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// The tiles of the loaded chunks that hold structures of the kinds its owner draws, so that a renderer walks only those
/// instead of scanning the view. It is rebuilt when the structures, the loaded chunks or the world change; a furnace
/// counts only while it is lit.
/// </summary>
internal sealed class VisibleStructureEffectIndex
{
    private readonly Dictionary<StructureKind, List<(int Tx, int Ty)>> _buckets = [];
    private ChunkWorld2D? _world;
    private int _revision;
    private int _residency;

    /// <summary>Initializes a new instance of the <see cref="VisibleStructureEffectIndex"/> class.</summary>
    /// <param name="kinds">The kinds it lists.</param>
    public VisibleStructureEffectIndex(params ReadOnlySpan<StructureKind> kinds)
    {
        foreach (StructureKind kind in kinds)
        {
            _buckets[kind] = [];
        }
    }

    /// <summary>Gets the listed tiles of <paramref name="kind"/>; empty for a kind the index was not made for.</summary>
    public ReadOnlySpan<(int Tx, int Ty)> GetSpan(StructureKind kind) =>
        _buckets.TryGetValue(kind, out List<(int Tx, int Ty)>? list)
            ? CollectionsMarshal.AsSpan(list)
            : ReadOnlySpan<(int Tx, int Ty)>.Empty;

    /// <summary>Brings the index up to date.</summary>
    /// <returns><see langword="true"/> when it was rebuilt.</returns>
    public bool Refresh(ChunkWorld2D chunkWorld)
    {
        ArgumentNullException.ThrowIfNull(chunkWorld);
        int revision = chunkWorld.Buildings.Revision;
        int residency = chunkWorld.Chunks.ResidencyRevision;
        if (ReferenceEquals(_world, chunkWorld) && _revision == revision && _residency == residency)
        {
            return false;
        }

        _world = chunkWorld;
        _revision = revision;
        _residency = residency;
        this.Rebuild(chunkWorld);
        return true;
    }

    private void Rebuild(ChunkWorld2D chunkWorld)
    {
        foreach (List<(int Tx, int Ty)> bucket in _buckets.Values)
        {
            bucket.Clear();
        }

        BuildingGrid buildings = chunkWorld.Buildings;
        if (buildings.StructureCount == 0)
        {
            return;
        }

        foreach (Chunk2D chunk in chunkWorld.Chunks.Active)
        {
            int baseCellX = chunk.ChunkX << 1;
            int baseCellY = chunk.ChunkY << 1;
            for (int cy = 0; cy < 2; cy++)
            {
                for (int cx = 0; cx < 2; cx++)
                {
                    if (buildings.HasStructuresInCell(baseCellX + cx, baseCellY + cy))
                    {
                        this.AddCell(buildings, (baseCellX + cx) << 4, (baseCellY + cy) << 4);
                    }
                }
            }
        }
    }

    private void AddCell(BuildingGrid buildings, int startX, int startY)
    {
        for (int wy = startY; wy < startY + 16; wy++)
        {
            for (int wx = startX; wx < startX + 16; wx++)
            {
                if (buildings.TryGetStructure(wx, wy, out StructureTile st) &&
                    !st.IsDestroyed &&
                    (st.Type != StructureKind.Furnace || st.DoorState == DoorState.Open) &&
                    _buckets.TryGetValue(st.Type, out List<(int Tx, int Ty)>? bucket))
                {
                    bucket.Add((wx, wy));
                }
            }
        }
    }
}
