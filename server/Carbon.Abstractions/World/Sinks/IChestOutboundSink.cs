// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Outbound push for storage chests (ADR-072).</summary>
public interface IChestOutboundSink
{
    /// <summary>Sends a <c>ChestStatus</c> to one player.</summary>
    void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status);

    /// <summary>Sends a <c>QuickStackResult</c> to one player (ADR-123).</summary>
    void SendQuickStack(ulong connectionId, int moved);

    /// <summary>Sends a <c>NearbyStorage</c> to one player; the arrays are the sink's to keep (ADR-123).</summary>
    void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals);
}
