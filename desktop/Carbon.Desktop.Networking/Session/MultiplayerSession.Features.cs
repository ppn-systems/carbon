// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Networking.World;
using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Economy.Seasons;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Networking.Session;

/// <summary>What the interfaces ask of a single feature, forwarded to the class that owns it.</summary>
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
    public bool TryGetQuestMarker(out QuestMarker marker)
    {
        if (_world.ChunkWorld is not { } world)
        {
            marker = default;
            return false;
        }

        return _quests.TryGetMarker(world.Generator, this.LocalPlayerInterpolatedPosition / MathF.Max(1f, world.TileSize), out marker);
    }

    /// <inheritdoc/>
    public bool TrySendQuestCommand(QuestAction action, ulong npcNetworkId, bool tracked) => _quests.TrySend(action, npcNetworkId, tracked);

    /// <inheritdoc/>
    public int CopyFireworks(Span<FireworkView> destination) => _season.CopyFireworks(destination);

    /// <inheritdoc/>
    public SeasonView Season => _season.View;

    /// <inheritdoc/>
    public FestivalCatalog Festivals => _season.Festivals;

    /// <inheritdoc/>
    public bool TrySeasonExchange(ulong keeperNetworkId, ushort itemId, ushort quantity = 1) => _season.TryExchange(keeperNetworkId, itemId, quantity);

    /// <inheritdoc/>
    public DefenceView LocalDefence => _defence.View;

    /// <inheritdoc/>
    public RiftView Rift => _rift.View;

    /// <inheritdoc/>
    public bool TrySendRiftCommand(RiftAction action, ulong npcNetworkId, byte tier) =>
        this.IsReady && _rift.TrySend(action, npcNetworkId, tier);

    internal void OnRiftStatus(Contracts.Items.S2C.RiftStatus packet) => _rift.OnStatus(packet);

    /// <inheritdoc/>
    public WaystoneView Waystones => _travel.Waystones;

    /// <summary>The waystone and shrine state, for the capture tool's sample list.</summary>
    internal TravelSession Travel => _travel;

    /// <inheritdoc/>
    public ShrineView Shrines => _travel.Shrines;

    /// <inheritdoc/>
    public bool TrySendWaystoneCommand(WaystoneCommandKind kind, int tileX, int tileY, string name) =>
        this.IsReady && _travel.TrySendWaystoneCommand(kind, tileX, tileY, name);

    /// <inheritdoc/>
    public bool TryPrayAtShrine(int tileX, int tileY) => this.IsReady && _travel.TryPray(tileX, tileY);

    /// <inheritdoc/>
    public TowerView Tower => _tower.View;

    /// <inheritdoc/>
    public bool TrySendTowerCommand(TowerAction action, ulong npcNetworkId, byte floor) =>
        this.IsReady && _tower.TrySend(action, npcNetworkId, floor);

    internal void OnTowerStatus(Contracts.Items.S2C.TowerStatus packet) => _tower.OnStatus(packet);

    /// <inheritdoc/>
    public int CopyLightning(Span<LightningView> destination) => _lightning.Copy(destination);

    /// <inheritdoc/>
    public (uint Count, Vector2 Position) LandedStrikes => _lightning.Landed();

    private void OnLightningWarning(LightningWarning packet) =>
        _lightning.OnWarning(packet, _clock.Time, _clock.TickRate);

    /// <inheritdoc/>
    public bool TrySpinLuckyWheel(ulong npcNetworkId, byte spinCount) => _anvil.TrySpinLuckyWheel(npcNetworkId, spinCount);

    /// <inheritdoc/>
    public bool TryEnchantItem(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        _anvil.TryEnchantItem(slotIndex, action, scrollItemId, lineIndex);

    /// <inheritdoc/>
    public bool TrySocketItem(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        _anvil.TrySocketItem(action, slotIndex, socketIndex, gemSlotIndex);

    /// <inheritdoc/>
    public bool TryUpgradeInventoryItem(ushort slotIndex, ushort protectionItemId = 0) =>
        _anvil.TryUpgradeInventoryItem(slotIndex, protectionItemId);

    /// <inheritdoc/>
    public LuckyWheelOutcomeView LastLuckyWheelResult
    {
        get
        {
            lock (_world.Gate)
            {
                return _anvil.LuckyWheel.LastResultLocked;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsLuckyWheelSpinPending => _anvil.LuckyWheel.IsPending;

    /// <inheritdoc/>
    public uint LuckyWheelResultSerial => _anvil.LuckyWheel.ResultSerial;

    /// <inheritdoc/>
    public PetView Pets => _pets.Current;

    /// <inheritdoc/>
    public bool TrySendPetCommand(PetAction action, byte slot, byte bagSlot) => _pets.TrySend(action, slot, bagSlot);

    /// <inheritdoc/>
    public bool LocalPlayerStaminaExhausted => _locomotion.Stamina.IsExhausted;

    /// <inheritdoc/>
    public float LocalPlayerStaminaFlash => _locomotion.Stamina.Flash;

    /// <inheritdoc/>
    public WaterView LocalWater => _locomotion.Water;

    /// <inheritdoc/>
    public WorldBossView WorldBoss => _worldBoss.View;

    /// <summary>Takes a world boss status a capture hands over as if the server had pushed it.</summary>
    internal void ShowWorldBoss(Carbon.Contracts.Maps.S2C.WorldBossStatus status) => _worldBoss.OnStatus(status);
}
