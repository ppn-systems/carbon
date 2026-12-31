// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Harvesting.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Desktop.Networking.World.Chunks;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// The server's news of props and pieces, from the packet to the world, and what it says of the hero's own blows.
/// </summary>
internal sealed class MapNews : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly ChunkDeltaFetch _fetch;
    private readonly PropNews _props;
    private readonly PieceNews _pieces;
    private readonly HeroBlowNotices _blows;

    public MapNews(
        ReplicatedWorld world,
        LocalAvatar avatar,
        ChunkDeltaFetch fetch,
        InventoryBag bag,
        SyncedItemCatalog items,
        SessionFeedback feedback)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));
        _props = new PropNews(world, feedback);
        _pieces = new PieceNews(world, feedback);
        _blows = new HeroBlowNotices(bag, items, feedback);
    }

    public void OnMapPropChangedEvent(MapPropChangedEvent pkt)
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
            if (!_world.ChunkWorld.Props.TryGetPropAt(tileX, tileY, out _))
            {
                // A prop the client does not have yet: a tree a player just planted (ADR-040). Its chunk delta carries it.
                _ = _fetch.AskAsync(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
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

    public void OnMapStructureChangedEvent(MapStructureChangedEvent pkt)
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

    /// <summary>Asks again for the chunk of a tile whose push names no change the client can see.</summary>
    public void RefetchTile(int tileX, int tileY) => _fetch.MarkStructureChanged(tileX, tileY);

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
        subscriptions.Add(tcp.On<MapPropChangedEvent>(this.OnMapPropChangedEvent));
        subscriptions.Add(tcp.On<MapStructureChangedEvent>(this.OnMapStructureChangedEvent));
    }
}
