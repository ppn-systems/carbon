// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Desktop.Networking.Replication;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The client's replicated world model: the chunk world, the local simulation, the remote entities and the world's
/// identity, behind one world lock (<see cref="Gate"/>). Network threads never change the chunk world directly; they
/// <see cref="Post"/> a <see cref="WorldInboxEvent"/> and the main thread applies the queue in <see cref="Drain"/>
/// under the lock, so the renderer never reads a chunk mid-change (audit TS-2, the client side of ADR-017).
/// </summary>
internal sealed class ReplicatedWorld
{
    private readonly ConcurrentQueue<WorldInboxEvent> _inbox = new();
    private readonly HashSet<long> _served = [];
    private ChunkWorld2D? _chunkWorld;
    private int _generation;

    /// <summary>Gets the monotonic world-generation counter incremented on every zone transfer, world entry, or disconnect.</summary>
    public int Generation => Volatile.Read(ref _generation);

    /// <summary>Advances the world-generation counter so stale background chunk deltas are ignored.</summary>
    public int AdvanceGeneration() => Interlocked.Increment(ref _generation);

    /// <summary>Gets the world lock. Every read or write of the members below holds it.</summary>
    public Lock Gate { get; } = new();

    public ReplicatedWorld() => this.Entities = new EntityRoster(this.Gate);

    /// <summary>Gets who is here; under <see cref="Gate"/>.</summary>
    public EntityRoster Entities { get; }

    /// <summary>Gets the chunks that arrived or changed whole: their maps and the terrain around them are rebuilt.</summary>
    public List<(int ChunkX, int ChunkY)> DirtyChunks { get; } = new(16);

    /// <summary>Gets the chunks whose map picture a live change altered.</summary>
    public List<(int ChunkX, int ChunkY)> ChangedMapChunks { get; } = new(16);

    /// <summary>Gets the chunks whose terrain mesh, and no other, a live change altered.</summary>
    public List<(int ChunkX, int ChunkY)> ChangedMeshChunks { get; } = new(16);

    /// <summary>Gets those of <see cref="ChangedMeshChunks"/> in which a drawn tile itself changed.</summary>
    public List<(int ChunkX, int ChunkY)> ChangedTileChunks { get; } = new(4);

    /// <summary>Gets or sets the streamed chunk world, or <see langword="null"/> outside a world.</summary>
    public ChunkWorld2D? ChunkWorld
    {
        get => _chunkWorld;
        set
        {
            lock (this.Gate)
            {
                _chunkWorld = value;
                _served.Clear();
            }
        }
    }

    /// <summary>
    /// Gets whether the server has answered for this chunk of the world now held and its changes are applied. A chunk
    /// only generated holds what the seed makes of it, and nothing of what players did there.
    /// </summary>
    public bool HasServerState(int chunkX, int chunkY)
    {
        lock (this.Gate)
        {
            return _served.Contains(Chunk2D.PackKey(chunkX, chunkY));
        }
    }

    /// <summary>Gets or sets the local prediction simulation, or <see langword="null"/> outside a world.</summary>
    public WorldSimulation? Simulation { get; set; }

    /// <summary>Gets or sets the world seed.</summary>
    public ulong Seed { get; set; }

    /// <summary>Gets or sets the world id.</summary>
    public string Id { get; set; } = "skyhaven";

    /// <summary>Gets or sets the world kind.</summary>
    public WorldKind Kind { get; set; } = WorldKind.TownHub;

    /// <summary>Gets or sets the terrain generator key (ADR-050).</summary>
    public string GeneratorKind { get; set; } = "skyhaven";

    /// <summary>Queues a world change from any thread.</summary>
    public void Post(in WorldInboxEvent evt) => _inbox.Enqueue(evt);

    /// <summary>Drops every queued change (disconnect).</summary>
    public void DiscardPending()
    {
        while (_inbox.TryDequeue(out _))
        {
        }
    }

    /// <summary>
    /// Applies the queued changes in order on the calling (main) thread, under <see cref="Gate"/>. Chunk deltas are
    /// imported here; the other events go to <paramref name="handler"/>.
    /// </summary>
    public void Drain(IWorldInboxSink handler)
    {
        if (_inbox.IsEmpty)
        {
            return;
        }

        lock (this.Gate)
        {
            while (_inbox.TryDequeue(out WorldInboxEvent evt))
            {
                switch (evt.Kind)
                {
                    case WorldInboxEventKind.RebuildForRejoin:
                        handler.RebuildWorldForRejoin(in evt);
                        break;
                    case WorldInboxEventKind.ImportChunkDelta:
                        if (evt.WorldGeneration != 0 && evt.WorldGeneration != this.Generation)
                        {
                            break;
                        }

                        if (this.ChunkWorld is not null && evt.Delta is not null)
                        {
                            if (evt.IsStructureRefresh)
                            {
                                handler.ImportRefreshedChunkLocked(evt.Delta);
                                break;
                            }

                            _ = this.ChunkWorld.ImportDelta(evt.Delta);
                            handler.OnChunkDeltaImportedLocked(evt.Delta);
                        }

                        this.DirtyChunks.Add((evt.TileX, evt.TileY));
                        break;
                    case WorldInboxEventKind.ChunkAnswered:
                        if (evt.WorldGeneration == 0 || evt.WorldGeneration == this.Generation)
                        {
                            _ = _served.Add(Chunk2D.PackKey(evt.TileX, evt.TileY));
                        }

                        break;
                    case WorldInboxEventKind.MapPropChanged:
                        handler.ApplyMapPropChanged(evt.TileX, evt.TileY, evt.Durability, evt.IsDestroyed, evt.GrowthStage);
                        break;
                    case WorldInboxEventKind.MapStructureChanged:
                        handler.ApplyMapStructureChanged(evt.TileX, evt.TileY, evt.StructureType, evt.DoorState, evt.IsDamaged, evt.NoRoof);
                        break;
                    case WorldInboxEventKind.ConstructionMarker:
                        handler.ApplyConstructionMarker(evt.Marker);
                        break;
                    case WorldInboxEventKind.ZoneTransfer:
                        handler.ApplyZoneTransfer(in evt);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
