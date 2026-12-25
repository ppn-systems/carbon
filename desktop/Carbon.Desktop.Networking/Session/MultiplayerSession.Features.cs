// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Travel;

namespace Carbon.Desktop.Networking.Session;

/// <summary>What the interfaces ask of a single feature, forwarded to the class that owns it.</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public RiftView Rift => _rift.View;

    /// <inheritdoc/>
    public bool TrySendRiftCommand(RiftAction action, ulong npcNetworkId, byte tier) =>
        this.IsReady && _rift.TrySend(action, npcNetworkId, tier);

    /// <inheritdoc/>
    public WaystoneView Waystones => _travel.Waystones;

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
    public bool LocalPlayerStaminaExhausted => _locomotion.Stamina.IsExhausted;

    /// <inheritdoc/>
    public float LocalPlayerStaminaFlash => _locomotion.Stamina.Flash;

    /// <inheritdoc/>
    public WaterView LocalWater => _locomotion.Water;
}
