// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink pushing world environment syncs and cross-world transfers to connected clients (ADR-065).
/// </summary>
public interface IWorldEnvironmentSink
{
    /// <summary>Pushes an authoritative time and weather state snapshot to <paramref name="connectionId"/>.</summary>
    void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment);

    /// <summary>Pushes a cross-world zone transfer packet to <paramref name="connectionId"/>.</summary>
    void SendWorldZoneTransferredEvent(ulong connectionId, in WorldTransferOutcome transfer);
}
