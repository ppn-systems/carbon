// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Economy.Seasons;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public DeathView? LocalDeath => _death.Death;

    /// <inheritdoc/>
    public bool IsRespawnPending => _death.IsRespawnPending;

    /// <inheritdoc/>
    public bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary) =>
        this.IsReady && _connection.IsConnected && _death.TryRequestRespawn(mode);

    /// <inheritdoc/>
    public FishingView LocalFishing => _fishing.View;

    /// <inheritdoc/>
    public TreasureView LocalTreasure => _treasure.View;

    /// <inheritdoc/>
    public bool TryDigTreasure() => _treasureRequests.TrySend(TreasureAction.Dig);

    /// <inheritdoc/>
    public bool TryGiveUpTreasure() => _treasureRequests.TrySend(TreasureAction.GiveUp);

    /// <inheritdoc/>
    public FarmPlotStore? FarmPlots => _farming.Plots;

    /// <inheritdoc/>
    public bool TryFarm(FarmActionKind action, int tileX, int tileY) => _farming.TryFarm(action, tileX, tileY);

    /// <inheritdoc/>
    public QuestView Quest => _quests.View;

    /// <inheritdoc/>
    public QuestCatalog Quests => _quests.Catalog;

    /// <inheritdoc/>
    public bool IsQuestGoalNpc(ushort archetypeId) => _quests.IsGoalNpc(archetypeId);

    /// <inheritdoc/>
    public bool TryGetQuestMarker(out int tileX, out int tileY) => _quests.TryGetMarker(this.GeneratorKind, out tileX, out tileY);

    /// <inheritdoc/>
    public bool TrySendQuestCommand(QuestAction action, ulong npcNetworkId, bool tracked) => _quests.TrySend(action, npcNetworkId, tracked);

    /// <inheritdoc/>
    public int CopyFireworks(Span<FireworkView> destination) => _season.CopyFireworks(destination);

    /// <inheritdoc/>
    public SeasonView Season => _season.View;

    /// <inheritdoc/>
    public FestivalCatalog Festivals => _season.Festivals;

    /// <inheritdoc/>
    public bool TrySeasonExchange(ulong keeperNetworkId, ushort itemId) => _season.TryExchange(keeperNetworkId, itemId);

    /// <inheritdoc/>
    public DefenceView LocalDefence => _defence.View;

    /// <inheritdoc/>
    public RiftView Rift => _rift.View;

    /// <inheritdoc/>
    public bool TrySendRiftCommand(RiftAction action, ulong npcNetworkId, byte tier) =>
        this.IsReady && _rift.TrySend(action, npcNetworkId, tier);

    internal void OnRiftStatus(Contracts.Items.S2C.RiftStatus packet) => _rift.OnStatus(packet);

    /// <inheritdoc/>
    public TowerView Tower => _tower.View;

    /// <inheritdoc/>
    public bool TrySendTowerCommand(TowerAction action, ulong npcNetworkId, byte floor) =>
        this.IsReady && _tower.TrySend(action, npcNetworkId, floor);

    internal void OnTowerStatus(Contracts.Items.S2C.TowerStatus packet) => _tower.OnStatus(packet);
}
