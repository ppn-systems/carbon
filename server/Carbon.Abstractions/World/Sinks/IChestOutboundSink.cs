// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Outbound push for storage chests (ADR-072).</summary>
public interface IChestOutboundSink
{
    /// <summary>Sends a <c>ChestStatus</c> to one player.</summary>
    void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status);
}
