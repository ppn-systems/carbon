// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Desktop.Networking.World.Chunks;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The classes that take the map's news, over one client world, called as the zone's session calls them.</summary>
internal sealed class MapNewsBench
{
    private readonly PropNews _props;
    private readonly PieceNews _pieces;
    private readonly ChunkRefresh _refresh;
    private readonly HeroBlowNotices _blows;

    public MapNewsBench(ChunkWorld2D world)
    {
        this.World = new ReplicatedWorld { ChunkWorld = world };
        this.Bag = new InventoryBag(this.World);
        this.Feedback = new SessionFeedback(this.World.Gate);
        _props = new PropNews(this.World, this.Feedback);
        _pieces = new PieceNews(this.World, this.Feedback);
        _refresh = new ChunkRefresh(this.World);
        _blows = new HeroBlowNotices(this.Bag, new SyncedItemCatalog(), this.Feedback);
    }

    public ReplicatedWorld World { get; }

    public InventoryBag Bag { get; }

    public SessionFeedback Feedback { get; }

    public void ApplyPropChanged(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage, bool heroCouldStrike)
    {
        if (_props.ApplyLocked(WorldInboxEvent.ForPropChanged(tileX, tileY, durability, isDestroyed, stage)) is { } impact &&
            heroCouldStrike)
        {
            _blows.OnPropStruckLocked(in impact);
        }
    }

    public void ApplyStructureChanged(
        int tileX, int tileY, byte structureType, byte doorState, bool isDamaged = false, double? answersBlowAt = null, bool noRoof = false)
    {
        if (_pieces.ApplyLocked(WorldInboxEvent.ForStructureChanged(tileX, tileY, structureType, doorState, isDamaged, noRoof)) &&
            answersBlowAt is { } now)
        {
            _blows.OnPieceResistedLocked(now);
        }
    }

    public void ApplyChunkRefresh(ChunkDelta delta) => _refresh.ApplyLocked(delta);
}
