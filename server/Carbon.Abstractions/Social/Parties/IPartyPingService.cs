// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties;

namespace Carbon.Abstractions.Social.Parties;

/// <summary>A player's pings for the party (ADR-122 D4).</summary>
public interface IPartyPingService
{
    /// <summary>
    /// Relays a ping to the sender's party in the sender's world. Drops it without an answer when the sender has no
    /// party, the kind or tile is invalid, or the sender pinged too often.
    /// </summary>
    void Ping(ulong connectionId, int tileX, int tileY, PartyPingKind kind);
}
