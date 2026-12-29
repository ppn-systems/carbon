// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using System;
using System.Threading;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Persistence;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Replication;

/// <summary>Serves a chunk's changes to the players who may ask for it (audit SA-10).</summary>
internal sealed class ChunkDeltaServer : IWorldChunkService
{
    private readonly Lock _gate;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly VillageSiteBuilder _villages;
    private readonly Carbon.Maps.Landmarks.GeneratedSiteStreamer _sites;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly ChunkReach _reach;
    private readonly ChunkRefusalLog _refusals;

    /// <summary>Initializes a new instance of the <see cref="ChunkDeltaServer"/> class.</summary>
    public ChunkDeltaServer(
        Lock gate,
        ChunkWorld2D chunkWorld,
        VillageSiteBuilder villages,
        Carbon.Maps.Landmarks.GeneratedSiteStreamer sites,
        WorldPersistenceFlusher flusher,
        ChunkReach reach,
        ChunkRefusalLog refusals)
    {
        _gate = gate;
        _chunkWorld = chunkWorld;
        _villages = villages;
        _sites = sites;
        _flusher = flusher;
        _reach = reach;
        _refusals = refusals;
    }

    /// <inheritdoc/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, FetchMapChunkReply target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        lock (_gate)
        {
            if (!_reach.IsWithinLocked(connectionId, chunkX, chunkY))
            {
                _refusals.NoteLocked(connectionId, chunkX, chunkY);
                return false;
            }

            if (this.TryGetReadyChunkDeltaLocked(chunkX, chunkY, knownRevision, out ChunkDelta? delta) && delta is not null)
            {
                if (columns is not null)
                {
                    ChunkDeltaPacketMapper.PopulatePacket(delta, target, columns, isEndOfStream);
                }
                else
                {
                    ChunkDeltaPacketMapper.PopulatePacket(delta, target, isEndOfStream);
                }

                return true;
            }

            return false;
        }
    }

    // A delta that became empty is served too: it tells a requester who holds the chunk that all of it is gone.
    private bool TryGetReadyChunkDeltaLocked(int chunkX, int chunkY, uint knownRevision, out ChunkDelta? delta)
    {
        // A village chunk is never served before its buildings and cave portals exist (ADR-025, ADR-076).
        _villages.EnsureBuilt(chunkX, chunkY);
        _ = _sites.EnsureForChunk(chunkX, chunkY, _flusher.DirtyChunks);
        if (_chunkWorld.TryGetDelta(chunkX, chunkY, out ChunkDelta? found) &&
            found is not null &&
            found.Revision > knownRevision)
        {
            delta = found;
            return true;
        }

        delta = null;
        return false;
    }
}
