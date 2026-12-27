// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties;

namespace Carbon.Abstractions.Social;

/// <summary>A player's party requests (ADR-101).</summary>
public interface IPartyService
{
    /// <summary>Invites a player by name; a refusal of this and of the others answers with a system notice.</summary>
    void Invite(ulong connectionId, string targetName);

    /// <summary>Takes the sender out of the party.</summary>
    void Leave(ulong connectionId);

    /// <summary>Leader: removes a member.</summary>
    void Kick(ulong connectionId, string targetName);

    /// <summary>Leader: hands leadership to a member.</summary>
    void Promote(ulong connectionId, string targetName);

    /// <summary>Leader: ends the party.</summary>
    void Disband(ulong connectionId);

    /// <summary>
    /// Relays a ping to the sender's party in the sender's world (ADR-122 D4). Drops it without an answer when the
    /// sender has no party, the kind or tile is invalid, or the sender pinged too often.
    /// </summary>
    void Ping(ulong connectionId, int tileX, int tileY, PartyPingKind kind);
}
