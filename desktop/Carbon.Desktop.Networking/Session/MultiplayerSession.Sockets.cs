// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public bool TrySocketItem(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        // The socket tab only offers actions it could check; the server re-checks everything and rolls the cut (ADR-093).
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        _forge.SendSocket(action, slotIndex, socketIndex, gemSlotIndex, ++_itemSeqId, this.OnSocketRefused);
        return true;
    }

    private void OnSocketRefused(OpStatus status)
    {
        lock (_world.Gate)
        {
            _hudNotifications.Add(HudNotice.Warning(GameText.Get(status == OpStatus.RateLimited ? RequestRejections.TooFastKey : "forge.socket.refused")));
        }
    }
}
