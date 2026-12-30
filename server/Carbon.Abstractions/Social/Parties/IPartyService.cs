// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social.Parties;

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
}
