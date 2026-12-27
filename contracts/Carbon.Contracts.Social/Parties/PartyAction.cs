// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.Parties;

/// <summary>What a <c>PartyCommand</c> asks for (ADR-101).</summary>
public enum PartyAction : byte
{
    /// <summary>No action (invalid on the wire).</summary>
    None = 0,

    /// <summary>Invite a player by name.</summary>
    Invite = 1,

    /// <summary>Leave the party.</summary>
    Leave = 2,

    /// <summary>Leader: remove a member by name.</summary>
    Kick = 3,

    /// <summary>Leader: hand leadership to a member by name.</summary>
    Promote = 4,

    /// <summary>Leader: end the party.</summary>
    Disband = 5,
}
