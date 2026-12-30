// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>Sends duel packets (ADR-084).</summary>
public interface IDuelOutboundSink
{
    /// <summary>Sends a <c>DuelChangedEvent</c> to one player.</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="status">Their view of the duel.</param>
    void SendDuelChangedEvent(ulong connectionId, in DuelStatusSnapshot status);
}
