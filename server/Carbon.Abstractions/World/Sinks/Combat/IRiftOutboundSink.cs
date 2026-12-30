// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Outbound sink for: rift offers and runs (ADR-106).</summary>
public interface IRiftOutboundSink
{
    /// <summary>Sends the state of the player's rift offer or run (ADR-106).</summary>
    void SendRiftChangedEvent(ulong connectionId, in RiftStatusSnapshot status);
}
