// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Chunks.C2S;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.World.Chunks;

/// <summary>
/// Asks the server for what changed in chunks and brings the answers to the world: four requests at a time, none for a
/// world already left, the farm plots the answer no longer names dropped, and the chunks structures changed in asked
/// again.
/// </summary>
internal sealed class ChunkDeltaFetch : IDisposable
{
    private const int MaxConcurrentChunkSyncs = 4;

    private readonly ReplicatedWorld _world;
    private readonly ChunkRingStreamer _ring;
    private readonly ServerConnection _connection;
    private readonly SyncedStructureCatalog _structures;
    private readonly FarmPlotStore _farmPlots;
    private readonly CancellationToken _disposed;
    private readonly SemaphoreSlim _gate = new(MaxConcurrentChunkSyncs, MaxConcurrentChunkSyncs);
    private readonly HashSet<long> _structureChunks = [];
    private readonly ChunkRefresh _refresh;

    public ChunkDeltaFetch(
        ReplicatedWorld world,
        ChunkRingStreamer ring,
        ServerConnection connection,
        SyncedStructureCatalog structures,
        FarmPlotStore farmPlots,
        CancellationToken disposed)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _structures = structures ?? throw new ArgumentNullException(nameof(structures));
        _farmPlots = farmPlots ?? throw new ArgumentNullException(nameof(farmPlots));
        _disposed = disposed;
        _refresh = new ChunkRefresh(world);
    }

    /// <summary>Gets which chunk deltas are asked for.</summary>
    public ChunkDeltaRequests Requests { get; } = new();

    /// <summary>Gets whether there is a link and a world to ask for.</summary>
    public bool CanAsk => _connection.Tcp is { IsConnected: true } && _world.ChunkWorld is not null;

    /// <summary>Asks for what changed in a chunk; the answer is applied on the main thread.</summary>
    /// <returns>A task that ends once the answer is queued or the request has failed; it does not fault.</returns>
    public Task AskAsync(int chunkX, int chunkY) => this.SyncAsync(chunkX, chunkY);

    /// <summary>Remembers that a structure appeared, changed or vanished in the chunk of a tile.</summary>
    public void MarkStructureChanged(int tileX, int tileY) =>
        _ = _structureChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));

    /// <summary>
    /// Asks again for the delta of every chunk a structure appeared, changed or vanished in since the last call: the push
    /// names no anchor, rotation or floor beneath, the delta does. Call on the main thread after the inbox is applied, so
    /// a burst of pushes costs one request per chunk.
    /// </summary>
    public void RequestChangedStructureChunks()
    {
        if (_structureChunks.Count == 0)
        {
            return;
        }

        foreach (long key in _structureChunks)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(key);
            _ = this.SyncAsync(cx, cy, isStructureRefresh: true);
        }

        _structureChunks.Clear();
    }

    /// <summary>Imports the answer to a structure push. Call under the world lock.</summary>
    public void ImportRefreshedLocked(ChunkDelta delta)
    {
        if (_world.ChunkWorld is not null)
        {
            _refresh.ApplyLocked(delta);
        }
    }

    /// <summary>Gets the time the retries of failed requests are counted in.</summary>
    public static double NowSeconds() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <inheritdoc/>
    public void Dispose() => _gate.Dispose();

    private async Task SyncAsync(int cx, int cy, bool isStructureRefresh = false)
    {
        long key = Chunk2D.PackKey(cx, cy);
        int generation = _world.Generation;
        bool gateAcquired = false;
        try
        {
            await _gate.WaitAsync(_disposed).ConfigureAwait(false);
            gateAcquired = true;
            if (_world.Generation != generation)
            {
                return;
            }

            if (ReferenceEquals(_ring.World, _world.ChunkWorld))
            {
                int curCx = _ring.CentreX;
                int curCy = _ring.CentreY;
                if (Math.Abs(cx - curCx) > ChunkDeltaRequests.Radius || Math.Abs(cy - curCy) > ChunkDeltaRequests.Radius)
                {
                    this.Requests.Completed(key, ChunkRequestOutcome.NoDelta, NowSeconds());
                    return;
                }
            }

            TcpSession? tcp = _connection.Tcp;
            if (tcp is null || !tcp.IsConnected)
            {
                if (_world.Generation == generation)
                {
                    this.Requests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
                }

                return;
            }

            StructureCatalog structures = _structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
            bool receivedDelta = false;
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(1500).WithEncrypt(tcp.State.EncryptionEnabled);
            using PacketScope<FetchMapChunk> reqLease = PacketFactory<FetchMapChunk>.Acquire();
            reqLease.Value.ChunkX = cx;
            reqLease.Value.ChunkY = cy;
            reqLease.Value.KnownRevision = this.Requests.KnownRevision(key);

            // Plots the server no longer has are never named: those the reply does not mention are dropped after it.
            long plotMark = _farmPlots.Mark();
            bool completed = false;

            await foreach (FetchMapChunkReply packet in tcp.StreamAnsweredAsync<FetchMapChunkReply>(
                reqLease.Value,
                reqOpts,
                _disposed).ConfigureAwait(false))
            {
                if (packet.IsTerminator)
                {
                    completed = true;
                    continue;
                }

                if (_world.Generation != generation)
                {
                    return;
                }

                ChunkDelta domainDelta = ChunkDeltaPacketMapper.FromPacket(packet, structures);
                receivedDelta = true;
                this.Requests.Received(key, packet.Revision);

                // Imported on the main thread so the renderer never reads a chunk mid-import (audit TS-2).
                _world.Post(WorldInboxEvent.ForChunkDelta(cx, cy, domainDelta, generation, isStructureRefresh));
            }

            if (_world.Generation == generation)
            {
                // The plot packets came before the terminator on the receive loop, so they are all in the store.
                if (completed)
                {
                    _farmPlots.ForgetUnseen(cx, cy, plotMark);
                    _world.Post(WorldInboxEvent.ForChunkAnswered(cx, cy, generation));
                }

                this.Requests.Completed(key, receivedDelta ? ChunkRequestOutcome.Delta : ChunkRequestOutcome.NoDelta, NowSeconds());
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_world.Generation == generation)
            {
                this.Requests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
            }
        }
        finally
        {
            if (gateAcquired)
            {
                try
                {
                    _ = _gate.Release();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }
    }
}
