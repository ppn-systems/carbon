// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Thread-safe callback bridge mirroring <see cref="Building.BuildingGrid"/> and <see cref="ConstructionLedger"/>
/// mutations into <see cref="ChunkDeltaStore"/> and resident chunks.
/// </summary>
internal sealed class ChunkDeltaRecorder
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;

    public ChunkDeltaRecorder(Lock gate, ChunkDeltaStore deltas, ChunkStreamer streamer)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
    }

    public void OnStructureChanged(int worldTileX, int worldTileY, StructureTile structure)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            if (structure.IsOccupied)
            {
                delta.Buildings.SetStructure(lx, ly, in structure);
                if (_streamer.TryGet(cx, cy, out Chunk2D? chunk) && chunk is not null)
                {
                    int propIdx = chunk.FindPropIndexAt(lx, ly);
                    if (propIdx >= 0 && chunk.Props[propIdx].Destructibility.IsDestructible && !chunk.Props[propIdx].Destructibility.IsDestroyed)
                    {
                        chunk.SetProp(propIdx, chunk.Props[propIdx] with { Destructibility = chunk.Props[propIdx].Destructibility.ApplyDamage(float.MaxValue) });
                    }
                }
            }
            else
            {
                delta.Buildings.RemoveStructure(lx, ly);
            }
        }
    }

    public void OnConstructionSiteChanged(int anchorTileX, int anchorTileY, ConstructionSite? site)
    {
        int cx = Chunk2D.ToChunkCoord(anchorTileX);
        int cy = Chunk2D.ToChunkCoord(anchorTileY);
        int lx = Chunk2D.ToLocalCoord(anchorTileX);
        int ly = Chunk2D.ToLocalCoord(anchorTileY);

        lock (_gate)
        {
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            if (site is null)
            {
                delta.Buildings.RemoveSite(lx, ly);
            }
            else
            {
                delta.Buildings.SetSite(lx, ly, site);
            }
        }
    }

    public void OnStructureRecordChanged(int worldTileX, int worldTileY, StructureRecord? record)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            if (record is { } value)
            {
                delta.Buildings.SetStructureRecord(lx, ly, value);
            }
            else
            {
                delta.Buildings.RemoveStructureRecord(lx, ly);
            }
        }
    }

    public void OnStructureConnectivityUpdated(int worldTileX, int worldTileY, WallConnectivityMask connectivity)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            if (_deltas.TryGet(cx, cy, out ChunkDelta? delta) && delta is not null)
            {
                delta.Buildings.RefreshStructureConnectivity(lx, ly, connectivity);
            }
        }
    }

    public void OnNoRoofChanged(int worldTileX, int worldTileY, bool noRoof)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            delta.Buildings.SetNoRoof(lx, ly, noRoof);
        }
    }
}
