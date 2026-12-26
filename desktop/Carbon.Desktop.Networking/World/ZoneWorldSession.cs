// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// The streamed map of the zone the player is in: the local generator, building the world on entry, keeping the chunks
/// around the player loaded and in step with the server's deltas, and applying its prop and structure changes.
/// </summary>
internal sealed class ZoneWorldSession : SessionFeature
{
    private readonly PropNews _props;
    private readonly PieceNews _pieces;
    private readonly HeroBlowNotices _blows;
    private readonly HashSet<long> _touchedCaveChunksScratch = new(4);
    private readonly ChunkRingStreamer _ring;
    private readonly ChunkDeltaFetch _fetch;
    private Carbon.Maps.Caverns.CavePortalStreamer? _cavePortals;

    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly ServerClock _clock;
    private readonly LocomotionSession _locomotion;
    private readonly ConstructionSession _construction;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the session.</summary>
    public ZoneWorldSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        ServerClock clock,
        ZoneGenerators generators,
        SyncedItemCatalog items,
        InventoryBag bag,
        LocomotionSession locomotion,
        ConstructionSession construction,
        SessionFeedback feedback,
        ChunkRingStreamer ring,
        ChunkDeltaFetch fetch)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.Generators = generators ?? throw new ArgumentNullException(nameof(generators));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _props = new PropNews(world, feedback);
        _pieces = new PieceNews(world, feedback);
        _blows = new HeroBlowNotices(bag, items, feedback);
    }

    /// <summary>Gets the local generators of the zones.</summary>
    public ZoneGenerators Generators { get; }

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

        IWorldGenerator generator = this.Generators.CreateZoneGenerator(_world.GeneratorKind, worldSeed, frequency, _avatar.TileSize);
        _world.ChunkWorld = new ChunkWorld2D(generator, _avatar.TileSize, frequency) { WaterRules = _locomotion.WaterRules };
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
            WorldPhysics = _world.ChunkWorld,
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

    /// <summary>Forgets the streamed world.</summary>
    public void ResetLocked()
    {
        _fetch.Requests.Reset();
        _cavePortals = null;
        _ring.Reset();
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
        if (!_fetch.CanAsk)
        {
            return;
        }

        int cx0 = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / _avatar.TileSize));
        int cy0 = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / _avatar.TileSize));
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        int count = _fetch.Requests.Collect(cx0, cy0, ChunkDeltaFetch.NowSeconds(), keys);
        for (int i = 0; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            _fetch.Ask(cx, cy);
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
            bool answersHarvest = _avatar.TryAnswerHarvest(tileX, tileY, ChunkDeltaFetch.NowSeconds());
            if (!_world.ChunkWorld.TryGetPropAt(tileX, tileY, out _))
            {
                // A prop the client does not have yet: a tree a player just planted (ADR-040). Its chunk delta carries it.
                _fetch.Ask(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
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
            double now = ChunkDeltaFetch.NowSeconds();
            bool answersBlow = _avatar.TryAnswerSwing(tileX, tileY, _world.ChunkWorld.TileSize, now);
            if (_pieces.ApplyLocked(in news) &&
                answersBlow)
            {
                _blows.OnPieceResistedLocked(now);
            }
            if (before != structureType)
            {
                _fetch.MarkStructureChanged(tileX, tileY);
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
