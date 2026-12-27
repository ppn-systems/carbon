// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties;

namespace Carbon.Abstractions.Social;

/// <summary>A player's party requests (ADR-101).</summary>
public interface IPartyService
{
    /// <summary>Applies a request; a refusal answers with a system notice.</summary>
    void Command(ulong connectionId, PartyAction action, string? targetName);

    /// <summary>
    /// Relays a ping to the sender's party in the sender's world (ADR-122 D4). Drops it without an answer when the
    /// sender has no party, the kind or tile is invalid, or the sender pinged too often.
    /// </summary>
    void Ping(ulong connectionId, int tileX, int tileY, PartyPingKind kind);
}
