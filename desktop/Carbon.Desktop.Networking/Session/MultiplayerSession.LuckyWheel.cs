// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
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
}
