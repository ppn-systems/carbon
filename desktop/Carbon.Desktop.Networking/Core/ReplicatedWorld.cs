// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Threading;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Networking.Core;

/// <summary>
/// The client's replicated world model: the chunk world, the local simulation, the remote entities and the world's
/// identity, behind one world lock (<see cref="Gate"/>). Network threads never change the chunk world directly; they
/// <see cref="Post"/> a <see cref="WorldInboxEvent"/> and the main thread applies the queue in <see cref="Drain"/>
/// under the lock, so the renderer never reads a chunk mid-change (audit TS-2, the client side of ADR-017). What one
/// frame does not take waits in an <see cref="InboxBacklog"/>.
/// </summary>
internal sealed class ReplicatedWorld
{
    private readonly ConcurrentQueue<WorldInboxEvent> _inbox = new();
    private readonly InboxBacklog _backlog = new();
    private int _generation;

    // Set and read under Gate only.
    private bool _takeAll;

    /// <summary>Gets the monotonic world-generation counter incremented on every zone transfer, world entry, or disconnect.</summary>
    public int Generation => Volatile.Read(ref _generation);

    /// <summary>Advances the world-generation counter so stale background chunk deltas are ignored.</summary>
    public int AdvanceGeneration() => Interlocked.Increment(ref _generation);

    /// <summary>Gets <paramref name="name"/>, or the home world when there is none.</summary>
    public static string Named(string? name) => string.IsNullOrWhiteSpace(name) ? WorldGeneratorFactory.SkyhavenKind : name;

    /// <summary>Gets the world lock. Every read or write of the members below holds it.</summary>
    public Lock Gate { get; } = new();

    public ReplicatedWorld()
    {
        this.Entities = new EntityRoster(this.Gate);
        this.Changed = new ChangedChunks(this.Gate);
    }

    /// <summary>Gets who is here; under <see cref="Gate"/>.</summary>
    public EntityRoster Entities { get; }

    /// <summary>Gets the chunks to draw again; under <see cref="Gate"/>.</summary>
    public ChangedChunks Changed { get; }

    /// <summary>Gets or sets the streamed chunk world, or <see langword="null"/> outside a world.</summary>
    public ChunkWorld2D? ChunkWorld { get; set; }

    /// <summary>Gets or sets the local prediction simulation, or <see langword="null"/> outside a world.</summary>
    public WorldSimulation? Simulation { get; set; }

    /// <summary>Gets or sets the world seed.</summary>
    public ulong Seed { get; set; }

    /// <summary>Gets or sets the world id.</summary>
    public string Id { get; set; } = WorldGeneratorFactory.SkyhavenKind;

    /// <summary>Gets or sets the world kind.</summary>
    public WorldKind Kind { get; set; } = WorldKind.TownHub;

    /// <summary>Gets or sets the terrain generator key (ADR-050).</summary>
    public string GeneratorKind { get; set; } = WorldGeneratorFactory.SkyhavenKind;

    /// <summary>Queues a world change from any thread.</summary>
    public void Post(in WorldInboxEvent evt) => _inbox.Enqueue(evt);

    /// <summary>Drops every queued change (disconnect).</summary>
    public void DiscardPending()
    {
        lock (this.Gate)
        {
            while (_inbox.TryDequeue(out _))
            {
            }

            _backlog.Clear();
        }
    }

    /// <summary>
    /// Makes the next drain that has answers about chunks take all there is: a world was just built around the player, and
    /// what is known about it goes in before it is shown. A drain with no answer leaves this in place. The caller holds the
    /// lock.
    /// </summary>
    public void TakeAllNextLocked() => _takeAll = true;

    /// <summary>Lets go of the world's chunks, simulation and seed; the caller holds the lock.</summary>
    public void LeaveLocked()
    {
        this.ChunkWorld = null;
        this.Simulation = null;
        this.Seed = 0UL;
    }

    /// <summary>
    /// Applies the queued changes on the calling (main) thread, under <see cref="Gate"/>. Chunk deltas are imported here;
    /// the other events go to <paramref name="handler"/>. Only <see cref="InboxBacklog.ChunkChangesPerFrame"/> deltas are
    /// taken, nearest <paramref name="centre"/> first; what waits keeps the order it had within its chunk.
    /// </summary>
    /// <param name="handler">Takes what is not a chunk delta.</param>
    /// <param name="centre">The player's chunk.</param>
    public void Drain(IWorldInboxSink handler, (int X, int Y) centre = default)
    {
        if (_inbox.IsEmpty && _backlog.IsEmpty)
        {
            return;
        }

        lock (this.Gate)
        {
            while (_inbox.TryDequeue(out WorldInboxEvent posted))
            {
                _backlog.Add(in posted);
            }

            while (_backlog.TryTakeBeforeMove(out WorldInboxEvent before))
            {
                this.ApplyLocked(handler, in before);
            }

            // Read after the moves: one of them may just have built the world.
            bool everything = _takeAll && _backlog.HasAnswer(this.Generation);
            _takeAll &= !everything;
            _backlog.Choose(centre, this.Generation, everything);
            while (_backlog.TryTake(out WorldInboxEvent evt))
            {
                this.ApplyLocked(handler, in evt);
            }
        }
    }

    private void ApplyLocked(IWorldInboxSink handler, in WorldInboxEvent evt)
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

                this.Changed.AddWhole(evt.TileX, evt.TileY);
                break;
            case WorldInboxEventKind.ChunkAnswered:
                if (evt.WorldGeneration == 0 || evt.WorldGeneration == this.Generation)
                {
                    this.ChunkWorld?.Told.Note(evt.TileX, evt.TileY);
                }

                break;
            case WorldInboxEventKind.MapPropChanged:
                handler.ApplyMapPropChanged(in evt);
                break;
            case WorldInboxEventKind.MapStructureChanged:
                handler.ApplyMapStructureChanged(in evt);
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
