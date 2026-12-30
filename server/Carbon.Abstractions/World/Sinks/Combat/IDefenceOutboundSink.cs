// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>Outbound sink for: base defence battles (ADR-096).</summary>
public interface IDefenceOutboundSink
{
    /// <summary>Tells one player where a base defence battle stands, or why it did not start (ADR-096 D8).</summary>
    void SendDefenceChangedEvent(ulong connectionId, in DefenceSnapshot status);
}
