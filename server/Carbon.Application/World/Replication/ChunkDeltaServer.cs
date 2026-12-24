// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Persistence;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Data;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Replication;

/// <summary>Serves a chunk's changes to the players who may ask for it (audit SA-10).</summary>
internal sealed class ChunkDeltaServer
{
    // Audit SA-10: chunk requests refused since the last warning, and the earliest tick of the next warning.
    private long _refusedChunkRequests;
    private ulong _nextChunkRefusalLogTick;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly SettlementNpcSpawner _settlements;
    private readonly Carbon.Maps.Caverns.CavePortalStreamer _cavePortals;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly ILogger _logger;
    private readonly IWorldClock _clock;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly int _requestReach;

    /// <summary>Initializes a new instance of the <see cref="ChunkDeltaServer"/> class.</summary>
    public ChunkDeltaServer(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        SettlementNpcSpawner settlements,
        Carbon.Maps.Caverns.CavePortalStreamer cavePortals,
        WorldPersistenceFlusher flusher,
        ILogger logger,
        IWorldClock clock,
        float tileSize,
        ushort tickRate,
        int requestReach)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _settlements = settlements;
        _cavePortals = cavePortals;
        _flusher = flusher;
        _logger = logger;
        _clock = clock;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _requestReach = requestReach;
    }

    /// <inheritdoc/>
    internal bool TryCreateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet)
    {
        lock (_gate)
        {
            if (!this.IsChunkInRequestReachLocked(connectionId, chunkX, chunkY))
            {
                this.NoteRefusedChunkRequestLocked(connectionId, chunkX, chunkY);
                packet = null;
                return false;
            }

            return this.TryCreateChunkDeltaPacketLocked(chunkX, chunkY, knownRevision, out packet);
        }
    }

    /// <inheritdoc/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        lock (_gate)
        {
            if (!this.IsChunkInRequestReachLocked(connectionId, chunkX, chunkY))
            {
                this.NoteRefusedChunkRequestLocked(connectionId, chunkX, chunkY);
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

    /// <summary>Reads a chunk's delta with no requester check, for tests that inspect the world from outside.</summary>
    internal bool TryReadChunkDelta(int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet)
    {
        lock (_gate)
        {
            return this.TryCreateChunkDeltaPacketLocked(chunkX, chunkY, knownRevision, out packet);
        }
    }

    // Audit SA-10: a player may request the chunks within _requestReach of its own chunk (Chebyshev distance).
    private bool IsChunkInRequestReachLocked(ulong connectionId, int chunkX, int chunkY)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
            !_simulation.Entities.IsAlive(state.Entity) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        int playerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / _tileSize));
        int playerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / _tileSize));
        return Math.Abs((long)chunkX - playerCx) <= _requestReach && Math.Abs((long)chunkY - playerCy) <= _requestReach;
    }

    // One warning a minute at most, with the count since the last one, so a flood of bad requests cannot flood the log.
    private void NoteRefusedChunkRequestLocked(ulong connectionId, int chunkX, int chunkY)
    {
        _refusedChunkRequests++;
        if (_clock.CurrentTick < _nextChunkRefusalLogTick || !_logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        _logger.LogWarning(
            "Refused {Count} chunk requests outside the requester's reach since the last report; latest from connection {ConnectionId} for chunk ({ChunkX}, {ChunkY}).",
            _refusedChunkRequests,
            connectionId,
            chunkX,
            chunkY);
        _refusedChunkRequests = 0;
        _nextChunkRefusalLogTick = _clock.CurrentTick + (_tickRate * 60UL);
    }

    // A delta that became empty is served too: it tells a requester who holds the chunk that all of it is gone.
    private bool TryGetReadyChunkDeltaLocked(int chunkX, int chunkY, uint knownRevision, out ChunkDelta? delta)
    {
        // A village chunk is never served before its buildings and cave portals exist (ADR-025, ADR-076).
        _settlements.EnsureVillageBuilt(chunkX, chunkY);
        _ = _cavePortals.EnsureCellForChunk(chunkX, chunkY, _flusher.DirtyChunks);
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

    private bool TryCreateChunkDeltaPacketLocked(int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet)
    {
        if (this.TryGetReadyChunkDeltaLocked(chunkX, chunkY, knownRevision, out ChunkDelta? delta) && delta is not null)
        {
            packet = ChunkDeltaPacketMapper.ToPacket(delta, isEndOfStream: true);
            return true;
        }

        packet = null;
        return false;
    }
}
