// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>Outbound sink for: a player's own treasure hunt (ADR-088).</summary>
public interface ITreasureOutboundSink
{
    /// <summary>Sends the owner its treasure hunt (ADR-088). The treasure's tile is never passed here.</summary>
    void SendTreasureChangedEvent(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles);
}
