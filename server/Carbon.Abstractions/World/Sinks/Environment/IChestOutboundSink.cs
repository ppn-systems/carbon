// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Contracts.Items.Storage;

namespace Carbon.Abstractions.World.Sinks.Environment;

/// <summary>Outbound push for storage chests (ADR-072).</summary>
public interface IChestOutboundSink
{
    /// <summary>Sends a <c>ChestChangedEvent</c> to one player.</summary>
    void SendChestChangedEvent(ulong connectionId, in ChestStatusSnapshot status);

    /// <summary>Sends a <c>QuickStackItemsReply</c> to one player (ADR-123).</summary>
    void SendQuickStack(ulong connectionId, int moved);

    /// <summary>Sends a <c>NearbyStorageChangedEvent</c> to one player; the arrays are the sink's to keep (ADR-123).</summary>
    void SendNearbyStorageChangedEvent(ulong connectionId, NearbyItemWire[] items);
}
