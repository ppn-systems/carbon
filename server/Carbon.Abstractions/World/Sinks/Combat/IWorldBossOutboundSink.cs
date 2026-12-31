// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>World boss packets (ADR-102).</summary>
public interface IWorldBossOutboundSink
{
    /// <summary>Sends a player its view of the world boss turn.</summary>
    void SendWorldBossChangedEvent(ulong connectionId, in WorldBossStatusSnapshot status);
}
