// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Abstractions.World.Sinks.Environment;

/// <summary>Outbound sink for: warnings of lightning (ADR-091).</summary>
public interface ILightningOutboundSink
{
    /// <summary>Warns a player that lightning is about to strike a spot they can see (ADR-091).</summary>
    void SendLightningWarningEvent(ulong connectionId, float x, float y, ulong strikeTick);
}
