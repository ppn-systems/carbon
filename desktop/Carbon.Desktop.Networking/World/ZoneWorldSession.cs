// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// The streamed map of the zone the player is in: the local generator, building the world on entry, keeping the chunks
/// around the player loaded and in step with the server's deltas, and applying its prop and structure changes.
/// </summary>
internal sealed class ZoneWorldSession : SessionFeature, IDisposable
{
    private const int MaxConcurrentChunkSyncs = 4;

    private readonly PropNews _props;
    private readonly PieceNews _pieces;
    private readonly ChunkRefresh _refresh;
    private readonly HeroBlowNotices _blows;
    private readonly SemaphoreSlim _chunkSyncGate = new(MaxConcurrentChunkSyncs, MaxConcurrentChunkSyncs);
    private readonly HashSet<long> _structureChunks = [];
    private readonly HashSet<long> _touchedCaveChunksScratch = new(4);
    private readonly ChunkRingStreamer _ring = new();
    private Carbon.Maps.Caverns.CavePortalStreamer? _cavePortals;

    // ADR-045 D7: a generator caches its own world's river regions, so the session keeps one per seed and catalog.
    // Re-entries into the same world share it: none rebuilds regions an earlier one already built.
    private readonly Lock _generatorGate = new();
    private ProceduralWorldGenerator? _generator;
    private ulong _generatorSeed;
    private StructureCatalog? _generatorStructures;

    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly ServerClock _clock;
    private readonly SyncedStructureCatalog _structures;
    private readonly LocomotionSession _locomotion;
    private readonly ConstructionSession _construction;
    private readonly ServerConnection _connection;
    private readonly SessionFeedback _feedback;
    private readonly FarmPlotStore _farmPlots;
    private readonly CancellationToken _disposed;

