// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>Outbound sink for: tower runs (ADR-095).</summary>
public interface ITowerOutboundSink
{
    /// <summary>Pushes the own tower run state to a climber (ADR-095).</summary>
    void SendTowerChangedEvent(ulong connectionId, in TowerStatusSnapshot status);
}
