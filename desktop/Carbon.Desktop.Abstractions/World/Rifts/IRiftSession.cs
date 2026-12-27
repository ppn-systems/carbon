// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.Desktop.Abstractions.World.Rifts;

/// <summary>Party rifts (ADR-106): the last state and the commands.</summary>
public interface IRiftSession
{
    /// <summary>Gets the latest state.</summary>
    RiftView View { get; }

    /// <summary>Sends a command at a keeper; the answer shows in <see cref="View"/>.</summary>
    bool TrySend(RiftAction action, ulong npcNetworkId, byte tier);
}