    /// <summary>Initializes the session.</summary>
    public ZoneWorldSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        ServerClock clock,
        SyncedStructureCatalog structures,
        SyncedItemCatalog items,
        InventoryBag bag,
        LocomotionSession locomotion,
        ConstructionSession construction,
        ServerConnection connection,
        SessionFeedback feedback,
        FarmPlotStore farmPlots,
        CancellationToken disposed)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _structures = structures ?? throw new ArgumentNullException(nameof(structures));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _farmPlots = farmPlots ?? throw new ArgumentNullException(nameof(farmPlots));
        _disposed = disposed;
        _props = new PropNews(world, feedback);
        _pieces = new PieceNews(world, feedback);
        _refresh = new ChunkRefresh(world);
        _blows = new HeroBlowNotices(bag, items, feedback);
    }

    /// <summary>Gets which chunk deltas are asked for.</summary>
    public ChunkDeltaRequests ChunkRequests { get; } = new();

    /// <summary>
    /// Gets the local world generator for <paramref name="seed"/>, creating it the first time. Villages are planned from
    /// <c>structures.json</c> footprints, so the generator takes the server's synced catalog; entering the world waits for
    /// the config sync. The same seed and catalog return the same generator.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown before the first config sync.</exception>
    public ProceduralWorldGenerator CreateWorldGenerator(ulong seed)
    {
        StructureCatalog structures = _structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
        lock (_generatorGate)
        {
            if (_generator is null || _generatorSeed != seed || !ReferenceEquals(_generatorStructures, structures))
            {
                _generator = new(seed, structures: structures);
                _generatorSeed = seed;
                _generatorStructures = structures;
            }

            return _generator;
        }
    }

    public Carbon.Maps.Generators.IWorldGenerator CreateZoneGenerator(string generatorKind, ulong seed, float frequency, float tileSize)
    {
        StructureCatalog structures = _structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
        bool isProcedural =
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.TowerKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.RiftKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.WarfieldKind, StringComparison.OrdinalIgnoreCase);

        if (isProcedural &&
            MathF.Abs(frequency - Carbon.Maps.Generators.ProceduralWorldGenerator.DefaultFrequency) < 1e-7f &&
            MathF.Abs(tileSize - Carbon.Maps.Generators.WorldGenerationConfig.DefaultTileSize) < 1e-4f)
        {
            return this.CreateWorldGenerator(seed);
        }

        return Carbon.Maps.Generators.WorldGeneratorFactory.Create(generatorKind, seed, frequency, tileSize, structures);
    }

    public void InitializeZoneWorldLocked(
        string worldId,
        WorldKind worldKind,
        string generatorKind,
        ulong worldSeed,
        float frequency,
        Vector2 initialPos)
    {
        _world.Id = ReplicatedWorld.Named(worldId);
        _world.Kind = worldKind;
        _world.GeneratorKind = ReplicatedWorld.Named(generatorKind);
        _world.Seed = worldSeed;

        Carbon.Maps.Generators.IWorldGenerator generator = this.CreateZoneGenerator(_world.GeneratorKind, worldSeed, frequency, _avatar.TileSize);
        _world.ChunkWorld = new ChunkWorld2D(generator, _avatar.TileSize, frequency);
        _world.ChunkWorld.Water.Rules = _locomotion.WaterRules;
        if (string.Equals(_world.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase))
        {
            Carbon.Maps.Worlds.SkyhavenLayout.MaterializeSkyhaven(_world.ChunkWorld, generator.Structures);
        }
        else if (worldKind == WorldKind.Overworld)
        {
            Carbon.Maps.Worlds.SkyhavenLayout.MaterializeOverworldSpawnBalloon(_world.ChunkWorld, generator.Structures, _world.ChunkWorld.SpawnTile);
        }

        _construction.ClearLocked();
        _cavePortals = new Carbon.Maps.Caverns.CavePortalStreamer(_world.ChunkWorld);
        this.RecentreLocked(initialPos);
        _world.Simulation = new WorldSimulation(_clock.TickRate, _avatar.TileSize)
        {
            WorldPhysics = _world.ChunkWorld.Physics,
        };
        _avatar.Entity = _world.Simulation.SpawnNetworkEntity(_avatar.NetworkId, initialPos, radius: 7f);
        _locomotion.SyncCreativePhysicsLocked();
        _world.Simulation.Entities.SetVelocity(_avatar.Entity, new Velocity2D(0f, 0f, 5f));
        _avatar.RefreshReadyLocked();
    }

    /// <summary>Streams the chunks around <paramref name="pos"/> as the player moves, and asks for their changes.</summary>
    public void FollowLocked(Vector2 pos)
    {
        if (_ring.Follow(_world.ChunkWorld!, pos))
        {
            this.MaterializeCavePortalsLocked();
        }

        _construction.FollowLocked(
            Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / _avatar.TileSize)), Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / _avatar.TileSize)));
        this.RequestMissingChunkDeltasAround(pos);
    }

    /// <summary>Moves a loaded world to where the player entered or rejoined it.</summary>
    public void RecentreLocked(Vector2 pos)
    {
        _construction.ForgetDeconstructionsLocked();
        _ring.Recentre(_world.ChunkWorld!, pos);
        this.MaterializeCavePortalsLocked();
    }

    /// <summary>Forgets the chunk requests: the world they were for is being left.</summary>
    public void ResetRequests() => this.ChunkRequests.Reset();

    /// <summary>Forgets the streamed world.</summary>
    public void ResetLocked()
    {
        this.ChunkRequests.Reset();
        _cavePortals = null;
        _ring.Reset();
    }

    /// <inheritdoc/>
    public void Dispose() => _chunkSyncGate.Dispose();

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
            _ = this.SyncChunkDeltaAsync(cx, cy, isStructureRefresh: true);
        }

        _structureChunks.Clear();
    }

    private void MaterializeCavePortalsLocked()
    {
        _touchedCaveChunksScratch.Clear();
        int placed = _cavePortals?.EnsureAroundChunkRadius(_ring.CentreX, _ring.CentreY, ChunkRingStreamer.LoadRadius, _touchedCaveChunksScratch) ?? 0;
        if (placed <= 0)
        {
            return;
        }

        foreach (long packedKey in _touchedCaveChunksScratch)
        {
            (int dirtyCx, int dirtyCy) = Chunk2D.UnpackKey(packedKey);
            _world.Changed.AddWhole(dirtyCx, dirtyCy);
        }
    }

    public void RequestMissingChunkDeltasAround(Vector2 pos)
    {
        if (_connection.Tcp is not { IsConnected: true } || _world.ChunkWorld is null)
        {
            return;
        }

        int cx0 = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / _avatar.TileSize));
        int cy0 = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / _avatar.TileSize));
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        int count = this.ChunkRequests.Collect(cx0, cy0, NowSeconds(), keys);
        for (int i = 0; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            _ = this.SyncChunkDeltaAsync(cx, cy);
        }
    }

    private static double NowSeconds() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private async Task SyncChunkDeltaAsync(int cx, int cy, bool isStructureRefresh = false)
    {
        long key = Chunk2D.PackKey(cx, cy);
        int generation = _world.Generation;
        bool gateAcquired = false;
        try
        {
            await _chunkSyncGate.WaitAsync(_disposed).ConfigureAwait(false);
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
                    this.ChunkRequests.Completed(key, ChunkRequestOutcome.NoDelta, NowSeconds());
                    return;
                }
            }

            TcpSession? tcp = _connection.Tcp;
            if (tcp is null || !tcp.IsConnected)
            {
                if (_world.Generation == generation)
                {
                    this.ChunkRequests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
                }

                return;
            }

            StructureCatalog structures = _structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
            bool receivedDelta = false;
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(1500).WithEncrypt(tcp.State.EncryptionEnabled);
            using PacketScope<MapChunkRequest> reqLease = PacketFactory<MapChunkRequest>.Acquire();
            reqLease.Value.ChunkX = cx;
            reqLease.Value.ChunkY = cy;
            reqLease.Value.KnownRevision = this.ChunkRequests.KnownRevision(key);

            // Plots the server no longer has are never named: those the reply does not mention are dropped after it.
            long plotMark = _farmPlots.Mark();
            bool completed = false;

            await foreach (MapChunkDelta packet in tcp.StreamAnsweredAsync<MapChunkDelta>(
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
                this.ChunkRequests.Received(key, packet.Revision);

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

                this.ChunkRequests.Completed(key, receivedDelta ? ChunkRequestOutcome.Delta : ChunkRequestOutcome.NoDelta, NowSeconds());
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_world.Generation == generation)
            {
                this.ChunkRequests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
            }
        }
        finally
        {
            if (gateAcquired)
            {
                try
                {
                    _ = _chunkSyncGate.Release();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }
    }

    /// <summary>Imports the answer to a structure push. Call under the world lock.</summary>
    public void ImportRefreshedChunk(ChunkDelta delta)
    {
        if (_world.ChunkWorld is not null)
        {
            _refresh.ApplyLocked(delta);
        }
    }

    public void OnMapPropChanged(MapPropChanged pkt)
    {
        // Copy out of the (possibly pooled) packet; the mutation runs later on the main thread (audit TS-2).
        int tileX = pkt.TileX;
        int tileY = pkt.TileY;
        float durability = pkt.Durability;
        bool isDestroyed = pkt.IsDestroyed;
        TreeGrowthStage stage = pkt.GrowthStage <= (byte)TreeGrowthStage.Young ? (TreeGrowthStage)pkt.GrowthStage : TreeGrowthStage.Mature;
        _world.Post(WorldInboxEvent.ForPropChanged(tileX, tileY, durability, isDestroyed, stage));
    }

    public void ApplyMapPropChanged(in WorldInboxEvent news)
    {
        (int tileX, int tileY) = (news.TileX, news.TileY);
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is null)
            {
                return;
            }

            // Taken at the first news of the tile, whether or not it can be shown.
            bool answersHarvest = _avatar.TryAnswerHarvest(tileX, tileY, NowSeconds());
            if (!_world.ChunkWorld.Props.TryGetPropAt(tileX, tileY, out _))
            {
                // A prop the client does not have yet: a tree a player just planted (ADR-040). Its chunk delta carries it.
                _ = this.SyncChunkDeltaAsync(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
                return;
            }

            // Props change for players far off too; a warning about the held item is only the hero's for a tile in reach.
            bool heroCouldStrike = answersHarvest ||
                ToolReach.IsWithin(_avatar.PositionLocked, tileX, tileY, _world.ChunkWorld.TileSize);
            if (_props.ApplyLocked(in news) is { } impact && heroCouldStrike)
            {
                _blows.OnPropStruckLocked(in impact);
            }
        }
    }

    public void OnMapStructureChanged(MapStructureChanged pkt)
    {
        // Copy out of the (possibly pooled) packet; the mutation runs later on the main thread (audit TS-2).
        int tileX = pkt.TileX;
        int tileY = pkt.TileY;
        byte structureType = pkt.StructureType;
        byte doorState = pkt.DoorState;
        bool isDamaged = pkt.IsDamaged;
        bool noRoof = pkt.NoRoof;
        _world.Post(WorldInboxEvent.ForStructureChanged(tileX, tileY, structureType, doorState, isDamaged, noRoof));
    }

    public void ApplyMapStructureChanged(in WorldInboxEvent news)
    {
        (int tileX, int tileY, byte structureType) = (news.TileX, news.TileY, news.StructureType);
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is null)
            {
                return;
            }

            byte before = _world.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile existing) && !existing.IsDestroyed
                ? (byte)existing.Type
                : (byte)0;
            double now = NowSeconds();
            bool answersBlow = _avatar.TryAnswerSwing(tileX, tileY, _world.ChunkWorld.TileSize, now);
            if (_pieces.ApplyLocked(in news) &&
                answersBlow)
            {
                _blows.OnPieceResistedLocked(now);
            }
            if (before != structureType)
            {
                _ = _structureChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
            }
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<MapPropChanged>(this.OnMapPropChanged));
        subscriptions.Add(tcp.On<MapStructureChanged>(this.OnMapStructureChanged));
    }
}
