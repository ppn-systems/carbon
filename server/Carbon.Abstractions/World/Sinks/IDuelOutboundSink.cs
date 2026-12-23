// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Sends duel packets (ADR-084).</summary>
public interface IDuelOutboundSink
{
    /// <summary>Sends a <c>DuelStatus</c> to one player.</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="status">Their view of the duel.</param>
    void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status);
}
