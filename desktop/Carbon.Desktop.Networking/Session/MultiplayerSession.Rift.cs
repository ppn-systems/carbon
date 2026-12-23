// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public RiftView Rift => _rift.View;

    /// <inheritdoc/>
    public bool TrySendRiftCommand(RiftAction action, ulong npcNetworkId, byte tier) =>
        this.IsReady && _rift.TrySend(action, npcNetworkId, tier);

    internal void OnRiftStatus(Contracts.Items.S2C.RiftStatus packet) => _rift.OnStatus(packet);
}
